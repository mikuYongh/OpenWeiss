using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.Audio;
using WsoGodot.Battle;
using WsoGodot.Screens.DeckSelect;
using WsoGodot.Screens.Fight;
using WsoGodot.Screens.FightMenu;
using WsoGodot.Screens.Language;
using WsoGodot.Screens.MainMenu;
using WsoGodot.Screens.Options;
using WsoGodot.Screens.Result;
using WsoGodot.Screens.Story;
using WsoGodot.Screens.Title;
using WsoGodot.Screens.Tutorial;
using WsoGodot.Screens.Vs;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens;

public partial class ScreenFlow : Node
{
    public const string TitlePath = "res://screens/title/title_screen.tscn";
    public const string LanguagePath = "res://screens/language/language.tscn";
    public const string MenuPath = "res://screens/main_menu/main_menu.tscn";
    public const string FightMenuPath = "res://screens/fight_menu/fight_menu.tscn";
    public const string DecksPath = "res://screens/deck_select/deck_select.tscn";
    public const string FightPath = "res://screens/fight/fight.tscn";
    public const string VsPath = "res://screens/vs/vs_screen.tscn";
    public const string ResultPath = "res://screens/result/result.tscn";
    public const string StoryPath = "res://screens/story/story.tscn";
    public const string TutorialPath = "res://screens/tutorial/tutorial.tscn";
    public const string OptionsPath = "res://screens/options/options.tscn";
    public const string AudioPath = "res://audio/front_end_audio.tscn";
    public const string SettingsPath = "user://preferences.cfg";

    private static readonly HashSet<string> Languages = new() { "en", "ja", "zh-CN", "ko", "es" };

    public Node Current { get; private set; }
    public FrontEndAudio Audio { get; private set; }
    public string Language { get; private set; } = "en";
    public Preferences OptionPreferences { get; private set; }
    public WspLedger WspLedger { get; } = new();

    private readonly ConfigFile _preferences = new();
    private readonly GDictionary _levels = new() { ["bgm"] = 100, ["se"] = 100, ["voice"] = 100 };
    private string _playerDeck = "";
    private string _opponentDeck = "";
    private string _pickingRole = "player";
    private readonly RandomNumberGenerator _matchRng = new();
    private string _storyBattleKind = "";
    private string _storyAttemptId = "";
    private StoryScreen _heldStory;
    private CanvasLayer _resultOverlay;
    private CanvasLayer _vsOverlay;
    private string _matchId = "";

    public override void _Ready()
    {
        _matchRng.Randomize();
        OptionPreferences = new Preferences();
        AddChild(OptionPreferences);

        if (ResourceLoader.Exists(AudioPath, "PackedScene"))
        {
            Audio = GD.Load<PackedScene>(AudioPath).Instantiate<FrontEndAudio>();
            AddChild(Audio);
        }

        bool configured = _preferences.Load(SettingsPath) == Error.Ok && _preferences.HasSectionKey("display", "language");
        foreach (string ch in new[] { "bgm", "se", "voice" })
            ApplySound(ch, _preferences.GetValue("sound", ch, _levels[ch]).AsInt32(), false);

        if (configured)
        {
            Language = _preferences.GetValue("display", "language", "en").AsString();
            configured = Languages.Contains(Language);
        }

        if (!configured && ResourceLoader.Exists(LanguagePath, "PackedScene"))
            Open(LanguagePath);
        else
            Open(TitlePath);
    }

    private void ApplySound(string channel, int value, bool persist = true)
    {
        if (!_levels.ContainsKey(channel)) return;
        int clamped = Mathf.Clamp(value, 0, 100);
        _levels[channel] = clamped;
        int bus = AudioServer.GetBusIndex(channel);
        if (bus < 0)
        {
            AudioServer.AddBus();
            bus = AudioServer.BusCount - 1;
            AudioServer.SetBusName(bus, channel);
        }
        OptionPreferences.SetMasterLevel(channel, clamped);
        if (Audio != null && IsInstanceValid(Audio))
        {
            if (Audio.Music != null) Audio.Music.Bus = "bgm";
            if (Audio.Effect != null) Audio.Effect.Bus = "se";
            if (Audio.Voice != null) Audio.Voice.Bus = "voice";
        }
        if (persist)
        {
            _preferences.SetValue("sound", channel, clamped);
            _preferences.Save(SettingsPath);
            if (channel == "se") Audio?.PlaySelect();
            else if (channel == "voice") Audio?.PlayCommonVoice(1, 1);
        }
    }

    private void ChangeLanguage(string code)
    {
        if (!Languages.Contains(code)) return;
        Language = code;
        _preferences.SetValue("display", "language", code);
        _preferences.Save(SettingsPath);
        _heldStory?.ChangeLanguage(code);
        if (Current is FightScreen battle) battle.ChangeLanguage(code);
        if (Current is TutorialScreen tutorial)
        {
            tutorial.StoryPrompt = _heldStory?.TutorialPrompt;
            tutorial.ChangeLanguage(code);
        }
    }

    internal void ConfigureOptions(OptionsScreen opt)
    {
        opt.LanguageCode = Language;
        opt.OptionPreferences = OptionPreferences;
        opt.SoundValues = _levels.Duplicate();
        opt.SoundChanged += (ch, val) => ApplySound(ch, val, true);
        opt.LanguageChanged += ChangeLanguage;
        opt.SelectionChanged += () => Audio?.PlaySelect();
        opt.TabChanged += () => Audio?.PlayTab();
        opt.ConfirmSound += () => Audio?.PlayConfirm();
        opt.CancelSound += () => Audio?.PlayCancel();
    }

    private void OnLanguageConfirmed(string code)
    {
        if (!Languages.Contains(code)) return;
        Language = code;
        _preferences.SetValue("display", "language", code);
        var err = _preferences.Save(SettingsPath);
        if (err != Error.Ok) GD.PushError($"Cannot save language preference: {err}");
        Open(TitlePath);
    }

    private static bool HasLoadableSave()
    {
        using var save = new ConfigFile();
        if (save.Load("user://story-001.cfg") != Error.Ok) return false;
        if (save.GetValue("cleared", "1004", false).AsBool()) return true;
        var gVar = save.GetValue("checkpoint", "group", -1);
        var cVar = save.GetValue("checkpoint", "cursor", -1);
        if (gVar.VariantType != Variant.Type.Int || cVar.VariantType != Variant.Type.Int) return false;
        int group = gVar.AsInt32();
        int cursor = cVar.AsInt32();
        if (group < 0 || cursor < 0) return false;
        var cues = Json.ParseString(FileAccess.GetFileAsString("res://screens/story/data/prologue-cues.json")).AsGodotArray();
        return group < cues.Count && cursor <= cues[group].AsGodotArray().Count;
    }

    public Node Open(string path, string deckA = "", string deckB = "", long seed = 1, int firstSeat = -1, string kind = "", bool useJanken = false, bool resumeTitleOptions = false, int storyDirectTutorial = -1, bool deferOpening = false)
    {
        if (!ResourceLoader.Exists(path, "PackedScene")) return null;
        var packed = GD.Load<PackedScene>(path);
        if (packed == null) return null;
        var next = packed.Instantiate();

        OptionPreferences?.SetBattleAudio(path == FightPath);

        switch (next)
        {
            case LanguageScreen langScr:
                langScr.LanguageCode = Language;
                langScr.SelectionChanged += () => Audio?.PlaySelect();
                langScr.LanguageConfirmed += code =>
                {
                    Audio?.PlayConfirm();
                    CallDeferred(MethodName.OnLanguageConfirmed, code);
                };
                break;

            case TitleScreen title:
                title.LanguageCode = Language;
                title.HasLoadableSave = HasLoadableSave();
                title.ResumeOptions = resumeTitleOptions;
                title.StartRequested += () => CallDeferred(MethodName.OpenMenuDeferred);
                title.OptionsRequested += () => CallDeferred(MethodName.OpenOptionsDeferred);
                title.NewGameConfirmed += () => CallDeferred(MethodName.OnNewGameConfirmed);
                title.QuitRequested += () => GetTree().CallDeferred(SceneTree.MethodName.Quit);
                title.SelectionChanged += () => Audio?.PlaySelect();
                title.GridAccepted += () => Audio?.PlayTitleGridConfirm();
                title.GridOpened += () => Audio?.PlayTitleConfirm();
                title.UnavailableRequested += () => Audio?.PlayCancel();
                break;

            case MainMenu.MainMenu menu:
                menu.LanguageCode = Language;
                menu.EntryRequested += entry => CallDeferred(MethodName.OnEntry, entry);
                menu.BackRequested += () => CallDeferred(MethodName.BackTo, TitlePath, true);
                menu.SelectionChanged += () => Audio?.PlaySelect();
                menu.UnavailableRequested += () => Audio?.PlayCancel();
                break;

            case FightMenu.FightMenu fm:
                fm.LanguageCode = Language;
                fm.ChoosePlayerDeck += () => CallDeferred(MethodName.ChooseDeck, "player");
                fm.ChooseCpuDeck += () => CallDeferred(MethodName.ChooseDeck, "cpu");
                fm.StartRequested += (a, b) => CallDeferred(MethodName.StartMatch, a, b, "");
                fm.BackRequested += () => CallDeferred(MethodName.BackTo, MenuPath, false);
                fm.SelectionChanged += () => Audio?.PlaySelect();
                break;

            case DeckSelect.DeckSelect ds:
                ds.LanguageCode = Language;
                ds.DeckSelected += name => CallDeferred(MethodName.OnDeck, name);
                ds.BackRequested += () => CallDeferred(MethodName.BackTo, FightMenuPath, false);
                ds.SelectionChanged += () => Audio?.PlaySelect();
                ds.ConfirmSound += () => Audio?.PlayConfirm();
                ds.CancelSound += () => Audio?.PlayCancel();
                break;

            case OptionsScreen opt:
                ConfigureOptions(opt);
                bool fromTitle = Current != null && IsInstanceValid(Current) && Current.SceneFilePath == TitlePath;
                opt.BackRequested += () => CallDeferred(MethodName.BackTo, fromTitle ? TitlePath : MenuPath, fromTitle);
                break;

            case StoryScreen story:
                story.LanguageCode = Language;
                story.OptionPreferences = OptionPreferences;
                story.BattleRequested += k => CallDeferred(MethodName.OnStoryBattle, k);
                story.TutorialRequested += () => CallDeferred(MethodName.OnStoryTutorial);
                story.StoryFinished += () => CallDeferred(MethodName.OpenMenuDeferred);
                story.BackRequested += () => CallDeferred(MethodName.BackTo, MenuPath, false);
                break;

            case TutorialScreen tut:
                tut.LanguageCode = Language;
                tut.OptionPreferences = OptionPreferences;
                tut.StoryDirectCourse = storyDirectTutorial;
                tut.BackRequested += () => CallDeferred(MethodName.BackTo, MenuPath, false);
                tut.StoryTutorialFinished += () => CallDeferred(MethodName.OnStoryTutorialFinished);
                break;

            case FightScreen fight:
                fight.LanguageCode = Language;
                fight.OptionPreferences = OptionPreferences;
                fight.DeferOpening = deferOpening;
                if (OptionPreferences != null) fight.FightPreferences = OptionPreferences.FightValues();
                if (!string.IsNullOrEmpty(deckA) && !string.IsNullOrEmpty(deckB))
                    fight.PrepareMatch(deckA, deckB, seed, firstSeat, kind, useJanken);
                string capturedMatchId = _matchId;
                fight.MatchFinished += w => CallDeferred(MethodName.OnMatchFinished, w, capturedMatchId);
                fight.BackRequested += () => CallDeferred(MethodName.LeaveFight, capturedMatchId);
                break;
        }

        DismissVs();
        DismissResultOverlay();
        var previous = Current;
        Current = next;
        if (previous != null && IsInstanceValid(previous))
        {
            RemoveChild(previous);
            if (previous != _heldStory) previous.QueueFree();
        }
        AddChild(next);

        if (next is FightMenu.FightMenu fightMenu)
        {
            if (!string.IsNullOrEmpty(_playerDeck)) fightMenu.ApplySelectedDeck("player", _playerDeck);
            if (!string.IsNullOrEmpty(_opponentDeck)) fightMenu.ApplySelectedDeck("cpu", _opponentDeck);
        }

        if (path == TitlePath) Audio?.PlayTitleMusic();
        else if (path is MenuPath or FightMenuPath) Audio?.PlayMenuMusic();
        else if (path == StoryPath) Audio?.StopMusic();

        return next;
    }

    private void OpenMenuDeferred() => Open(MenuPath);
    private void OpenOptionsDeferred() => Open(OptionsPath);

    private void BackTo(string path, bool resumeTitleOptions)
    {
        Audio?.PlayCancel();
        Open(path, resumeTitleOptions: resumeTitleOptions);
    }

    private void DismissVs()
    {
        bool hadVs = _vsOverlay != null && IsInstanceValid(_vsOverlay);
        if (hadVs)
        {
            _vsOverlay.QueueFree();
            _vsOverlay = null;
        }
        if (hadVs && Current is FightScreen fight && IsInstanceValid(fight) && fight.DeferOpening)
            fight.BeginOpeningSequence();
    }

    private void OnNewGameConfirmed()
    {
        string source = ProjectSettings.GlobalizePath("user://story-001.cfg");
        if (FileAccess.FileExists(source))
        {
            string backup = $"{source}.{new Crypto().GenerateRandomBytes(8).HexEncode()}.bak";
            var err = DirAccess.RenameAbsolute(source, backup);
            if (err != Error.Ok)
            {
                GD.PushError($"Cannot preserve previous story save: {err}");
                Open(TitlePath, resumeTitleOptions: true);
                return;
            }
        }
        Open(MenuPath);
    }

    private void OnEntry(StringName entry)
    {
        Audio?.PlayMenuConfirm();
        switch (entry.ToString())
        {
            case "fight": Open(FightMenuPath); break;
            case "tut": Open(TutorialPath); break;
            case "story": Open(StoryPath); break;
            case "option": Open(OptionsPath); break;
        }
    }

    private void ChooseDeck(string role)
    {
        Audio?.PlayConfirm();
        _pickingRole = role;
        Open(DecksPath);
    }

    private void OnDeck(string deckName)
    {
        Audio?.PlayConfirm();
        if (_pickingRole == "cpu") _opponentDeck = deckName;
        else _playerDeck = deckName;
        Open(FightMenuPath);
    }

    public void StartMatch(string a, string b, string kind = "")
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return;
        StartSeededMatch(a, b, _matchRng.Randi(), kind);
    }

    internal void StartSeededMatch(string a, string b, long seed, string kind = "")
    {
        using var crypto = new Crypto();
        _matchId = crypto.GenerateRandomBytes(16).HexEncode();
        bool isStory = kind is "practice" or "duel";
        int firstSeat = isStory ? 0 : -1;
        bool useJanken = !isStory;
        var vsScene = ResourceLoader.Exists(VsPath, "PackedScene") ? GD.Load<PackedScene>(VsPath) : null;
        var vs = vsScene?.InstantiateOrNull<VsScreen>();
        if (Open(FightPath, a, b, seed, firstSeat, kind, useJanken, deferOpening: vs != null) != null)
        {
            Audio?.StopMusic();
            if (vs != null) ShowVsIntro(vs, a, b, kind);
        }
        else
            vs?.Free();
    }

    private void ShowVsIntro(VsScreen vs, string a, string b, string kind)
    {
        var overlay = new CanvasLayer { Layer = 9 };
        _vsOverlay = overlay;
        AddChild(overlay);
        int oppChr = kind == "duel" ? 101 : 2;
        vs.Configure(a, b, Language, 1, oppChr);
        vs.Duration = 1.75;
        vs.Finished += () => Callable.From(() =>
        {
            if (IsInstanceValid(this) && _vsOverlay == overlay) DismissVs();
        }).CallDeferred();
        overlay.AddChild(vs);
        Audio?.PlayVersusSe();
    }

    private void OnStoryTutorial()
    {
        if (Current is not StoryScreen story) return;
        _heldStory = story;
        var tutorial = (TutorialScreen)Open(TutorialPath, storyDirectTutorial: story.TutorialCourse);
        tutorial.StoryPrompt = story.TutorialPrompt;
        tutorial.CourseStarted += story.SaveTutorialCourse;
    }

    private void OnStoryTutorialFinished()
    {
        if (_heldStory == null || !IsInstanceValid(_heldStory))
        {
            Open(MenuPath);
            return;
        }
        var tutNode = Current;
        if (tutNode != null && IsInstanceValid(tutNode))
        {
            RemoveChild(tutNode);
            tutNode.QueueFree();
        }
        Current = _heldStory;
        _heldStory = null;
        AddChild(Current);
        ((StoryScreen)Current).ResumeAfterTutorial();
    }

    private void OnStoryBattle(string kind)
    {
        if (Current is not StoryScreen story) return;
        var config = story.MatchConfiguration(kind);
        if (config.Count < 2 || !ResourceLoader.Exists(FightPath, "PackedScene")) return;
        _storyBattleKind = kind;
        _storyAttemptId = story.BattleAttemptId;
        _heldStory = story;
        StartMatch(config[0].AsString(), config[1].AsString(), kind);
    }

    private void OnMatchFinished(int winner, string finishedMatch)
    {
        if (finishedMatch != _matchId || (_resultOverlay != null && IsInstanceValid(_resultOverlay)) || Current is not FightScreen fight)
            return;
        DismissVs();

        string history = $"user://match-{_matchId}.cfg";
        if (!FileAccess.FileExists(history))
        {
            using var record = new ConfigFile();
            record.SetValue("result", "winner", winner);
            record.SetValue("result", "turn", fight.Snapshot().GetValueOrDefault("turn", 0));
            string tmp = history + ".tmp";
            var err = record.Save(tmp);
            if (err == Error.Ok)
                err = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(tmp), ProjectSettings.GlobalizePath(history));
            if (err != Error.Ok) GD.PushError($"Cannot commit match result: {err}");
        }

        var stats = fight.MatchStatistics();
        bool awardWsp = _storyBattleKind != "practice";
        var receipt = awardWsp ? WspLedger.CommitMatch(finishedMatch, stats, Language, true) : new GDictionary();

        fight.SetProcessUnhandledInput(false);
        _resultOverlay = new CanvasLayer { Layer = 10 };
        AddChild(_resultOverlay);
        var result = GD.Load<PackedScene>(ResultPath).Instantiate<ResultScreen>();
        result.Winner = winner;
        result.LanguageCode = Language;
        result.Settlement = receipt;
        result.ContinueRequested += () => CallDeferred(MethodName.DismissResult, winner, finishedMatch);
        _resultOverlay.AddChild(result);
        fight.PlayResultAudio(winner, finishedMatch);
    }

    private void DismissResultOverlay()
    {
        if (_resultOverlay != null && IsInstanceValid(_resultOverlay))
        {
            _resultOverlay.QueueFree();
            _resultOverlay = null;
        }
    }

    private void DismissResult(int winner, string finishedMatch)
    {
        if (finishedMatch != _matchId || _resultOverlay == null || !IsInstanceValid(_resultOverlay)) return;
        DismissResultOverlay();
        if (_heldStory == null || !IsInstanceValid(_heldStory))
        {
            Open(FightMenuPath);
            return;
        }
        ResumeStory(winner);
    }

    private void ResumeStory(int winner)
    {
        OptionPreferences?.SetBattleAudio(false);
        var fightNode = Current;
        if (fightNode != null && IsInstanceValid(fightNode))
        {
            RemoveChild(fightNode);
            fightNode.QueueFree();
        }
        Current = _heldStory;
        _heldStory = null;
        AddChild(Current);
        ((StoryScreen)Current).ResumeAfterBattle(winner == 0, _storyBattleKind, _storyAttemptId);
        _storyBattleKind = "";
        _storyAttemptId = "";
    }

    private void LeaveFight(string expectedMatchId = "")
    {
        if (expectedMatchId.Length > 0 && expectedMatchId != _matchId) return;
        DismissVs();
        DismissResultOverlay();
        if (_heldStory != null && IsInstanceValid(_heldStory))
            ResumeStory(-1);
        else
            Open(FightMenuPath);
    }
}
