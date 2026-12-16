using System.Collections.Generic;
using Godot;
using WsoGodot.Screens.Fight;
using WsoGodot.Screens.Language;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Tutorial;

internal enum LessonAction
{
    None, Play, Denied, Move, Destination, Attack, Ability, Mulligan, Clock, Counter,
    Climax, Event, Inspect, TakeInspected, ChooseEffect, PowerTarget, Draw, Search,
    ComboCost, ComboSearch, Comeback
}

internal readonly record struct LessonPrompt(LessonAction Action, int Card = 0, int Slot = -1, string Mode = "");

/// <summary>Runs the authored lesson groups against a separate board. The free-fight CPU stays disabled.</summary>
public partial class LessonTable : FightScreen
{
    private GArray _deck, _deckFlags, _steps, _ending;
    private int _lastIndex = -1, _courseNumber, _endingOffset, _languageId;
    private Tween _motion;
    private readonly Dictionary<int, int> _previousSlots = new();
    private readonly List<Vector2> _pendingFocusStarts = new(), _pendingFocusEnds = new();
    private readonly List<(Vector2 pos, int key)> _pendingCallouts = new();
    private Vector2 _calloutPoint;
    private int _showcaseIndex;
    internal LessonBoard Board { get; private set; }
    internal LessonPrompt Prompt { get; private set; }
    internal List<int> Showcase { get; private set; } = new();
    public int ActivePictureId { get; private set; }
    public int ActiveShowcaseCardId => _showcaseIndex > 0 && _showcaseIndex <= Showcase.Count ? Showcase[_showcaseIndex - 1] : 0;
    public int InspectedCardId { get; private set; }
    public bool ShowHand { get; private set; }
    public List<Rect2> ActiveFocusRects { get; } = new();
    public List<(Vector2 pos, int key)> ActiveCallouts { get; } = new();
    public int SelectedCard => Board.Id(Board.SelectedUid);
    public int ConstrainedAttackSlot => Prompt.Action == LessonAction.Attack ? Prompt.Slot : -1;
    public string ConstrainedAttackMode => Prompt.Mode;
    public int ConstrainedStageSlot => Prompt.Action == LessonAction.Destination ? Prompt.Slot : -1;
    public int ConstrainedCardId => Prompt.Card;
    public int StageSlotOf(int side, int cardId) => Board.SlotOf(side, cardId);

    public override GDictionary StartMatch(string a, string b, long gameSeed, int firstPlayer = -1, string kind = "", bool useJanken = false)
    {
        SetProcess(false);
        SetProcessUnhandledInput(false);
        GetNode<CanvasLayer>("Interface").Layer = -1;
        Effects.Hide();
        Hud.TutorialMode = true;
        Arena3D.SetLessonView();
        return new GDictionary { ["ok"] = true };
    }

    private readonly Dictionary<int, GDictionary> _printedCards = new();
    internal override GDictionary DisplayCard(int cardId)
    {
        if (cardId is < 1 or > 14) return base.DisplayCard(cardId);
        if (!_printedCards.TryGetValue(cardId, out var card))
            _printedCards[cardId] = card = LessonBoard.PrintedCard(cardId);
        return card;
    }

    public override Texture2D TextureNamed(string key)
    {
        if (int.TryParse(key, out _) && !Textures.ContainsKey(key))
        {
            var tex = ArtNode.LoadArt($"{ArtNode.Dir}card{key}.webp");
            if (tex != null) return Textures[key] = tex;
        }
        return base.TextureNamed(key);
    }

    internal override void ChangeLanguage(string code)
    {
        base.ChangeLanguage(code);
        _languageId = System.Array.IndexOf(LanguageScreen.Codes, LanguageCode) + 1;
    }

    public void Prepare(int courseNumber, GDictionary course)
    {
        _courseNumber = courseNumber;
        _steps = course["steps"].AsGodotArray();
        _deck = course["deck"].AsGodotArray();
        _deckFlags = course["deck_flags"].AsGodotArray();
        _ending = course["ending"].AsGodotArray();
        _endingOffset = 0;
        foreach (var step in _steps) _endingOffset += step.AsGodotDictionary()["commands"].AsGodotArray().Count;
        _languageId = System.Array.IndexOf(LanguageScreen.Codes, LanguageCode) + 1;
        Board = new LessonBoard(courseNumber);
    }

    private List<int> CardRun(int start)
    {
        var run = new List<int>();
        for (int i = start; i >= 0 && i < _deck.Count; i++)
        {
            run.Add(_deck[i].AsInt32());
            if (i >= _deckFlags.Count || _deckFlags[i].AsInt32() == 0) break;
        }
        return run;
    }

    private static GArray Commands(GArray steps, int index) => steps[index].AsGodotDictionary()["commands"].AsGodotArray();

    // The export ends a group at the message, so a selector may be the leading
    // continuation of the following group. Never read across a fresh action gate.
    private LessonPrompt ReadPrompt(int index)
    {
        int gate = 0, card = 0, zone = 0, destination = 0, attackArea = 0, selector = 0;
        string mode = "";
        for (int j = index; j < _steps.Count && j <= index + 1; j++)
        foreach (var v in Commands(_steps, j))
        {
            var cmd = v.AsGodotArray();
            int g = cmd[0].AsInt32(), op = cmd[2].AsInt32(), x = cmd[3].AsInt32();
            if (j != index && (g != 0 || op is 1 or 3)) break;
            if (g != 0) gate = g;
            switch (op)
            {
                case 49: case 54: case 55: case 56: card = x; selector = op; break;
                case 51: zone = x; break;
                case 52: destination = x; break;
                case 57: case 58: case 59:
                    card = x;
                    attackArea = cmd[4].AsInt32();
                    mode = op == 57 ? "front" : op == 58 ? "side" : "direct";
                    break;
            }
        }
        // These prompts have the same keys or gates as different actions elsewhere.
        switch (_courseNumber, index)
        {
            case (3, 24): return new(LessonAction.Denied, _steps[index].AsGodotDictionary()["target_card"].AsInt32());
            case (9, >= 27 and <= 30): return new(LessonAction.Inspect);
            case (9, 33): return new(LessonAction.TakeInspected, card);
            case (9, 55): return new(LessonAction.ChooseEffect);
            case (9, 58): return new(LessonAction.PowerTarget, card, Board.SlotOf(0, card));
            case (11, 39): return new(LessonAction.Draw);
        }
        if (gate == 34)
        {
            int slot = zone > 0 ? zone - 1 : attackArea > 0 ? attackArea - 1 : Board.SlotOf(0, card);
            if (card == 0) card = Board.Id(Board.OnStage(0, slot));
            if (mode.Length == 0) mode = Board.OnStage(1, 2 - slot) == 0 ? "direct" : "front";
            return new(LessonAction.Attack, card, slot, mode);
        }
        return gate switch
        {
            30 => new(LessonAction.Mulligan, card),
            31 => new(LessonAction.Clock, card),
            32 when selector == 55 => new(LessonAction.Move, card, Board.SlotOf(0, card)),
            32 when selector == 56 => new(LessonAction.Ability, card, Board.SlotOf(0, card)),
            32 when card is 36 or 5032 => new(LessonAction.Event, card),
            32 => new(LessonAction.Play, card),
            33 => new(LessonAction.Climax, card),
            35 => new(LessonAction.Counter, card),
            36 => new(LessonAction.Destination, SelectedCard, destination - 1),
            38 => new(LessonAction.Search, card),
            _ => new(LessonAction.None)
        };
    }

    internal bool CommitSearch(IReadOnlyList<int> selected)
    {
        if (Prompt.Action != LessonAction.ComboSearch || !Board.ResolveCombo(selected)) return false;
        EmitBattleCue("shuffle");
        return true;
    }

    internal bool CommitPrompt(int uid)
    {
        var b = Board;
        if (Prompt.Card != 0 && b.Id(uid) != Prompt.Card) return false;
        string cue = "card_move";
        switch (Prompt.Action)
        {
            case LessonAction.Denied:
                if (!b.Pile(0, "hand").Contains(uid)) return false;
                cue = "ui_error";
                break;
            case LessonAction.Play: case LessonAction.Move:
                return b.Select(uid, Prompt.Action == LessonAction.Move);
            case LessonAction.Destination:
                if (uid != b.SelectedUid || !b.Place(Prompt.Slot)) return false;
                cue = "play";
                break;
            case LessonAction.Attack:
                if (b.OnStage(0, Prompt.Slot) != uid || !b.Declare(0, Prompt.Slot, Prompt.Mode)) return false;
                cue = "rest";
                break;
            case LessonAction.Ability:
                if (!b.Brainstorm(uid)) return false;
                cue = "rest";
                break;
            case LessonAction.Mulligan:
                if (!b.Mulligan(0, uid)) return false;
                cue = "draw";
                break;
            case LessonAction.Clock:
                if (!b.Move(0, "hand", "clock", uid)) return false;
                b.MoveTop(0, "deck", "hand", 2);
                cue = "draw";
                break;
            case LessonAction.Counter:
                if (!b.Move(0, "hand", "waiting", uid)) return false;
                // Card 6 grants +1000 Backup and +1000 with Anniversary on stage.
                b.AddPower(b.OnStage(0, 2 - b.AttackingSlot), 2000);
                cue = "power_up";
                break;
            case LessonAction.Climax:
                if (!b.Move(0, "hand", "climax", uid)) return false;
                cue = "climax_use";
                break;
            case LessonAction.Event:
                if (!b.Pile(0, "hand").Contains(uid) || !b.Pay(0, Prompt.Card == 5032 ? 1 : 0)) return false;
                b.Move(0, "hand", "resolution", uid);
                cue = "event_play";
                break;
            case LessonAction.ComboCost:
                if (!b.PayCombo(uid)) return false;
                cue = "to_waiting_room";
                break;
            case LessonAction.Comeback:
                if (!b.RecoverCharacter(uid)) return false;
                cue = "trigger_return";
                break;
            case LessonAction.Inspect: return b.Look();
            case LessonAction.TakeInspected:
                if (!b.PickLooked(uid)) return false;
                break;
            case LessonAction.ChooseEffect:
                if (b.Id(LessonBoard.Top(b.Pile(0, "resolution"))) != 5032) return false;
                b.MoveTop(0, "clock", "waiting");
                break;
            case LessonAction.PowerTarget:
                if (b.OnStage(0, Prompt.Slot) != uid || b.Id(LessonBoard.Top(b.Pile(0, "resolution"))) != 5032) return false;
                b.AddPower(uid, 1500);
                b.MoveTop(0, "resolution", "waiting");
                cue = "power_up";
                break;
            case LessonAction.Draw:
                if (!b.DrawBrainstorm(1)) return false;
                cue = "draw";
                break;
            case LessonAction.Search:
                if (!b.Move(0, "deck", "hand", uid)) return false;
                cue = "draw";
                break;
            default: return false;
        }
        EmitBattleCue(cue);
        return true;
    }

    // op 71 targets in the grouped export point into the trailing coordinate
    // blocks of C3 and C8. The return branch ends that block, never the lesson.
    internal Rect2 FocusForStep(int index)
    {
        foreach (var value in Commands(_steps, index))
        {
            var row = value.AsGodotArray();
            if (row[2].AsInt32() != 71 || row[3].AsInt32() != _languageId) continue;
            int offset = row[4].AsInt32() - _endingOffset;
            if (offset < 0 || offset + 1 >= _ending.Count) break;
            var a = _ending[offset].AsGodotArray();
            var b = _ending[offset + 1].AsGodotArray();
            var start = new Vector2(a[3].AsSingle(), a[4].AsSingle());
            return new Rect2(start, new Vector2(b[3].AsSingle(), b[4].AsSingle()) - start);
        }
        return default;
    }

    private void ReadFocusBranch(int target)
    {
        for (int i = target - _endingOffset; i >= 0 && i < _ending.Count; i++)
        {
            var row = _ending[i].AsGodotArray();
            int op = row[2].AsInt32();
            if (op is not (13 or 14)) break;
            (op == 13 ? _pendingFocusStarts : _pendingFocusEnds).Add(new Vector2(row[3].AsSingle(), row[4].AsSingle()));
        }
    }

    private void Execute(GArray raw)
    {
        int side = raw[1].AsInt32() switch { 1 => 0, 2 => 1, _ => Board.Active };
        int op = raw[2].AsInt32(), x = raw[3].AsInt32(), y = raw[4].AsInt32();
        switch (op)
        {
            case 6: ActivePictureId = x; Showcase.Clear(); break;
            case 7: ActivePictureId = 0; break;
            case 8: ActivePictureId = 0; Showcase = CardRun(x); _showcaseIndex = 0; break;
            case 9: Showcase.Clear(); _showcaseIndex = 0; break;
            case 10: _showcaseIndex = x; break;
            case 11:
                ActiveFocusRects.Clear();
                for (int i = 0; i < Mathf.Min(_pendingFocusStarts.Count, _pendingFocusEnds.Count); i++)
                {
                    var start = _pendingFocusStarts[i];
                    ActiveFocusRects.Add(new Rect2(start, _pendingFocusEnds[i] - start).Abs());
                }
                _pendingFocusStarts.Clear();
                _pendingFocusEnds.Clear();
                break;
            case 12:
                ActiveFocusRects.Clear();
                _pendingFocusStarts.Clear();
                _pendingFocusEnds.Clear();
                break;
            case 13: _pendingFocusStarts.Add(new Vector2(x, y)); break;
            case 14: _pendingFocusEnds.Add(new Vector2(x, y)); break;
            case 16: TweenCameraFov(Arena3D.CameraFov); break;
            case 17: TweenCameraFov(Mathf.Clamp(Arena3D.CameraFov - (x - 40) * 0.16f, 34f, Arena3D.CameraFov + 4f)); break;
            case 18 when x > 0: TweenCameraFov(Mathf.Clamp(Arena3D.CameraFov - x * 0.12f, 36f, Arena3D.CameraFov + 2f)); break;
            case 20: ActiveCallouts.Clear(); ActiveCallouts.AddRange(_pendingCallouts); _pendingCallouts.Clear(); break;
            case 21: ActiveCallouts.Clear(); _pendingCallouts.Clear(); break;
            case 22: _calloutPoint = new Vector2(x, y); break;
            case 23: _pendingCallouts.Add((_calloutPoint, x)); break;
            case 24: case 26: ShowHand = true; break;
            case 25: case 27: ShowHand = false; break;
            case 30: InspectedCardId = x; break;
            case 31: InspectedCardId = 0; break;
            case 36 when x == 0: Board.Trigger(true); break;
            case 36 when x == 1: Board.MoveTop(Board.Active, "resolution", "stock"); break;
            case 37: Board.Turn = Mathf.Max(1, x + 1); Board.Active = 0; break;
            case 38: Board.Active = x - 1; SetPhase(y); break;
            case 39: Board.Active = side; break;
            case 40: SetPhase(x); break;
            case 41: case 42: Board.Arrange(op - 41, CardRun(x), 6); break;
            case 43: Board.Arrange(side, CardRun(x), y); break;
            case 44 when x == 1 && Board.OnStage(side, y - 1) > 0: Board.Poses[Board.OnStage(side, y - 1)] = "rest"; break;
            case 47: Board.MoveArea(side, x, y); break;
            case 71 when x == _languageId: ReadFocusBranch(y); break;
        }
    }

    private void SetPhase(int phase) => Board.Phase = phase switch
    {
        1 => "stand", 2 => "draw", 3 => "clock", 4 => "main", 5 => "climax", 6 => "attack", 7 => "end", _ => Board.Phase
    };

    // Only script the resolutions demonstrated by the supplied course groups.
    // A selector in the following group was already consumed with its prompt.
    private void Demonstrate(int index)
    {
        var b = Board;
        switch (_courseNumber, index)
        {
            case (1, 8):
                b.Select(b.Find(b.Pile(0, "hand"), 1), false);
                b.Place(1);
                b.Declare(0, 1, "direct"); b.Trigger(); b.Damage(1, b.AttackSoul);
                break;
            case (1, 9): b.LevelUp(1); break;
            case (2, 23): case (2, 59): b.Damage(1, b.AttackSoul); break;
            case (2, 35): b.RevealDamage(1, b.AttackSoul); break;
            case (2, 38): b.SettleDamage(1); break;
            case (2, 45): b.ResolveBattle(); break;
            case (5, 0): b.Phase = "mulligan"; break;
            case (5, 13): for (int side = 0; side < 2; side++) b.MoveTop(side, "deck", "hand", 5); break;
            case (5, 19): b.Mulligan(1, b.Find(b.Pile(1, "hand"), 12)); break;
            case (6, 7): b.Phase = "draw"; break;
            case (6, 10): b.MoveTop(0, "deck", "hand"); break;
            case (6, 11): b.Phase = "clock"; break;
            case (6, 19): b.Phase = "main"; break;
            case (6, 30): case (11, 58): b.Phase = "climax"; break;
            case (6, 34): case (7, 27): case (11, 60): b.Phase = "attack"; break;
            case (6, 62): b.RevealDamage(1, b.AttackSoul); break;
            case (6, 66): b.SettleDamage(1); break;
            case (6, 71): b.Phase = "encore"; break;
            case (6, 78): case (6, 95): b.Phase = "end"; break;
            case (6, 83): b.EndTurn(1); break;
            case (6, 86):
                b.MoveTop(1, "deck", "hand");
                int actor = b.Find(b.Pile(1, "hand"), 2);
                if (actor > 0) { b.Pile(1, "hand").Remove(actor); b.Pile(1, "stage")[1] = actor; }
                b.Declare(1, 1, "front"); b.Trigger();
                break;
            case (6, 88): b.Phase = "counter"; break;
            case (7, 4): b.Declare(1, 1, "direct"); b.Trigger(); break;
            case (7, 8): b.Damage(0, b.AttackSoul); break;
            case (7, 30): b.Trigger(); b.Damage(1, b.AttackSoul); b.ResolveBattle(); break;
            case (8, 25): b.DrawBrainstorm(b.DrawAllowance); break;
            case (10, 5): b.MoveTop(0, "deck", "hand"); b.Refresh(0); break;
            case (10, 6): case (10, 12): case (11, 18): b.MoveTop(0, "deck", "clock"); break;
            case (10, 7): b.Declare(1, 1, "direct"); b.Trigger(); break;
            case (10, 14): b.Damage(0, b.AttackSoul - 1); break;
            case (11, 9): b.Declare(1, 1, "direct"); b.Trigger(); break;
            case (11, 10): b.Damage(0, b.AttackSoul); break;
            case (11, 15): b.Declare(1, 2, "front"); break;
            case (11, 16): case (11, 25): b.Trigger(); break;
            case (11, 21): b.RevealDamage(0, b.AttackSoul - 1); break;
            case (11, 22): b.SettleDamage(0); b.ResolveBattle(); break;
            case (11, 24): b.Declare(1, 0, "front"); break;
            case (11, 26): b.Damage(0, b.AttackSoul); b.ResolveBattle(); break;
            case (11, 27): b.EndTurn(0); break;
            case (11, 28): b.MoveTop(0, "deck", "hand"); b.Phase = "clock"; break;
            case (11, 29): b.Phase = "main"; break;
            case (11, 63): case (11, 66): b.Trigger(); b.Damage(1, b.AttackSoul); b.ResolveBattle(); break;
            case (11, 71):
                var deck = b.Pile(1, "deck");
                int hits = 0;
                for (int i = 0; i < b.AttackSoul && deck.Count > 0; i++)
                {
                    int uid = deck[0].AsInt32();
                    if (b.Id(uid) is 13 or 14) hits++;
                    b.Move(1, "deck", "waiting", uid);
                }
                b.Damage(1, hits);
                break;
            case (11, 72): b.LevelUp(1); break;
        }
    }

    public void ShowStep(int index, GDictionary step)
    {
        if (_lastIndex == index) return;
        _lastIndex = index;
        // The last deck card stays in resolution during a refresh. op 41 orders
        // the newly recycled deck before the refresh point and remaining damage.
        if ((_courseNumber, index) is (10, 11) or (11, 18))
        {
            Board.RevealDamage(0, 1);
            Board.Refresh(0);
        }
        foreach (var v in step["commands"].AsGodotArray()) Execute(v.AsGodotArray());
        Demonstrate(index);
        Camera.VOffset = 0;
        if (_courseNumber == 3 && index is (>= 2 and <= 7) or 10 or 18 or 42)
        {
            // The paired C3 overlays frame the player's front and back rows.
            // Reproject the stage center into the front-row box after a zoom.
            var p = Camera.GlobalTransform.AffineInverse() * World(0, Front[1]);
            float fov = index == 18 ? Camera.Fov : Arena3D.CameraFov - 100 * 0.12f;
            Camera.VOffset = p.Y + (255f / 1080 - 0.5f) * (-2 * p.Z * Mathf.Tan(Mathf.DegToRad(fov / 2)));
        }
        // These choices normally come from effect resolution between information messages.
        // Keep their keys separate from the 49 explicit op 3 targeting prompts.
        int key = step["key"].AsInt32();
        if (_courseNumber == 7 && key == 35) Board.Revealed.Clear();
        Prompt = step["op"].AsInt32() == 3 ? ReadPrompt(index) : (_courseNumber, key) switch
        {
            (7, 30) => new(LessonAction.ComboCost),
            (7, 33) => new(LessonAction.ComboSearch),
            (7, 42) => new(LessonAction.Comeback),
            _ => new(LessonAction.None)
        };
        RefreshCards();
        if (ConstrainedAttackSlot is >= 0 and < 3)
            Arena3D.SetAttackArrow(true, World(0, Front[Prompt.Slot], 0.08f), World(1, Front[2 - Prompt.Slot], 0.08f), Prompt.Mode);
        else Arena3D.SetAttackArrow(false);
    }

    internal bool ReachedEnd()
    {
        foreach (var v in _ending)
        {
            var row = v.AsGodotArray();
            if (row[2].AsInt32() == 62) return true;
            if (row[2].AsInt32() != 2) return false;
        }
        return _courseNumber == 1; // This course only closes its information window.
    }

    private void TweenCameraFov(float targetFov)
    {
        if (_motion != null && _motion.IsValid()) _motion.Kill();
        _motion = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _motion.TweenProperty(Camera, "fov", targetFov, 0.24f);
    }

    public string ActivePicturePath()
    {
        if (ActivePictureId <= 0) return "";
        string path = $"{ArtNode.Dir}pics/fight_tut_pic{_courseNumber:D2}_{ActivePictureId:D2}_bc7.png";
        return FileAccess.FileExists(path) || ResourceLoader.Exists(path) ? path : "";
    }

    public void RefreshCards()
    {
        State = Board.Snapshot();
        Hud.TutorialPhaseOverride = Hud.PhaseIdFor(Board.Phase);
        Hud.TutorialTriggerVisible = Board.AttackingSlot >= 0 && Board.Pile(Board.Active, "resolution").Count > 0;
        // A card effect can be waiting for a choice while the main phase stays unchanged.
        Hud.TutorialInstruction = Prompt.Action switch
        {
            LessonAction.ComboCost => "7/14",
            LessonAction.Comeback => "16/9",
            LessonAction.Search or LessonAction.ComboSearch or LessonAction.PowerTarget or LessonAction.TakeInspected => "7/24",
            LessonAction.Destination => Board.Pile(0, "stage").Contains(Board.SelectedUid) ? "7/7" : "7/4",
            LessonAction.Move => "7/6",
            LessonAction.Ability => "7/8",
            LessonAction.ChooseEffect => "7/23",
            LessonAction.Draw => "16/5",
            _ when Hud.TutorialTriggerVisible => "12/12",
            _ when Board.AttackingSlot >= 0 && Board.Pile(1 - Board.Active, "resolution").Count > 0 => "12/14",
            _ => ""
        };
        BeginPieceUpdate();
        var nextSlots = new Dictionary<int, int>();
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                int uid = Board.OnStage(side, slot);
                if (uid == 0) continue;
                float angle = Board.Pose(uid) switch { "rest" => Mathf.Pi / 2, "reverse" => Mathf.Pi, _ => 0 };
                var piece = SpawnCardPiece(side, uid, Front[slot], angle, 0.016f, false, "stage", slot);
                nextSlots[uid] = slot;
                if (_lastIndex > 0 && (!_previousSlots.TryGetValue(uid, out int oldSlot) || oldSlot != slot))
                {
                    if (!_previousSlots.ContainsKey(uid) && piece.GlobalPosition.IsEqualApprox(World(side, Front[slot], 0.016f)))
                        Arena3D.AnimatePieceEntry(piece, new Vector3(0, 1.3f, side == 0 ? 4f : -1.7f), piece.GlobalPosition, 0.22f, 0.30f);
                    Arena3D.PulseCardGlow(piece, side == 0 ? new Color("66d4ff") : new Color("ff7888"), 0.38f);
                }
            }
            foreach (var (zone, center) in Zones)
            {
                var pile = Board.Pile(side, zone);
                if (zone == "deck")
                {
                    Arena3D.UpdateDeckStack(side, pile.Count, World(side, center), TextureNamed("sleeve"));
                    continue;
                }
                int count = Mathf.Min(pile.Count, zone is "level" or "clock" or "stock" ? 7 : 1);
                for (int i = 0; i < count; i++)
                {
                    var uv = center;
                    if (zone == "clock") uv.X += 64 * i;
                    if (zone == "level") uv.Y -= 60 * i;
                    if (zone == "stock") uv.Y += 56 * i;
                    float angle = zone is "level" or "stock" or "climax" or "memory" ? Mathf.Pi * 0.5f : 0f;
                    SpawnCardPiece(side, pile[pile.Count - count + i].AsInt32(), uv, angle, 0.014f + 0.004f * i, zone == "stock", zone, layer: i);
                }
            }
        }
        ReleaseUnseenPieces();
        _previousSlots.Clear();
        foreach (var (uid, slot) in nextSlots) _previousSlots[uid] = slot;
        Hud.QueueRedraw();
    }

    public GArray PlayerHandCards()
    {
        var result = new GArray();
        foreach (var uid in Board.Pile(0, "hand")) result.Add(Board.Id(uid.AsInt32()));
        return result;
    }

    public Rect2 SlotRect(int slot) => ProjectedRect(Front[slot]);

    public Rect2 ProjectedRect(Vector2 uv)
    {
        var a = Camera.UnprojectPosition(World(0, uv - new Vector2(112, 150), 0.017f));
        var b = Camera.UnprojectPosition(World(0, uv + new Vector2(112, 150), 0.017f));
        return new Rect2(a, b - a).Abs();
    }
}
