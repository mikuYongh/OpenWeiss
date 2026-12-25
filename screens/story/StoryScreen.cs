using System.Collections.Generic;
using Godot;
using WsoGodot.Screens.Language;
using WsoGodot.Screens.Options;
using WsoGodot.UiRuntime;
using Array = Godot.Collections.Array;
using Table = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Story;

public partial class StoryScreen : Node2D
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void BattleRequestedEventHandler(string kind);
    [Signal] public delegate void StoryFinishedEventHandler();
    [Signal] public delegate void TutorialRequestedEventHandler();

    [Export]
    public string LanguageCode
    {
        get => _languageCode;
        set
        {
            _languageCode = System.Array.IndexOf(LanguageScreen.Codes, value) >= 0 ? value : "ja";
            if (IsNodeReady())
            {
                Localize();
                RenderPage();
            }
        }
    }

    public Node OptionPreferences { get; set; }
    public string BattleAttemptId { get; set; } = "";

    private const string Root = "res://screens/story/";
    private const string ArtPath = Root + "original/";
    private const string SavePath = "user://story-001.cfg";
    private const int ClearEventId = 1004;
    private const string TutorialPromptPage = "tutorial_prompt";
    private static readonly int[] Lanes = [-720, 0, 720, -385, 385];
    private static readonly int[] RewardCards = [20, 70];
    private static readonly string[] RewardCodes = ["BD/WE42-T01", "BD/W125-T01"];
    private static readonly string[] ButtonKeys = ["log", "skip", "auto", "fast"];
    private static readonly int[] ButtonX = [1235, 1384, 1540, 1705];
    private static readonly int[] ButtonEdges = [1133, 1286, 1440, 1595];
    private static readonly int[] Emotes = [0, 3, 5, 8, 33, 35, 37, 46, 48, 50, 52, 58, 63];
    private static readonly string[] EmoteRoots =
    [
        "MAID_ADV_EMOTE_JOY", "MAID_ADV_EMOTE_ANGRY", "MAID_ADV_EMOTE_SORROW",
        "MAID_ADV_EMOTE_FUN", "MAID_ADV_EMOTE_TROUBLE", "MAID_ADV_EMOTE_SURPRISED",
        "MAID_ADV_EMOTE_INSPIRE", "MAID_ADV_EMOTE_QESTION", "MAID_ADV_EMOTE_NOTICE",
        "MAID_ADV_EMOTE_SWEAT", "MAID_ADV_EMOTE_CHEEK", "MAID_ADV_EMOTE_SILENCE",
        "MAID_ADV_EMOTE_SHOUT"
    ];
    private static readonly int[] DurationTicks = [12, 30, 60, 6, 18, 36, 240, 60, 60, 1];
    private static readonly float[] AutoWait = [3.2f, 2f, 1f];

    private sealed class Cast(int id, int lane, int expression)
    {
        internal int Id { get; } = id;
        internal int Lane { get; set; } = lane;
        internal int Expression { get; set; } = expression;
        internal Node2D Anchor;
        internal Sprite2D Portrait;
        internal Tween Movement, Entrance, Tint;
    }

    private readonly ConfigFile _save = new();
    private readonly Dictionary<int, Cast> _casts = new();
    private readonly Dictionary<int, int> _pendingEmotes = new();
    private readonly Dictionary<string, Node2D> _sprites = new();
    private readonly Dictionary<string, Texture2D> _bitmaps = new();
    private Node2D _stage;
    private Node2D _presentation;
    private StoryText _text;
    private Node2D _promptCanvas;
    private Node _audio;
    private Polygon2D _fade;
    private Tween _fadeTween;
    private Array _cues;
    private Array _messages;
    private Array _rewardLabels;
    private Table _names;
    private Table _descriptions;
    private Table _positions;
    private Table _labels;
    private Table _tutorialPrompt;
    public Table TutorialPrompt => _tutorialPrompt;
    private string _languageCode = "ja";
    private int _currentBgm = -1;
    private int _currentBgmVolume = 100;
    private string _lastVoicedKey = "";
    private int _group;
    private int _cursor;
    private int _tutorialPromptFocus;
    private string _pendingBattle = "";
    public int TutorialCourse { get; private set; }

    public void SaveTutorialCourse(int index)
    {
        if (_pendingBattle != "tutorial" || index is < 0 or >= 11 || index == TutorialCourse) return;
        TutorialCourse = index;
        Checkpoint();
    }
    private string _page = "";
    private bool _done;
    private float _delay;
    private int _messageId;
    private int _speaker;
    private int _intro;
    private int _rewardGroup;
    private string _rewardPhase = "";
    private bool _auto;
    private bool _fast;
    private float _elapsed;
    private float _revealed;
    private int _firstLetter;
    private int _lastLetter;
    private bool _logOpen;
    private int _logOffset;
    private float _logReveal, _logElapsed;
    private int _hoverButton = -1;
    private readonly List<(int button, CanvasItem item)> _footerParts = new();
    private Node2D _itemFrame;
    private Tween _itemTween;
    private float _promptAlpha = 1f;
    private bool _skipConfirm, _waitingForBlack;

    public override void _Ready()
    {
        _stage = GetNode<Node2D>("Stage");
        _presentation = GetNode<Node2D>("Presentation");
        _text = GetNode<StoryText>("Text");
        _cues = ScreenAssets.ReadJson(Root + "data/prologue-cues.json").AsGodotArray();
        _positions = ScreenAssets.ReadTable(ArtPath + "positions.json");
        const string audioPath = "res://audio/story_audio.tscn";
        if (ResourceLoader.Exists(audioPath, "PackedScene"))
        {
            _audio = GD.Load<PackedScene>(audioPath).Instantiate();
            AddChild(_audio);
        }

        _fade = new Polygon2D
        {
            Name = "ScreenFade",
            ZIndex = 60,
            Polygon = [new(0, 0), new(1920, 0), new(1920, 1080), new(0, 1080)],
            Color = Colors.Black,
            Modulate = new Color(Colors.White, 0f)
        };
        AddChild(_fade);
        _promptCanvas = new Node2D { Name = "TutorialPrompt", ZIndex = 61, Visible = false };
        _promptCanvas.Draw += DrawTutorialPrompt;
        AddChild(_promptCanvas);

        Localize();
        if (_save.Load(SavePath) != Error.Ok || !RestoreCheckpoint())
            Begin(0);
    }

    public override void _ExitTree() => CallAudio("StopAll", "stop_all");

    private bool CallAudio(StringName method, StringName legacy, params Variant[] args)
    {
        if (!IsInstanceValid(_audio))
            return false;
        if (_audio.HasMethod(method))
            _audio.Call(method, args);
        else if (_audio.HasMethod(legacy))
            _audio.Call(legacy, args);
        else
            return false;
        return true;
    }

    private Array Cues(int group) => _cues[group].AsGodotArray();
    private Table Messages(int group) => _messages[group].AsGodotDictionary();
    private Variant Localized(string file) => ScreenAssets.ReadTable(Root + "data/" + file + ".json")[LanguageCode];

    internal void ChangeLanguage(string code)
    {
        LanguageCode = code;
        Localize();
    }

    private void Localize()
    {
        _messages = ScreenAssets.ReadJson(Root + $"data/prologue-{LanguageCode}.json").AsGodotArray();
        _names = Localized("names").AsGodotDictionary();
        _descriptions = Localized("introductions").AsGodotDictionary();
        _rewardLabels = Localized("reward-labels").AsGodotArray();
        _labels = Localized("buttons").AsGodotDictionary();
        _tutorialPrompt = Localized("tutorial_prompt").AsGodotDictionary();
        _text.SetLanguage(LanguageCode);
    }

    private bool Commit()
    {
        string temporary = SavePath + ".tmp";
        var error = _save.Save(temporary);
        if (error == Error.Ok)
            error = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temporary), ProjectSettings.GlobalizePath(SavePath));
        if (error != Error.Ok)
            GD.PushError($"Cannot save prologue progress ({error})");
        return error == Error.Ok;
    }

    private bool Checkpoint()
    {
        _save.SetValue("checkpoint", "group", _group);
        _save.SetValue("checkpoint", "cursor", _cursor);
        _save.SetValue("checkpoint", "battle", _pendingBattle);
        _save.SetValue("checkpoint", "tutorial_course", _pendingBattle == "tutorial" ? TutorialCourse : 0);
        _save.SetValue("checkpoint", "attempt", BattleAttemptId);
        _save.SetValue("checkpoint", "reward_phase", _rewardPhase);
        _save.SetValue("checkpoint", "reward_group", _rewardGroup);
        if (_page is "dialog" or "location")
            _save.SetValue($"read_{_group}", _messageId.ToString(), true);
        return Commit();
    }

    private bool RestoreCheckpoint()
    {
        int group = _save.GetValue("checkpoint", "group", -1).AsInt32();
        int stop = _save.GetValue("checkpoint", "cursor", -1).AsInt32();
        if (group < 0 || group >= _cues.Count || stop < 0 || stop > Cues(group).Count)
            return false;

        Begin(group, false);
        var cues = Cues(group);
        while (_cursor < stop)
        {
            _page = "";
            Apply(cues[_cursor++].AsGodotArray(), true);
        }
        _pendingBattle = _save.GetValue("checkpoint", "battle", "").AsString();
        TutorialCourse = Mathf.Clamp(_save.GetValue("checkpoint", "tutorial_course", 0).AsInt32(), 0, 10);
        BattleAttemptId = _save.GetValue("checkpoint", "attempt", "").AsString();
        _rewardPhase = _save.GetValue("checkpoint", "reward_phase", "").AsString();
        _rewardGroup = Mathf.Clamp(_save.GetValue("checkpoint", "reward_group", 0).AsInt32(), 0, 1);
        if (_rewardPhase is "choose" or "receipt")
        {
            _page = "reward";
            RenderPage();
            return true;
        }

        if (group == 0 && stop == cues.Count && _pendingBattle.Length == 0)
            _page = TutorialPromptPage;
        RenderPage();

        if (_currentBgm >= 0)
            CallAudio("PlayBgm", "play_bgm", _currentBgm, _currentBgmVolume);
        if (_pendingBattle == "tutorial")
            Callable.From(() => EmitSignal(SignalName.TutorialRequested)).CallDeferred();
        else if (_pendingBattle is "duel" or "practice")
        {
            if (BattleAttemptId.Length == 0)
            {
                using var crypto = new Crypto();
                BattleAttemptId = System.Convert.ToHexStringLower(crypto.GenerateRandomBytes(16));
                Checkpoint();
            }
            string kind = _pendingBattle;
            Callable.From(() => EmitSignal(SignalName.BattleRequested, kind)).CallDeferred();
        }
        else if (_page.Length == 0)
            Step();
        return true;
    }

    public Array MatchConfiguration(string kind) =>
        kind is "practice" or "duel" ? new Array { "Story MyGO!!!!! TD+", "Story Ave Mujica TD" } : new Array();

    public void ResumeAfterBattle(bool won, string kind = "practice", string attemptId = "")
    {
        if (kind != _pendingBattle || BattleAttemptId.Length == 0 ||
            (attemptId.Length > 0 && attemptId != BattleAttemptId))
            return;
        _pendingBattle = "";
        BattleAttemptId = "";
        if (kind == "practice")
        {
            if (won)
                Begin(1);
            else
                ReplayInvitation();
        }
        else if (kind == "duel")
            Begin(won ? 3 : 2);
    }

    public void ResumeAfterTutorial()
    {
        if (_pendingBattle != "tutorial")
            return;
        _pendingBattle = "";
        BattleAttemptId = "";
        Begin(1);
    }

    private void ReplayInvitation()
    {
        Begin(0, false);
        var cues = Cues(0);
        while (_cursor < cues.Count)
        {
            var command = cues[_cursor++].AsGodotArray();
            Apply(command, true);
            if (command[0].AsInt32() == 10 && command[1].AsInt32() == 30)
                break;
        }
        RenderPage();
        Checkpoint();
    }

    private void ClearStage()
    {
        foreach (var child in _stage.GetChildren()) child.Free();
        _sprites.Clear();
        _casts.Clear();
        _pendingEmotes.Clear();
        _itemFrame = null;
        _itemTween = null;
        _waitingForBlack = false;
        _lastVoicedKey = "";
        _logOpen = _skipConfirm = false;
        _hoverButton = -1;
    }

    private void Begin(int group, bool run = true)
    {
        ClearStage();
        _pendingBattle = "";
        _group = group;
        _cursor = 0;
        _page = "";
        _delay = 0f;
        _fadeTween?.Kill();
        _fade.Modulate = new Color(_fade.Modulate, 0f);
        RenderPage();
        if (run)
        {
            Checkpoint();
            Step();
        }
    }

    private int Option(string key)
    {
        if (!IsInstanceValid(OptionPreferences))
            return 1;
        var values = OptionPreferences is Preferences preferences
            ? preferences.Values
            : OptionPreferences.Get("values").AsGodotDictionary();
        return values.GetValueOrDefault(key, 1).AsInt32();
    }

    private void Reveal(float amount)
    {
        _revealed = Mathf.Min(_revealed + amount, _lastLetter - _firstLetter);
        for (int i = _firstLetter; i < _lastLetter; i++)
            _text.GetChild<Sprite2D>(i).Visible = i - _firstLetter < (int)_revealed;
    }

    private void PlayUiSe(int id) => CallAudio("PlaySe", "play_se", id);

    public override void _Process(double delta)
    {
        if (_page == TutorialPromptPage && _promptCanvas.Visible && _promptAlpha < 1f)
        {
            _promptAlpha = Mathf.Min(1f, _promptAlpha + (float)delta * 7.5f);
            _promptCanvas.Modulate = new Color(1, 1, 1, _promptAlpha);
        }
        if (!IsVisibleInTree() || _logOpen || _skipConfirm || _done || _rewardPhase.Length > 0 ||
            _pendingBattle.Length > 0 || _page == TutorialPromptPage)
            return;

        if (_page == "dialog" && _revealed < _lastLetter - _firstLetter)
        {
            int speed = Option("message");
            Reveal(speed == 2 || _fast ? 10000f : (float)delta * (speed == 0 ? 32f : 76f));
        }
        else if ((_auto || _fast) && _page.Length > 0)
        {
            _elapsed += (float)delta;
            if (_elapsed >= (_fast ? 0.10f : AutoWait[Mathf.Clamp(Option("auto_message"), 0, AutoWait.Length - 1)]))
                Advance();
            return;
        }
        if (_delay > 0f)
        {
            _delay = Mathf.Max(0f, _delay - (float)delta);
            if (_delay == 0f)
                Step();
        }
    }

    public void Advance()
    {
        if (_done || _logOpen || _skipConfirm || _pendingBattle.Length > 0 || _page == TutorialPromptPage)
            return;
        if (_rewardPhase.Length > 0)
        {
            if (_rewardPhase == "receipt")
                Finish();
            return;
        }
        _delay = 0f;
        _page = "";
        RenderPage();
        Step();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || _pendingBattle.Length > 0 || _done)
            return;
        if (_page == TutorialPromptPage || _skipConfirm)
        {
            HandleTutorialPrompt(@event);
            return;
        }
        if (_rewardPhase.Length > 0)
        {
            if (HandleRewardInput(@event))
                GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion motion && _page == "dialog" && !_logOpen)
        {
            int hover = FooterHit(((InputEventMouse)MakeInputLocal(motion)).Position);
            if (hover != _hoverButton) { _hoverButton = hover; UpdateFooter(); }
            return;
        }
        string action = StoryAction(@event);
        if (_logOpen)
        {
            if (action == "log" || @event.IsActionPressed("ui_cancel") || @event.IsActionPressed("ui_accept") ||
                @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                Command("log");
            else if (@event.IsActionPressed("ui_up") || @event.IsActionPressed("ui_down"))
                ScrollLog(@event.IsActionPressed("ui_up") ? 1 : -1);
            else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
                ScrollLog(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
            else
                return;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (action.Length > 0)
        {
            GetViewport().SetInputAsHandled();
            Command(action);
            return;
        }
        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            PlayUiSe(95);
            EmitSignal(SignalName.BackRequested);
        }
        else if (@event.IsActionPressed("ui_accept") || ScreenAssets.IsLeftClick(@event) ||
                 @event is InputEventScreenTouch { Pressed: true })
        {
            GetViewport().SetInputAsHandled();
            if (_page == "dialog" && _revealed < _lastLetter - _firstLetter)
                Reveal(10000f);
            else
            {
                if (_page == "dialog") PlayUiSe(105);
                Advance();
            }
        }
    }

    private bool HandleRewardInput(InputEvent @event)
    {
        bool choosing = _rewardPhase == "choose";
        if (@event.IsActionPressed("ui_cancel"))
            EmitSignal(SignalName.BackRequested);
        else if (choosing && (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right")))
            SelectRewardGroup(1 - _rewardGroup);
        else if (ScreenAssets.IsLeftClick(@event))
        {
            if (choosing)
            {
                var point = ((InputEventMouse)MakeInputLocal(@event)).Position;
                int hit = point.X < 960 ? 0 : 1;
                if (Mathf.Abs(point.X - (625f + hit * 670f)) < 220f && point.Y is > 240 and < 855)
                    ConfirmReward(hit);
            }
            else
                Advance();
        }
        else if (@event.IsActionPressed("ui_accept"))
        {
            if (choosing)
                ConfirmReward(_rewardGroup);
            else
                Advance();
        }
        else
            return false;
        return true;
    }

    private string StoryAction(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false } key)
            return key.Keycode switch { Key.Y => "log", Key.S => "skip", Key.X => "auto", Key.F => "fast", _ => "" };
        if (@event is InputEventJoypadButton { Pressed: true } pad)
            return pad.ButtonIndex switch
            {
                JoyButton.Y => "log", JoyButton.Start => "skip", JoyButton.X => "auto",
                JoyButton.RightShoulder => "fast", _ => ""
            };
        if (_page == "dialog" && !_logOpen && (ScreenAssets.IsLeftClick(@event) || @event is InputEventScreenTouch { Pressed: true }))
        {
            int hit = FooterHit(MakeInputLocal(@event) switch
            {
                InputEventMouse mouse => mouse.Position,
                InputEventScreenTouch touch => touch.Position,
                _ => Vector2.Zero
            });
            if (hit >= 0) return ButtonKeys[hit];
        }
        return "";
    }

    private static int FooterHit(Vector2 at)
    {
        if (at.Y is < 1015 or > 1080) return -1;
        float slant = Mathf.Clamp(1072 - at.Y, 0, 48);
        for (int i = ButtonEdges.Length - 1; i >= 0; i--)
            if (at.X >= ButtonEdges[i] + slant) return i;
        return -1;
    }

    private void UpdateFooter()
    {
        foreach (var (i, part) in _footerParts)
        {
            bool active = (i == 2 && _auto) || (i == 3 && _fast);
            part.Modulate = active ? new Color("ffdf7e") : i == _hoverButton ? new Color("9ce7ff") : Colors.White;
        }
    }

    private void ScrollLog(int step)
    {
        _logOffset = Mathf.Max(0, _logOffset + step);
        RenderPage();
    }

    private void Command(string action)
    {
        switch (action)
        {
            case "log":
                if (!_logOpen) { _logReveal = _revealed; _logElapsed = _elapsed; }
                _logOpen = !_logOpen;
                _logOffset = 0;
                _hoverButton = -1;
                PlayUiSe(_logOpen ? 97 : 95);
                RenderPage();
                if (!_logOpen) { Reveal(_logReveal); _elapsed = _logElapsed; }
                break;
            case "auto": case "fast":
                _auto = action == "auto" && !_auto;
                _fast = action == "fast" && !_fast;
                _elapsed = 0f;
                PlayUiSe(97);
                UpdateFooter();
                break;
            case "skip":
                _skipConfirm = true;
                _tutorialPromptFocus = 1;
                _promptCanvas.Modulate = Colors.White;
                _promptCanvas.Visible = true;
                _promptCanvas.QueueRedraw();
                PlayUiSe(97);
                break;
        }
    }

    private void RenderLog()
    {
        Art("log_bg", _presentation);
        _text.Put(_labels["log"].AsString(), new Vector2(725, 88), 470, 40, Colors.White, HorizontalAlignment.Center);
        var entries = new List<(int Group, int Message, int Speaker)>();
        for (int group = 0; group <= _group; group++)
        {
            var cues = Cues(group);
            int limit = group == _group ? _cursor : cues.Count;
            for (int i = 0; i < limit; i++)
            {
                var cue = cues[i].AsGodotArray();
                int message = cue[1].AsInt32();
                if (cue[0].AsInt32() == 10 && _save.HasSectionKey($"read_{group}", message.ToString()))
                    entries.Add((group, message, cue[2].AsInt32() >> 16));
            }
        }
        _logOffset = Mathf.Min(_logOffset, Mathf.Max(0, entries.Count - 1));
        int end = entries.Count - _logOffset;
        float y = 192f;
        for (int i = Mathf.Max(0, end - 4); i < end; i++)
        {
            var (group, message, speaker) = entries[i];
            var bar = Art("log_line", _presentation);
            if (bar != null)
                bar.Position += new Vector2(0, y);
            string name = speaker == 0 ? "" : _names.GetValueOrDefault(speaker.ToString(), "").AsString();
            _text.Put(name, new Vector2(206, y), 520, 34, Colors.White);
            _text.Put(Messages(group).GetValueOrDefault(message.ToString(), "").AsString(), new Vector2(290, y + 50), 1280, 42, Colors.White);
            y += 192f;
        }
    }

    private void Step()
    {
        if (_waitingForBlack)
        {
            _fadeTween?.Kill();
            _fade.Modulate = Colors.White;
            _waitingForBlack = false;
        }
        var cues = Cues(_group);
        while (_cursor < cues.Count)
        {
            Apply(cues[_cursor++].AsGodotArray(), false);
            if (_delay > 0f || _page.Length > 0)
            {
                RenderPage();
                if (_page.Length > 0)
                    Checkpoint();
                return;
            }
        }

        switch (_group)
        {
            case 0:
                _page = TutorialPromptPage;
                _tutorialPromptFocus = 0;
                _promptAlpha = 0f;
                _auto = _fast = false;
                _promptCanvas.Modulate = new Color(Colors.White, 0);
                PlayUiSe(119);
                Checkpoint();
                RenderPage();
                break;
            case 1:
                Begin(2);
                break;
            case 2:
                RequestBattle("duel");
                break;
            case 3:
                _save.SetValue("cleared", ClearEventId.ToString(), true);
                if (Claimed(0) && Claimed(1))
                {
                    Finish();
                    return;
                }
                _rewardGroup = Claimed(0) ? 1 : 0;
                _rewardPhase = "choose";
                _page = "reward";
                Checkpoint();
                RenderPage();
                break;
        }
    }

    private void DrawTutorialPrompt()
    {
        // The exported scenario has a localized Skip button, but no long skip question.
        string prompt = _skipConfirm ? _labels["skip"].AsString() + "?" : _tutorialPrompt["prompt"].AsString();
        ConfirmationWindow.Draw(_promptCanvas, LanguageCode, prompt,
            _tutorialPrompt["yes"].AsString(), _tutorialPrompt["no"].AsString(), _tutorialPromptFocus);
        if (!_skipConfirm)
            HeadingFont.For(LanguageCode).Draw(_promptCanvas, new Rect2(566, 432, 788, 32),
                _tutorialPrompt["title"].AsString(), OfficialWindow.InkDark, true);
    }

    private void HandleTutorialPrompt(InputEvent @event)
    {
        int prevFocus = _tutorialPromptFocus;
        int choice = -1;
        if (@event.IsActionPressed("ui_cancel"))
            choice = 1;
        else if (@event.IsActionPressed("ui_left"))
            _tutorialPromptFocus = 0;
        else if (@event.IsActionPressed("ui_right"))
            _tutorialPromptFocus = 1;
        else if (@event.IsActionPressed("ui_accept"))
            choice = _tutorialPromptFocus;
        else if (@event is InputEventMouse mouse)
        {
            int hit = ConfirmationWindow.Hit(((InputEventMouse)MakeInputLocal(mouse)).Position);
            if (hit >= 0)
            {
                _tutorialPromptFocus = hit;
                if (ScreenAssets.IsLeftClick(mouse))
                    choice = hit;
            }
        }
        else
            return;

        GetViewport().SetInputAsHandled();
        if (_tutorialPromptFocus != prevFocus) PlayUiSe(110);
        if (_skipConfirm && choice >= 0)
        {
            _skipConfirm = false;
            _promptCanvas.Hide();
            if (choice == 1) { PlayUiSe(95); return; }
            CallAudio("StopAll", "stop_all");
            _currentBgm = -1;
            _auto = _fast = false;
            _fadeTween?.Kill();
            _fade.Modulate = new Color(Colors.White, 0);
            ClearStage();
            PlayUiSe(97);
            _cursor = Cues(_group).Count;
            Advance();
        }
        else if (choice == 0)
        {
            PlayUiSe(97);
            _pendingBattle = "tutorial";
            TutorialCourse = 0;
            BattleAttemptId = "";
            _page = "";
            Checkpoint();
            RenderPage();
            EmitSignal(SignalName.TutorialRequested);
        }
        else if (choice == 1)
        {
            PlayUiSe(95);
            // Declining the numbered lessons and completing them share the 1001 → 1002 continuation.
            // An old save with a pending practice match is still handled by RestoreCheckpoint.
            BattleAttemptId = "";
            Begin(1);
        }
        else
            _promptCanvas.QueueRedraw();
    }

    private void RequestBattle(string kind)
    {
        _pendingBattle = kind;
        using var crypto = new Crypto();
        BattleAttemptId = System.Convert.ToHexStringLower(crypto.GenerateRandomBytes(16));
        Checkpoint();
        EmitSignal(SignalName.BattleRequested, kind);
    }

    private bool Claimed(int group) => _save.HasSectionKey("story_reward_claims", $"1.{group}");

    public void SelectRewardGroup(int group)
    {
        if (_rewardPhase != "choose" || group is < 0 or > 1 || Claimed(group))
            return;
        _rewardGroup = group;
        Checkpoint();
        RenderPage();
    }

    public bool ConfirmReward(int group)
    {
        if (_rewardPhase != "choose" || group is < 0 or > 1 || Claimed(group))
            return false;
        string key = RewardCards[group].ToString();
        string before = _save.EncodeToText();
        int previousGroup = _rewardGroup;
        _rewardGroup = group;
        _rewardPhase = "receipt";
        _save.SetValue("story_reward_claims", $"1.{group}", true);
        int owned = _save.GetValue("owned_reward_cards", key, 0).AsInt32();
        _save.SetValue("owned_reward_cards", key, owned + 1);
        if (!Checkpoint())
        {
            _save.Clear();
            _save.Parse(before);
            _rewardGroup = previousGroup;
            _rewardPhase = "choose";
            return false;
        }
        RenderPage();
        CallAudio("PlaySe", "play_se", 94); // SE_COM_ADV_ITEMGET.wav
        return true;
    }

    private void Finish()
    {
        _done = true;
        _rewardPhase = "";
        _save.EraseSection("checkpoint");
        Commit();
        EmitSignal(SignalName.StoryFinished);
    }

    private void Apply(Array command, bool seeking)
    {
        int op = command[0].AsInt32();
        int a = command[1].AsInt32();
        int b = command[2].AsInt32();
        switch (op)
        {
            case 1: ShowSprite("background", $"bg{a}", -10); break;
            case 2: Remove("background"); break;
            case 5:
                RemoveActor(a, 0);
                _casts[a] = new Cast(b >> 16, b & 65535, command[4].AsInt32());
                ShowActor(a, seeking ? 0 : CueSeconds(command[3].AsInt32() >> 16));
                if (_pendingEmotes.Remove(a, out int emote)) ShowEmote(a, emote);
                break;
            case 6:
                _pendingEmotes.Remove(a);
                RemoveActor(a, seeking || _fade.Modulate.A >= 1 ? 0 : CueSeconds(b >> 16));
                break;
            case 7 when _casts.TryGetValue(a, out var moving):
                moving.Lane = b & 65535;
                moving.Movement?.Kill();
                if (seeking) moving.Anchor.Position = new Vector2(Lane(a), 0);
                else
                {
                    moving.Movement = moving.Anchor.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    moving.Movement.TweenProperty(moving.Anchor, "position:x", Lane(a), CueSeconds(b >> 16));
                }
                break;
            case 8 when _casts.TryGetValue(a, out var expressing):
                expressing.Expression = b;
                SetPortrait(expressing);
                break;
            case 10:
            case 115:
                _messageId = a;
                _speaker = op == 10 ? b >> 16 : 0;
                _page = op == 10 ? "dialog" : "location";
                break;
            case 11: _page = ""; break;
            case 13: ShowItemDisplay($"item{a}", !seeking); break;
            case 14: HideItemDisplay(!seeking); break;
            case 15:
                _currentBgm = a;
                _currentBgmVolume = b > 0 ? b : 100;
                if (!seeking)
                    CallAudio("PlayBgm", "play_bgm", a, _currentBgmVolume);
                break;
            case 16:
                _currentBgm = -1;
                if (!seeking)
                    CallAudio("FadeBgm", "fade_bgm", a);
                break;
            case 17 when !seeking: CallAudio("PlaySe", "play_se", a); break;
            case 19 when !seeking: CallAudio("StopSe", "stop_se", a); break;
            case 20 when !seeking: _delay = a / 1000f; break;
            case 21 when !seeking: ShakeStage(a, b); break;
            case 23: FadeScreen(0f, a, b, seeking); break;
            case 24: FadeScreen(1f, a, b, seeking); break;
            case 40 when !seeking: BounceActor(a); break;
            case 89:
                _intro = a;
                _page = "intro";
                break;
            case 110 when b >= 0 && b < EmoteRoots.Length:
                // Group 0 row 106 queues the shout before its actor enters at 107.
                if (_casts.ContainsKey(a)) ShowEmote(a, b);
                else _pendingEmotes[a] = b;
                break;
            case 111: _pendingEmotes.Remove(a); Remove($"effect{a}"); break;
            case 120:
                _currentBgmVolume = a;
                if (!seeking)
                    CallAudio("SetBgmVolume", "set_bgm_volume", a, b);
                break;
        }
    }

    private static float CueSeconds(int selector) => DurationTicks[selector >= 0 && selector < DurationTicks.Length ? selector : 0] / 60f;

    private void FadeScreen(float alpha, int selector, int color, bool instant)
    {
        _fadeTween?.Kill();
        _fade.Color = color == 2 ? Colors.White : Colors.Black;
        if (instant)
        {
            _fade.Modulate = new Color(_fade.Modulate, alpha);
            return;
        }
        float seconds = CueSeconds(selector);
        _fadeTween = CreateTween();
        _fadeTween.TweenProperty(_fade, "modulate:a", alpha, seconds);
        if (alpha == 1)
        {
            // Background replacement and removals following op 24 must occur under the fade.
            _waitingForBlack = true;
            _delay = seconds;
        }
    }

    private void ShakeStage(int kind, int parameter)
    {
        float amplitude = kind >= 2 ? 14f : 8f;
        int repeats = Mathf.Clamp(parameter & 15, 2, 6);
        var tween = CreateTween();
        for (int i = 0; i < repeats; i++)
        {
            float sign = i % 2 == 0 ? -1f : 1f;
            tween.TweenProperty(_stage, "position", new Vector2(amplitude * sign, amplitude * 0.4f * sign), 0.04);
            tween.TweenProperty(_stage, "position", Vector2.Zero, 0.04);
        }
    }

    private void BounceActor(int slot)
    {
        if (!_sprites.TryGetValue($"actor{slot}", out var actor))
            return;
        float y = actor.Position.Y;
        var tween = actor.CreateTween();
        tween.TweenProperty(actor, "position:y", y - 26f, 0.09).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(actor, "position:y", y, 0.09).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
    }

    private static GtsfScene PlayLayer(Node2D parent, string file, string root, bool loop = false)
    {
        string path = ArtPath + file;
        if (!FileAccess.FileExists(path))
            return null;
        var layer = new GtsfScene();
        parent.AddChild(layer);
        if (layer.LoadInterface(path, ArtPath) == Error.Ok && layer.ShowRoot(root) == Error.Ok)
        {
            layer.Play(60f, loop);
            return layer;
        }
        layer.Free();
        return null;
    }

    private void ShowEmote(int slot, int index)
    {
        string key = $"effect{slot}";
        Remove(key);
        var anchor = _casts[slot].Anchor;
        var layer = PlayLayer(anchor, "adv_emote.json", EmoteRoots[index], true);
        if (layer != null)
        {
            layer.ZIndex = 9;
            layer.ZAsRelative = false;
            layer.Position = index == 12 ? new Vector2(760, -25) : new Vector2(780, 95);
            _sprites[key] = layer;
            return;
        }
        var effect = Art($"emote{Emotes[index]}", anchor);
        if (effect == null) return;
        effect.ZIndex = 9;
        effect.ZAsRelative = false;
        effect.Position = new Vector2(960 - effect.Texture.GetWidth() * 0.5f, index == 12 ? -20 : 120);
        _sprites[key] = effect;
    }

    private int Lane(int slot)
    {
        int lane = _casts[slot].Lane;
        return lane >= 0 && lane < Lanes.Length ? Lanes[lane] : 0;
    }

    private void ShowActor(int slot, float seconds)
    {
        var cast = _casts[slot];
        var anchor = new Node2D { Position = new Vector2(Lane(slot), 0), ZIndex = slot };
        _stage.AddChild(anchor);
        _sprites[$"actor{slot}"] = cast.Anchor = anchor;
        SetPortrait(cast);
        if (seconds <= 0) return;
        anchor.Modulate = new Color(Colors.White, 0);
        cast.Entrance = anchor.CreateTween();
        cast.Entrance.TweenProperty(anchor, "modulate:a", 1f, seconds);
    }

    private void SetPortrait(Cast cast)
    {
        // Expression changes have different art origins. Preserve the actor's lane
        // movement, opacity and attached emote when replacing just the portrait.
        var portrait = Art($"ch{cast.Id}_{cast.Expression}", cast.Anchor);
        if (portrait == null) return;
        if (cast.Portrait != null)
        {
            portrait.Modulate = cast.Portrait.Modulate;
            cast.Tint?.Kill();
            cast.Portrait.Free();
        }
        cast.Portrait = portrait;
    }

    private void RemoveActor(int slot, float seconds)
    {
        if (!_casts.Remove(slot, out var cast)) return;
        _sprites.Remove($"effect{slot}");
        _sprites.Remove($"actor{slot}");
        cast.Entrance?.Kill();
        if (seconds <= 0) { cast.Anchor.Free(); return; }
        var tw = cast.Anchor.CreateTween();
        tw.TweenProperty(cast.Anchor, "modulate:a", 0f, seconds);
        tw.TweenCallback(Callable.From(cast.Anchor.QueueFree));
    }

    private void ShowItemDisplay(string image, bool animate)
    {
        HideItemDisplay(false);
        // Both supplied item bitmaps already include the frame and shadow.
        _itemFrame = ShowSprite("item", image, 12);
        if (_itemFrame == null) return;
        _itemFrame.Name = "ItemDisplayFrame";
        if (!animate) return;
        _itemFrame.Modulate = new Color(Colors.White, 0);
        _itemTween = _itemFrame.CreateTween();
        _itemTween.TweenProperty(_itemFrame, "modulate:a", 1f, 0.22);
    }

    private void HideItemDisplay(bool animate)
    {
        if (!_sprites.Remove("item", out var item)) return;
        _itemFrame = null;
        _itemTween?.Kill();
        if (!animate) { item.Free(); return; }
        _itemTween = item.CreateTween();
        _itemTween.TweenProperty(item, "modulate:a", 0f, 0.16);
        _itemTween.TweenCallback(Callable.From(item.QueueFree));
    }

    private void Remove(string key)
    {
        if (_sprites.Remove(key, out var sprite))
            sprite.Free();
    }

    private Sprite2D Art(string key, Node2D parent)
    {
        if (!_positions.TryGetValue(key, out var position))
            return null;
        if (!_bitmaps.TryGetValue(key, out var bitmap))
        {
            bitmap = ScreenAssets.Png(ArtPath + key + ".png");
            if (bitmap == null)
                return null;
            _bitmaps[key] = bitmap;
        }
        var sprite = new Sprite2D { Centered = false, Texture = bitmap, Position = ScreenAssets.Point(position) };
        parent.AddChild(sprite);
        return sprite;
    }

    private Sprite2D ShowSprite(string key, string image, int z)
    {
        Remove(key);
        var sprite = Art(image, _stage);
        if (sprite != null)
        {
            sprite.ZIndex = z;
            _sprites[key] = sprite;
        }
        return sprite;
    }

    private Sprite2D RewardCard(int group, Vector2 center, float height)
    {
        var texture = GD.Load<Texture2D>($"res://screens/fight/textures/{RewardCards[group]}.webp");
        var card = new Sprite2D { Texture = texture, Position = center };
        if (texture != null)
            card.Scale = Vector2.One * height / texture.GetHeight();
        _presentation.AddChild(card);
        return card;
    }

    private void RenderReward()
    {
        Art("bg7", _presentation);
        if (_rewardPhase == "receipt")
        {
            Art("reward_result", _presentation);
            PlayLayer(_presentation, "adv_clear.json", "MAID_ADV_CLEAR_IN");
            RewardCard(_rewardGroup, new Vector2(1500, 539), 480);
            _text.Put(_rewardLabels[3].AsString(), new Vector2(218, 414), 750, 50, Colors.White);
            _text.Put(RewardCodes[_rewardGroup] + " ×1", new Vector2(98, 503), 1050, 48, StoryInk);
        }
        else
        {
            Art("log_bg", _presentation);
            _text.Put(_rewardLabels[0].AsString(), new Vector2(725, 85), 470, 40, Colors.White, HorizontalAlignment.Center);
            for (int i = 0; i < RewardCards.Length; i++)
            {
                float x = 625f + i * 670f;
                bool selected = i == _rewardGroup;
                var card = RewardCard(i, new Vector2(x, 500), selected ? 478f : 430f);
                card.Modulate = Claimed(i) ? new Color("555555") : selected ? Colors.White : new Color("a1a1a1");
                _text.Put(RewardCodes[i] + " ×1", new Vector2(x - 245f, 790), 490, 44, Colors.White, HorizontalAlignment.Center);
            }
        }
    }

    private static readonly Color StoryInk = new("282a30");

    private void RenderPage()
    {
        _footerParts.Clear();
        foreach (var child in _presentation.GetChildren())
            child.Free();
        _text.Clear();
        _firstLetter = 0;
        _lastLetter = 0;
        _revealed = 0f;
        _elapsed = 0f;
        _promptCanvas.Visible = _page == TutorialPromptPage && _pendingBattle.Length == 0;
        if (_promptCanvas.Visible)
        {
            _promptCanvas.QueueRedraw();
            return;
        }
        if (_logOpen)
        {
            RenderLog();
            return;
        }
        if (_page == "reward")
        {
            RenderReward();
            return;
        }

        switch (_page)
        {
            case "dialog":
                RenderDialog(Messages(_group).GetValueOrDefault(_messageId.ToString(), "").AsString());
                break;
            case "location":
                Art("location", _presentation);
                _text.Put(Messages(_group).GetValueOrDefault(_messageId.ToString(), "").AsString(),
                    new Vector2(210, 505), 1500, 50, Colors.White, HorizontalAlignment.Center);
                break;
            case "intro":
                bool right = _intro % 2 == 0;
                PlayLayer(_presentation, "adv_intro.json", right ? "MAID_INTRO_R_IN" : "MAID_INTRO_L_IN");
                Art($"intro{_intro}", _presentation);
                Art($"intro_name{_intro}_{LanguageCode}", _presentation);
                _text.Put(_descriptions.GetValueOrDefault(_intro.ToString(), "").AsString(),
                    new Vector2(right ? 647 : 500, 686), 820, 42, Colors.White);
                break;
        }
    }

    private void RenderDialog(string line)
    {
        foreach (var cast in _casts.Values)
        {
            if (cast.Portrait == null) continue;
            var tone = _speaker > 0 && cast.Id != _speaker ? new Color("7e7e7e") : Colors.White;
            cast.Tint?.Kill();
            cast.Tint = cast.Portrait.CreateTween();
            cast.Tint.TweenProperty(cast.Portrait, "modulate", tone, 0.14);
        }
        // The continue marker is already part of the supplied dialog bitmap.
        Art("dialog", _presentation);
        if (_speaker > 0)
        {
            var nameplate = Art("nameplate", _presentation);
            string speaker = _names.GetValueOrDefault(_speaker.ToString(), "").AsString();
            if (nameplate != null)
                nameplate.Draw += () => HeadingFont.For(LanguageCode).Draw(nameplate,
                    new Rect2(new Vector2(132, 751) - nameplate.Position, new Vector2(400, 27)), speaker, new Color("e8ebef"), true);
        }
        _firstLetter = _text.GetChildCount();
        _text.Put(line, new Vector2(464, 810), 1100, 50, StoryInk, factor: LanguageCode is "en" or "es" ? 1.34f : 1.3f);
        _lastLetter = _text.GetChildCount();
        Reveal(Option("message") == 2 ? 10000f : 0f);

        var footer = Art("footer", _presentation);
        if (footer != null)
            footer.Draw += () =>
            {
                foreach (int x in ButtonEdges)
                    footer.DrawLine(new Vector2(x, 57), new Vector2(x + 45, 8), new Color("666971"), 2, true);
            };
        for (int i = 0; i < ButtonKeys.Length; i++)
        {
            string key = ButtonKeys[i];
            var icon = Art("button_" + key, _presentation);
            if (icon != null) _footerParts.Add((i, icon));
            int first = _text.GetChildCount();
            _text.Put(_labels[key].AsString(), new Vector2(ButtonX[i], 1030), 213, 32, Colors.White, factor: 0.88f);
            for (int j = first; j < _text.GetChildCount(); j++) _footerParts.Add((i, _text.GetChild<Sprite2D>(j)));
        }
        UpdateFooter();

        string voiceKey = $"{_group}:{_messageId}";
        if (voiceKey != _lastVoicedKey && CallAudio("PlayDialogueVoice", "play_dialogue_voice", _group, _messageId))
            _lastVoicedKey = voiceKey;
    }
}
