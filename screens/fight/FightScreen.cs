using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.Audio;
using WsoGodot.Battle;
using WsoGodot.Battle.Cpu;
using WsoGodot.Screens.Options;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

public partial class FightScreen : Node3D
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void MatchFinishedEventHandler(int winner);
    [Signal] public delegate void BattleCueEventHandler(StringName kind, GDictionary context);

    public const string TexturesDir = "res://screens/fight/textures/";
    public const float MatScale = 0.00278f;
    public static readonly Vector2[] Front =
    {
        new(698, 180), new(1024, 180), new(1350, 180), new(875, 534), new(1173, 534)
    };
    public static readonly System.Collections.Generic.Dictionary<string, Vector2> Zones = new()
    {
        ["deck"] = new(1643, 517), ["waiting"] = new(1643, 825), ["level"] = new(562, 870),
        ["climax"] = new(564, 492), ["stock"] = new(285, 476), ["clock"] = new(868, 841), ["memory"] = new(1687, 153)
    };

    private static readonly PackedScene CardPieceScene = GD.Load<PackedScene>("res://screens/fight/card_piece.tscn");
    private const string OptionsScenePath = "res://screens/options/options.tscn";

    public OfflineBattle Battle { get; protected set; }
    public Camera3D Camera { get; protected set; }
    public Hud Hud { get; protected set; }
    public BattleEffects Effects { get; protected set; }
    public Arena3D Arena3D { get; protected set; }
    public CardDetails DetailsOverlay { get; protected set; }

    [Export] public string LanguageCode { get; set; } = "en";
    public bool DeferOpening { get; set; }
    private Tween _openingDealTween;
    public GDictionary FightPreferences { get; set; } = new();
    public Node OptionPreferences { get; set; }
    public GDictionary PendingConfirmation { get; set; } = new();
    public int OverwrittenCard { get; set; }

    protected string _deckA = "MyGO!!!!!";
    protected string _deckB = "Aogiri High School";
    protected long _seed = 1;
    protected int _firstPlayer = -1;
    protected string _battleKind = "";
    protected bool _useJanken;

    public GDictionary State { get; protected set; } = new();
    public GArray Options { get; protected set; } = new();
    public int Choice { get; set; }
    protected readonly System.Collections.Generic.Dictionary<string, Texture2D> Textures = new();
    private float _cpuDelay;
    private BattleAudio _battleAudio;
    private string _resultSoundId = "";
    private bool _resultPending;
    private int _playerCharId = 1;
    private int _opponentCharId = 2;
    private readonly CpuPolicy _cpuPolicy = new();

    // Cross-revision 3D motion & stat-delta tracking
    private readonly System.Collections.Generic.Dictionary<string, int> _prevStageUids = new();
    private readonly System.Collections.Generic.Dictionary<int, string> _prevPoses = new();
    private readonly System.Collections.Generic.Dictionary<int, Vector3> _prevCardPos = new();
    private readonly System.Collections.Generic.Dictionary<int, string> _prevCardZone = new();
    private readonly System.Collections.Generic.Dictionary<int, (int power, int soul)> _prevStageStats = new();
    private readonly System.Collections.Generic.Dictionary<int, Sprite3D> _playerStagePieces = new();
    // A face-up card is tracked by UID. An anonymous sleeve is only a position in a stack.
    private readonly record struct PieceKey(int Uid, int Seat = 0, string Zone = "", int Slot = -1, int Layer = 0);
    private readonly record struct BoardPiece(Sprite3D Sprite, Vector3 Target, float Angle);
    private readonly System.Collections.Generic.Dictionary<PieceKey, BoardPiece> _pieces = new();
    private readonly HashSet<PieceKey> _retained = new();
    private readonly List<PieceKey> _removed = new();
    private readonly System.Collections.Generic.Dictionary<Sprite3D, Tween> _hoverTweens = new();
    private int _hoveredStageSlot = -1;
    private readonly int[] _prevClimaxUid = { 0, 0 };
    private int _lastAnimatedEvent;
    private CanvasLayer _optionsLayer;

    public void PrepareMatch(string a, string b, long gameSeed, int firstPlayer = -1, string kind = "", bool useJanken = false)
    {
        _deckA = a;
        _deckB = b;
        _seed = gameSeed;
        _firstPlayer = firstPlayer;
        _battleKind = kind;
        _useJanken = useJanken;
    }

    public int CharacterIdFor(int side) => side == 0 ? _playerCharId : _opponentCharId;

    public void EmitBattleCue(string kind, GDictionary context = null) =>
        EmitSignal(SignalName.BattleCue, new StringName(kind), context ?? new GDictionary());

    public void PlayUiCue(string kind) => EmitBattleCue(kind);

    public override void _Ready()
    {
        Battle = GetNode<OfflineBattle>("Battle");
        Camera = GetNode<Camera3D>("Camera");
        Hud = GetNode<Hud>("Interface/HUD");
        Effects = GetNode<BattleEffects>("Interface/BattleEffects");

        Arena3D = new Arena3D { Name = "Arena3D" };
        AddChild(Arena3D);
        Arena3D.Setup(GetNode<Node3D>("Arena"), Camera, TextureNamed);

        Hud.Configure(this);
        Effects.Configure(this, Hud.Lettering);

        DetailsOverlay = new CardDetails { Name = "CardDetails", ZIndex = 40 };
        GetNode("Interface").AddChild(DetailsOverlay);
        DetailsOverlay.Configure(this, LanguageCode);

        const string battleAudioPath = "res://audio/battle_audio.tscn";
        if (ResourceLoader.Exists(battleAudioPath))
        {
            _battleAudio = GD.Load<PackedScene>(battleAudioPath).Instantiate<BattleAudio>();
            AddChild(_battleAudio);
            BattleCue += (kind, ctx) => _battleAudio.PlayEvent(kind, ctx);
        }

        Battle.Changed += OnBattleChanged;
        StartMatch(_deckA, _deckB, _seed, _firstPlayer, _battleKind, _useJanken);
    }

    public virtual GDictionary StartMatch(string a, string b, long gameSeed, int firstPlayer = -1, string kind = "", bool useJanken = false)
    {
        PrepareMatch(a, b, gameSeed, firstPlayer, kind, useJanken);
        if (!IsNodeReady() && Battle == null)
            return new GDictionary { ["ok"] = true, ["pending"] = true };

        bool isStory = a.StartsWith("Story ") || b.StartsWith("Story ") || kind is "practice" or "duel";
        bool isPractice = kind == "practice";
        _playerCharId = 1;
        _opponentCharId = kind == "duel" ? 101 : 2;
        _cpuPolicy.ConfigureDeck(0, a);
        _cpuPolicy.ConfigureDeck(1, b);
        _cpuPolicy.SetDifficulty(isPractice ? CpuPolicy.Casual : FightPreferences.GetValueOrDefault("difficulty", 0).AsInt32());

        PendingConfirmation = new GDictionary();
        OverwrittenCard = 0;
        Hud.ResetTransientUi();
        foreach (var tween in _hoverTweens.Values) tween.Kill();
        _hoverTweens.Clear();
        _retained.Clear();
        ReleaseUnseenPieces();
        _playerStagePieces.Clear();
        _hoveredStageSlot = -1;
        _prevStageUids.Clear();
        _prevPoses.Clear();
        _prevCardPos.Clear();
        _prevCardZone.Clear();
        _prevStageStats.Clear();
        _prevClimaxUid[0] = 0;
        _prevClimaxUid[1] = 0;
        _lastAnimatedEvent = 0;
        Effects.Reset();
        _openingDealTween?.Kill();
        _openingDealTween = null;
        DetailsOverlay?.Close();
        _resultPending = false;
        _resultSoundId = "";
        _battleAudio?.ResetMatch();

        bool jankenFlag = useJanken || (!isStory && firstPlayer < 0);
        Effects.Suspended = true;
        var result = Battle.StartMatch(a, b, gameSeed, firstPlayer, jankenFlag);
        if (result.GetValueOrDefault("ok", false).AsBool())
        {
            if (!DeferOpening)
                BeginOpeningSequence();
        }
        else
            Effects.Suspended = false;
        return result;
    }

    public void BeginOpeningSequence()
    {
        if (!Effects.Suspended || !IsInsideTree()) return;
        DeferOpening = false;
        bool isStory = _deckA.StartsWith("Story ") || _deckB.StartsWith("Story ") || _battleKind is "practice" or "duel";
        if (isStory)
            EmitBattleCue("battle_start", new GDictionary { ["music_route"] = "character", ["character_id"] = _opponentCharId });
        else
            EmitBattleCue("battle_start", new GDictionary { ["music_route"] = "normal_pool" });
        Effects.QueueOpeningChoreography();
        Effects.Synchronize(State, openingDealQueued: true);
        Hud?.NotifyModalOpened();
    }

    public void TriggerOpeningDealFlights()
    {
        if (Arena3D == null || !IsInstanceValid(Arena3D)) return;
        var sleeve = TextureNamed("sleeve");
        _openingDealTween?.Kill();
        _openingDealTween = CreateTween();
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            if (idx > 0) _openingDealTween.TweenInterval(0.075);
            _openingDealTween.TweenCallback(Callable.From(() =>
            {
                if (!IsInstanceValid(Arena3D)) return;
                Arena3D.SpawnTransientCardFlight(sleeve, World(0, Zones["deck"], 0.14f), new Vector3(-0.9f + idx * 0.45f, 1.32f, 4.05f), 0f, 0.34f, 0.24f);
                Arena3D.SpawnTransientCardFlight(sleeve, World(1, Zones["deck"], 0.14f), new Vector3(0.9f - idx * 0.45f, 1.32f, -1.75f), Mathf.Pi, 0.34f, 0.24f);
                EmitBattleCue(idx % 2 == 0 ? "draw" : "draw_opponent", new GDictionary { ["presentation_id"] = $"open_deal_{idx}" });
            }));
        }
    }

    public void SetHoveredStageSlot(int slot)
    {
        if (_hoveredStageSlot == slot) return;
        AnimateHover(_hoveredStageSlot, false);
        _hoveredStageSlot = slot;
        AnimateHover(slot, true);
    }

    private void AnimateHover(int slot, bool raised)
    {
        if (slot < 0 || !_playerStagePieces.TryGetValue(slot, out var piece) || !IsInstanceValid(piece)) return;
        if (_hoverTweens.Remove(piece, out var previous)) previous.Kill();
        var tween = piece.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _hoverTweens[piece] = tween;
        tween.Finished += () => _hoverTweens.Remove(piece);
        float y = World(0, Front[slot], 0.018f).Y;
        tween.TweenProperty(piece, "position:y", raised ? y + 0.085f : y, 0.12);
        tween.TweenProperty(piece, "scale", raised ? Vector3.One * 1.08f : Vector3.One, 0.12);
        if (raised) Arena3D?.PulseCardGlow(piece, new Color("7ceeff"), 0.28f);
    }

    private void ResetRaisedPiece(Sprite3D piece)
    {
        var pos = piece.Position;
        pos.Y = World(0, Front[piece.GetMeta("slot").AsInt32()], 0.018f).Y;
        piece.Position = pos;
        piece.Scale = Vector3.One;
    }

    public GArray LegalActions() => Battle.LegalActions();
    public GDictionary MatchStatistics() => Battle.MatchStatistics();
    public GDictionary Snapshot() => Battle.Snapshot();

    public bool ApplyAction(GDictionary action)
    {
        // A successful action synchronously replaces State. Keep the old snapshot until
        // the rules accept the slot and revision, so a stale command cannot affect Encore.
        var before = State;
        bool accepted = Battle.ApplyAction(action);
        string kind = action.GetValueOrDefault("kind", "").AsString();
        if (accepted)
        {
            if (kind == "play")
            {
                if (action["actor"].AsInt32() == 0)
                    OverwrittenCard = before["players"].AsGodotArray()[0].AsGodotDictionary()["stage"].AsGodotArray()[action["slot"].AsInt32()].AsInt32();
                int uid = action.GetValueOrDefault("uid", 0).AsInt32();
                int lv = 0;
                if (uid > 0 && State.TryGetValue("instances", out var iv) && iv.VariantType == Variant.Type.Dictionary && iv.AsGodotDictionary().ContainsKey(uid))
                    lv = Battle.Catalog.Definition(iv.AsGodotDictionary()[uid].AsInt32()).GetValueOrDefault("level", 0).AsInt32();
                EmitBattleCue(lv >= 2 ? "play_kira" : "play", new GDictionary { ["player"] = action.GetValueOrDefault("actor", 0) });
            }
            else if (kind == "climax")
                EmitBattleCue("climax_play", new GDictionary { ["player"] = action.GetValueOrDefault("actor", 0) });
            else if (kind == "swap")
                EmitBattleCue("card_move");
        }
        return accepted;
    }

    public void CancelPendingConfirmation()
    {
        PendingConfirmation = new GDictionary();
        Hud.ClearModalHits();
        PlayUiCue("ui_cancel");
        Hud.QueueRedraw();
    }

    public void ChooseAction(GDictionary action)
    {
        if (PendingConfirmation.Count > 0)
        {
            var confirmed = PendingConfirmation;
            PendingConfirmation = new GDictionary();
            PlayUiCue("ui_decide");
            ApplyAction(confirmed);
            return;
        }
        string phase = State.GetValueOrDefault("phase", "").AsString();
        string kind = action.GetValueOrDefault("kind", "").AsString();
        if (FightPreferences.GetValueOrDefault("play_confirm", 0).AsInt32() == 1
            && kind == "pass" && phase is "clock" or "main" or "climax" or "attack" or "counter")
        {
            PendingConfirmation = action.Duplicate(true);
            Hud.ConfirmFocus = 0;
            Hud.NotifyModalOpened();
            PlayUiCue("ui_window_open");
            Hud.QueueRedraw();
            return;
        }
        PlayUiCue("ui_decide");
        ApplyAction(action);
    }

    public void SubmitMulliganSelection() => SubmitHandBatch("mulligan");

    public bool SubmitBatchDiscard() => SubmitHandBatch("discard");

    private bool SubmitHandBatch(string kind)
    {
        if (kind == "discard" && (Hud.RequiredBatchDiscardCount() <= 0 || Hud.BatchSelectedUids.Count != Hud.RequiredBatchDiscardCount()))
        {
            PlayUiCue("ui_error");
            return false;
        }
        // Commit the complete selection against one revision. A stale or incomplete selection is still editable.
        foreach (var option in Options)
        {
            var template = option.AsGodotDictionary();
            if (template.GetValueOrDefault("kind", "").AsString() != kind) continue;
            var submit = template.Duplicate(true);
            var uids = new GArray();
            foreach (int uid in Hud.BatchSelectedUids) uids.Add(uid);
            submit["uids"] = uids;
            if (!ApplyAction(submit)) break;
            Hud.BatchSelectedUids.Clear();
            PlayUiCue("ui_decide");
            return true;
        }
        PlayUiCue("ui_error");
        return false;
    }

    private GDictionary AutomaticLocalChoice()
    {
        if (Options.Count == 0) return new GDictionary();
        string phase = State.GetValueOrDefault("phase", "").AsString();
        if (phase == "counter" && FightPreferences.GetValueOrDefault("counter", 1).AsInt32() == 0)
        {
            var first = Options[0].AsGodotDictionary();
            if (first.GetValueOrDefault("kind", "").AsString() == "pass") return first;
        }
        if (phase == "auto" && FightPreferences.GetValueOrDefault("encore", 1).AsInt32() == 0 && OverwrittenCard > 0)
        {
            foreach (var offerV in Options)
            {
                var offer = offerV.AsGodotDictionary();
                if (offer.GetValueOrDefault("kind", "").AsString() != "encore" || offer.GetValueOrDefault("uid", 0).AsInt32() != OverwrittenCard)
                    continue;
                var token = offer.GetValueOrDefault("token");
                foreach (var actV in Options)
                {
                    var act = actV.AsGodotDictionary();
                    if (act.GetValueOrDefault("kind", "").AsString() == "decline_auto" && act.GetValueOrDefault("token").Equals(token))
                    {
                        OverwrittenCard = 0;
                        return act;
                    }
                }
            }
        }
        if (phase == "trigger_choice" && FightPreferences.GetValueOrDefault("trigger", 1).AsInt32() == 0)
        {
            foreach (var actV in Options)
            {
                var act = actV.AsGodotDictionary();
                if (act.GetValueOrDefault("kind", "").AsString() == "treasure_stock") return act;
            }
        }
        if (phase == "brainstorm_draw" && FightPreferences.GetValueOrDefault("ability", 0).AsInt32() == 1)
            return Options[Options.Count - 1].AsGodotDictionary();
        return new GDictionary();
    }

    internal virtual GDictionary DisplayCard(int cardId) => Battle.Catalog.Definition(cardId);

    public virtual Texture2D TextureNamed(string key)
    {
        if (!Textures.TryGetValue(key, out var tex))
        {
            string path = $"{TexturesDir}{key}.webp";
            if (ResourceLoader.Exists(path))
                tex = ResourceLoader.Load<Texture2D>(path);
            else if (FileAccess.FileExists(path))
            {
                var img = Image.LoadFromFile(path);
                if (img != null && !img.IsEmpty()) tex = ImageTexture.CreateFromImage(img);
            }
            if (tex != null && (key == "sleeve" || int.TryParse(key, out _)))
            {
                // Crop unused atlas columns before generating the minified card. Cache once per art id.
                tex = Arena3D.WithMipmaps(new AtlasTexture
                {
                    Atlas = tex,
                    Region = new Rect2(0, 0, Mathf.Round(tex.GetHeight() * 0.716f), tex.GetHeight()),
                    FilterClip = true
                });
            }
            Textures[key] = tex;
        }
        return tex;
    }

    public Vector3 World(int side, Vector2 uv, float lift = 0.0f)
    {
        float sign = side == 0 ? 1.0f : -1.0f;
        return new Vector3((uv.X - 1024f) * MatScale * sign, 0.8f + lift, (side == 0 ? 2.604f : -0.559f) + (uv.Y - 512f) * MatScale * sign);
    }

    protected void BeginPieceUpdate() => _retained.Clear();

    protected void ReleaseUnseenPieces()
    {
        _removed.Clear();
        foreach (var (key, previous) in _pieces)
        {
            if (_retained.Contains(key)) continue;
            _removed.Add(key);
            previous.Sprite.GetParent().RemoveChild(previous.Sprite);
            previous.Sprite.QueueFree();
        }
        foreach (var key in _removed) _pieces.Remove(key);
    }

    protected Sprite3D SpawnCardPiece(int side, int uid, Vector2 uv, float angle, float lift, bool hidden, string zone, int slot = -1, int layer = 0)
    {
        var key = hidden ? new PieceKey(0, side, zone, slot, layer) : new PieceKey(uid);
        var target = World(side, uv, lift);
        float rotation = Mathf.Pi * side + angle;
        _retained.Add(key);
        bool reused = _pieces.TryGetValue(key, out var old);
        if (reused && old.Target == target && old.Angle == rotation) return old.Sprite;
        var piece = reused ? old.Sprite : CardPieceScene.Instantiate<Sprite3D>();
        if (!reused)
        {
            piece.Name = hidden ? $"Back_{side}_{zone}_{slot}_{layer}" : $"Card{uid}";
            piece.Texture = TextureNamed(hidden ? "sleeve" : State["instances"].AsGodotDictionary()[uid].AsString());
            piece.Rotation = new Vector3(-Mathf.Pi * 0.5f, rotation, 0f);
            piece.Position = target;
            GetNode<Node3D>("Pieces").AddChild(piece);
        }
        else
        {
            if (old.Angle != rotation) Arena3D.AnimatePoseTurn(piece, rotation, 0.18f);
            if (old.Target != target)
            {
                piece.Scale = Vector3.One;
                float arc = piece.GetMeta("zone").AsString() == zone ? 0.12f : 0.30f;
                Arena3D.AnimatePieceEntry(piece, piece.GlobalPosition, target, 0.23f, arc);
            }
        }
        _pieces[key] = new BoardPiece(piece, target, rotation);
        piece.SetMeta("seat", side);
        piece.SetMeta("zone", zone);
        piece.SetMeta("slot", slot);
        piece.SetMeta("visible_uid", key.Uid);
        var tex = piece.Texture;
        float height = zone switch
        {
            "stock" or "level" => 0.65f,
            "clock" => 0.71f,
            "climax" or "memory" => 0.775f,
            _ => Arena3D.CardHeight
        };
        if (tex != null && tex.GetHeight() > 0) piece.PixelSize = height / tex.GetHeight();
        piece.RenderPriority = Mathf.Clamp(Mathf.RoundToInt(lift * 1000f), 0, 120);
        bool castsShadow = zone is "stage" or "climax";
        if (piece.GetNodeOrNull<MeshInstance3D>("DropShadow") is { } shadow) shadow.Visible = castsShadow;
        else if (castsShadow) Arena3D.AttachCardShadow(piece);
        return piece;
    }

    public void SyncAttackArrow()
    {
        if (Arena3D == null || !IsInstanceValid(Arena3D)) return;
        if (Options.Count > 0 && !Effects.IsBlocking)
        {
            var a = Hud.FocusedAction();
            if (a.GetValueOrDefault("kind", "").AsString() == "attack" && a.GetValueOrDefault("actor", 1).AsInt32() == 0)
            {
                int slot = a.GetValueOrDefault("slot", -1).AsInt32();
                if (slot >= 0 && slot < 3)
                {
                    Arena3D.SetAttackArrow(true, World(0, Front[slot], 0.08f), World(1, Front[2 - slot], 0.08f), a.GetValueOrDefault("mode", "front").AsString());
                    return;
                }
            }
        }
        Arena3D.SetAttackArrow(false);
    }

    private static float PoseAngle(string pose) => pose == "rest" ? Mathf.Pi * 0.5f : (pose == "reverse" ? Mathf.Pi : 0f);

    private void OnBattleChanged(int _revision)
    {
        string prevPhase = State.GetValueOrDefault("phase", "").AsString();
        State = Battle.ViewFor(0);
        if (PendingConfirmation.Count > 0) PendingConfirmation.Clear();
        Options = State.GetValueOrDefault("actions", new GArray()).AsGodotArray();
        Choice = 0;
        string phase = State.GetValueOrDefault("phase", "").AsString();
        Hud.OnStateUpdated(prevPhase, phase);
        _cpuDelay = _battleKind == "practice" ? 0.34f : 0.24f;

        // A single attack can generate several prompts. Do not restart the lunge, glow and pose on each one.
        var players = State["players"].AsGodotArray();
        BeginPieceUpdate();
        // Release hover before a retained card is swapped, turned or sent on an attack lunge.
        foreach (var (piece, tween) in _hoverTweens)
        {
            tween.Kill();
            if (IsInstanceValid(piece)) ResetRaisedPiece(piece);
        }
        _hoverTweens.Clear();
        if (_playerStagePieces.TryGetValue(_hoveredStageSlot, out var hovered) && IsInstanceValid(hovered))
            ResetRaisedPiece(hovered);
        _hoveredStageSlot = -1;

        var sleeveTex = TextureNamed("sleeve");
        var stagePieces = new System.Collections.Generic.Dictionary<string, Sprite3D>();
        _playerStagePieces.Clear();
        var nextStageUids = new System.Collections.Generic.Dictionary<string, int>();
        var nextPoses = new System.Collections.Generic.Dictionary<int, string>();
        var nextCardPos = new System.Collections.Generic.Dictionary<int, Vector3>();
        var nextCardZone = new System.Collections.Generic.Dictionary<int, string>();
        var nextStageStats = new System.Collections.Generic.Dictionary<int, (int power, int soul)>();

        var instances = State["instances"].AsGodotDictionary();
        var poses = State.GetValueOrDefault("poses", new GDictionary()).AsGodotDictionary();
        var stats = State.GetValueOrDefault("stage_stats", new GDictionary()).AsGodotDictionary();
        bool hasPrev = _prevCardZone.Count > 0;

        for (int side = 0; side < 2; side++)
        {
            var p = players[side].AsGodotDictionary();
            var handOrigin = new Vector3(0f, 1.32f, side == 0 ? 4.05f : -1.75f);
            var deckPos = World(side, Zones["deck"], 0.12f);

            // Track visible returns to hand. Private draws animate from their public draw event.
            if (p["hand"].VariantType == Variant.Type.Array)
            {
                foreach (var huidV in p["hand"].AsGodotArray())
                {
                    int huid = huidV.AsInt32();
                    if (huid <= 0) continue;
                    nextCardPos[huid] = handOrigin;
                    nextCardZone[huid] = $"{side}:hand";
                    if (hasPrev && _prevCardZone.TryGetValue(huid, out var oldZ) && oldZ != $"{side}:hand" && Arena3D != null && IsInstanceValid(Arena3D))
                    {
                        var fromP = _prevCardPos.GetValueOrDefault(huid, deckPos);
                        var tex = side == 0 && instances.ContainsKey(huid) ? TextureNamed(instances[huid].AsString()) : sleeveTex;
                        Arena3D.SpawnTransientCardFlight(tex, fromP, handOrigin, Mathf.Pi * side, 0.34f, 0.24f);
                    }
                }
            }

            var stage = p["stage"].AsGodotArray();
            var markersDict = p.GetValueOrDefault("markers", new GDictionary()).AsGodotDictionary();

            for (int slot = 0; slot < 5; slot++)
            {
                int uid = stage[slot].AsInt32();
                if (uid == 0) continue;
                string poseStr = poses.GetValueOrDefault(uid, "stand").AsString();
                float angle = PoseAngle(poseStr);
                if (markersDict.TryGetValue(uid, out var mv) && mv.VariantType == Variant.Type.Array)
                {
                    var mArr = mv.AsGodotArray();
                    int mCnt = Mathf.Min(5, mArr.Count);
                    for (int i = 0; i < mCnt; i++)
                    {
                        int mUid = mArr[mArr.Count - 1 - i].AsInt32();
                        SpawnCardPiece(side, mUid, Front[slot] + new Vector2(0, 18 + 12 * i), angle, 0.009f - i * 0.0008f, mUid == 0, "marker", slot, i);
                    }
                }
                string skey = $"{side}:{slot}";
                var destination = World(side, Front[slot], 0.018f);
                bool retained = _pieces.ContainsKey(new PieceKey(uid));
                var piece = SpawnCardPiece(side, uid, Front[slot], angle, 0.018f, false, "stage", slot);
                stagePieces[skey] = piece;
                if (side == 0) _playerStagePieces[slot] = piece;
                nextStageUids[skey] = uid;
                nextPoses[uid] = poseStr;
                nextCardPos[uid] = destination;
                nextCardZone[uid] = $"{side}:stage:{slot}";

                // Track stage stat deltas for floating +Power / +Soul VFX!
                if (instances.ContainsKey(uid))
                {
                    var def = Battle.Catalog.Definition(instances[uid].AsInt32());
                    int effPow = def.GetValueOrDefault("power", 0).AsInt32();
                    int effSoul = def.GetValueOrDefault("soul", 1).AsInt32();
                    if (stats.TryGetValue(uid, out var sv) && sv.VariantType == Variant.Type.Dictionary)
                    {
                        var sd = sv.AsGodotDictionary();
                        effPow = sd.GetValueOrDefault("power", effPow).AsInt32();
                        effSoul = sd.GetValueOrDefault("soul", effSoul).AsInt32();
                    }
                    nextStageStats[uid] = (effPow, effSoul);
                    if (_prevStageStats.TryGetValue(uid, out var oldStat) && _prevStageUids.GetValueOrDefault(skey, 0) == uid)
                    {
                        var screenPos = Camera.UnprojectPosition(piece.GlobalPosition + Vector3.Up * 0.14f);
                        int dPow = effPow - oldStat.power;
                        int dSoul = effSoul - oldStat.soul;
                        if (dPow != 0)
                        {
                            string txt = dPow > 0 ? $"+{dPow}" : $"{dPow}";
                            Effects.SpawnFloatingStat(screenPos + new Vector2(0, -18), txt, dPow > 0 ? new Color("ffdf6b") : new Color("ff6e7a"), 32);
                            EmitBattleCue(dPow > 0 ? "power_up" : "power_down");
                            Arena3D?.PulseCardGlow(piece, dPow > 0 ? new Color("ffdf6b") : new Color("ff5c6c"), 0.42f);
                        }
                        if (dSoul != 0)
                        {
                            string txt = $"{dSoul:+0;-0} {CardDetails.SoulLabel(Hud.Lettering.Locale)}";
                            Effects.SpawnFloatingStat(screenPos + new Vector2(0, 14), txt, dSoul > 0 ? new Color("7ceeff") : new Color("ff9aa8"), 26);
                            EmitBattleCue(dSoul > 0 ? "soul_up" : "soul_down");
                        }
                    }
                }

                if (Arena3D != null && IsInstanceValid(Arena3D))
                {
                    if (_prevStageUids.GetValueOrDefault(skey, 0) != uid)
                    {
                        if (!retained)
                        {
                            var fromPos = _prevCardPos.GetValueOrDefault(uid, handOrigin);
                            Arena3D.AnimatePieceEntry(piece, fromPos, destination, 0.23f, 0.36f);
                        }
                        Arena3D.PulseCardGlow(piece, side == 0 ? new Color("66d4ff") : new Color("ff7888"), 0.42f);
                        Arena3D.SpawnImpactRing(destination, side == 0 ? new Color("66d4ff") : new Color("ff7888"), 1.05f, 0.32f);
                        Arena3D.SpawnBurstParticles3D(destination, side == 0 ? new Color("7ceeff") : new Color("ff9aa8"), 10, 0.36f);
                    }
                    else if (_prevPoses.TryGetValue(uid, out var oldPose) && oldPose != poseStr)
                    {
                        if (poseStr == "reverse")
                        {
                            Arena3D.PulseCardGlow(piece, new Color("ff4d5a"), 0.48f);
                            Arena3D.SpawnImpactRing(piece.GlobalPosition, new Color("ff4d5a"), 1.25f, 0.36f);
                            var sp = Camera.UnprojectPosition(piece.GlobalPosition + Vector3.Up * 0.12f);
                            Effects.SpawnFloatingStat(sp, CardDetails.ReverseLabel(Hud.Lettering.Locale), new Color("ff6675"), 30);
                        }
                    }
                }
            }

            foreach (var kv in Zones)
            {
                string zone = kv.Key;
                var pile = p[zone];
                int total = PileSize(pile);
                if (zone == "deck" && Arena3D != null && IsInstanceValid(Arena3D) && sleeveTex != null)
                {
                    Arena3D.UpdateDeckStack(side, total, World(side, kv.Value, 0f), sleeveTex);
                    continue; // The stack already owns the sleeve on top.
                }
                int count = Mathf.Min(total, zone is "level" or "clock" or "stock" ? 7 : 1);
                var memFaceUp = p.GetValueOrDefault("memory_face_up", new GArray()).AsGodotArray();
                for (int i = 0; i < count; i++)
                {
                    var uv = kv.Value;
                    if (zone == "clock") uv.X += 64 * i;
                    if (zone == "level") uv.Y -= 60 * i;
                    if (zone == "stock") uv.Y += 56 * i;
                    float angle = zone is "level" or "stock" or "climax" or "memory" ? Mathf.Pi * 0.5f : 0f;
                    int index = total - count + i;
                    int uid = pile.VariantType == Variant.Type.Array ? pile.AsGodotArray()[index].AsInt32() : 0;
                    bool hidden = uid == 0 || (zone == "memory" && index < memFaceUp.Count && !memFaceUp[index].AsBool());
                    float lift = 0.014f + 0.004f * i;
                    bool retained = !hidden && _pieces.ContainsKey(new PieceKey(uid));
                    var zpiece = SpawnCardPiece(side, uid, uv, angle, lift, hidden, zone, layer: i);
                    if (hidden) continue;
                    var target = World(side, uv, lift);
                    nextCardPos[uid] = target;
                    nextCardZone[uid] = $"{side}:{zone}";
                    if (!retained && hasPrev && _prevCardPos.TryGetValue(uid, out var from))
                        Arena3D.AnimatePieceEntry(zpiece, from, target, 0.24f, 0.30f);
                    else if (!retained && zone == "climax")
                        Arena3D.AnimatePieceEntry(zpiece, handOrigin, target, 0.26f, 0.34f);
                    if (zone == "climax" && _prevClimaxUid[side] != uid)
                    {
                        Arena3D.PulseCardGlow(zpiece, new Color("ffdf6b"), 0.55f);
                        Arena3D.SpawnImpactRing(target, new Color("ffdf6b"), 1.35f, 0.42f);
                    }
                }
                if (zone == "climax")
                    _prevClimaxUid[side] = pile.VariantType == Variant.Type.Array && pile.AsGodotArray().Count > 0
                        ? pile.AsGodotArray()[pile.AsGodotArray().Count - 1].AsInt32() : 0;
            }
        }

        ReleaseUnseenPieces();
        _prevStageUids.Clear();
        foreach (var kv in nextStageUids) _prevStageUids[kv.Key] = kv.Value;
        _prevPoses.Clear();
        foreach (var kv in nextPoses) _prevPoses[kv.Key] = kv.Value;
        _prevCardPos.Clear();
        foreach (var kv in nextCardPos) _prevCardPos[kv.Key] = kv.Value;
        _prevCardZone.Clear();
        foreach (var kv in nextCardZone) _prevCardZone[kv.Key] = kv.Value;
        _prevStageStats.Clear();
        foreach (var kv in nextStageStats) _prevStageStats[kv.Key] = kv.Value;

        AnimateRecentEvents(stagePieces);
        Effects.Synchronize(State);
        SyncAttackArrow();
        Hud.QueueRedraw();
        if (State.GetValueOrDefault("winner", -2).AsInt32() != -2)
            _resultPending = true;
    }

    private void AnimateRecentEvents(System.Collections.Generic.Dictionary<string, Sprite3D> stagePieces)
    {
        if (Arena3D == null || !IsInstanceValid(Arena3D)) return;
        var evs = State.GetValueOrDefault("public_events", new GArray()).AsGodotArray();
        for (int idx = _lastAnimatedEvent; idx < evs.Count; idx++)
        {
            var e = evs[idx].AsGodotDictionary();
            string kind = e.GetValueOrDefault("kind", "").AsString();
            var d = e.GetValueOrDefault("data", new GDictionary()).AsGodotDictionary();
            if (kind == "attack_declared")
            {
                int side = d.TryGetValue("player", out var pv) ? pv.AsInt32() : d.GetValueOrDefault("actor", State.GetValueOrDefault("active", 0).AsInt32()).AsInt32();
                int slot = d.GetValueOrDefault("slot", -1).AsInt32();
                string skey = $"{side}:{slot}";
                int attacker = d.GetValueOrDefault("uid", 0).AsInt32();
                if (slot is >= 0 and < 3 && stagePieces.TryGetValue(skey, out var piece) &&
                    attacker > 0 && piece.GetMeta("visible_uid").AsInt32() == attacker)
                {
                    var tgt = World(1 - side, Front[2 - slot], 0.02f);
                    Arena3D.AnimateAttackLunge(piece, tgt, 0.28f);
                    Arena3D.PulseCardGlow(piece, new Color("ffdf6b"), 0.44f);
                    Arena3D.SpawnImpactRing(tgt, new Color("7de6ff"), 1.35f, 0.38f);
                }
            }
        }
        _lastAnimatedEvent = evs.Count;
    }

    public void PlayResultAudio(int winner, string matchId)
    {
        string key = $"result:{matchId}";
        if (_resultSoundId == key || winner < 0) return;
        _resultSoundId = key;
        EmitBattleCue(winner == 0 ? "win" : "lose", new GDictionary { ["presentation_id"] = key });
        EmitBattleCue("voice", new GDictionary { ["character_id"] = _playerCharId, ["cue"] = winner == 0 ? "win" : "lose", ["presentation_id"] = key + "/vo" });
    }

    public void OpenCardDetails() => OpenVisibleDetails(Hud.CurrentFocusedUid());

    internal void OpenVisibleDetails(int uid)
    {
        if (DetailsOverlay == null || !IsInstanceValid(DetailsOverlay)) return;
        var instances = State.GetValueOrDefault("instances", new GDictionary()).AsGodotDictionary();
        if (uid <= 0 || !instances.ContainsKey(uid)) return;
        Hud.CancelHandDrag();
        int cid = instances[uid].AsInt32();
        var stats = State.GetValueOrDefault("stage_stats", new GDictionary()).AsGodotDictionary();
        GDictionary live = stats.TryGetValue(uid, out var lv) && lv.VariantType == Variant.Type.Dictionary ? lv.AsGodotDictionary() : new GDictionary();
        PlayUiCue("ui_window_open");
        DetailsOverlay.OpenDetails(cid, live);
    }

    public void OpenBattleLog()
    {
        if (DetailsOverlay == null || !IsInstanceValid(DetailsOverlay)) return;
        if (DetailsOverlay.Mode == "log")
        {
            PlayUiCue("ui_cancel");
            DetailsOverlay.Close();
        }
        else
        {
            Hud.CancelHandDrag();
            PlayUiCue("ui_window_open");
            DetailsOverlay.OpenLog();
        }
    }

    internal virtual void ChangeLanguage(string code)
    {
        if (LanguageCode == code) return;
        LanguageCode = code;
        Hud.Configure(this);
        Hud.QueueRedraw();
        Effects.ChangeLanguage();
        DetailsOverlay.Configure(this, code);
    }

    public void OpenInFightOptions()
    {
        if (_optionsLayer != null && IsInstanceValid(_optionsLayer)) { CloseInFightOptions(); return; }
        if (!ResourceLoader.Exists(OptionsScenePath, "PackedScene")) return;
        Hud.CancelHandDrag();
        PlayUiCue("ui_window_open");
        _optionsLayer = new CanvasLayer { Layer = 15 };
        AddChild(_optionsLayer);
        var opt = GD.Load<PackedScene>(OptionsScenePath).Instantiate<OptionsScreen>();
        opt.LanguageCode = LanguageCode;
        opt.OptionPreferences = OptionPreferences as Preferences;
        if (opt.OptionPreferences?.GetParent() is ScreenFlow flow) flow.ConfigureOptions(opt);
        opt.BackRequested += () => Callable.From(CloseInFightOptions).CallDeferred();
        _optionsLayer.AddChild(opt);
    }

    private void CloseInFightOptions()
    {
        PlayUiCue("ui_cancel");
        if (_optionsLayer != null && IsInstanceValid(_optionsLayer))
        {
            _optionsLayer.QueueFree();
            _optionsLayer = null;
        }
        if (OptionPreferences is Preferences preferences)
        {
            FightPreferences = preferences.FightValues();
            _cpuPolicy.SetDifficulty(_battleKind == "practice" ? CpuPolicy.Casual : FightPreferences.GetValueOrDefault("difficulty", 0).AsInt32());
        }
    }

    public override void _ExitTree()
    {
        _openingDealTween?.Kill();
        if (_battleAudio != null && IsInstanceValid(_battleAudio) && _battleAudio.IsNodeReady())
            _battleAudio.StopMusic();
    }

    public int PileSize(Variant pile) =>
        pile.VariantType == Variant.Type.Dictionary
            ? pile.AsGodotDictionary().GetValueOrDefault("count", 0).AsInt32()
            : (pile.VariantType == Variant.Type.Array ? pile.AsGodotArray().Count : 0);

    public override void _Process(double delta)
    {
        if (State.Count == 0 || Effects.IsBlocking || (_optionsLayer != null && IsInstanceValid(_optionsLayer)))
            return;
        int winner = State.GetValueOrDefault("winner", -2).AsInt32();
        if (winner != -2)
        {
            if (_resultPending)
            {
                _resultPending = false;
                EmitSignal(SignalName.MatchFinished, winner);
            }
            return;
        }
        // A CPU action can invalidate the card being inspected just like an automatic local pass.
        if (PendingConfirmation.Count > 0 || Hud.PendingChoices.Count > 0 || Hud.Inspected.Count > 0 || DetailsOverlay.IsOpen()) return;
        if (State.GetValueOrDefault("actor", 0).AsInt32() == 0)
        {
            var auto = AutomaticLocalChoice();
            if (auto.Count > 0)
            {
                var command = auto.Duplicate(true);
                command["automatic"] = true;
                ApplyAction(command);
            }
            return;
        }
        _cpuDelay -= (float)delta;
        if (_cpuDelay > 0f) return;
        var commands = Battle.ViewFor(1).GetValueOrDefault("actions", new GArray()).AsGodotArray();
        if (commands.Count > 0)
        {
            var chosen = _cpuPolicy.ChooseAction(Battle, 1, commands);
            if (chosen.Count > 0) ApplyAction(chosen);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (Hud == null || !IsVisibleInTree() ||
            @event is not InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } release) return;
        bool wasDrag = Hud.IsDraggingHandCard;
        bool acted = Hud.FinishHandDrag(Hud.GetGlobalTransformWithCanvas().AffineInverse() * release.Position);
        if (wasDrag || acted) GetViewport().SetInputAsHandled();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusOut) Hud?.CancelHandDrag();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || (_optionsLayer != null && IsInstanceValid(_optionsLayer))) return;

        var mousePosition = @event is InputEventMouse mouse
            ? Hud.GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position
            : Vector2.Zero;

        // Smooth hover + drag + subtle 3D parallax tracking
        if (@event is InputEventMouseMotion)
        {
            Arena3D?.SetParallaxCursor(new Vector2(mousePosition.X / 1920f, mousePosition.Y / 1080f));
            if (DetailsOverlay == null || !DetailsOverlay.IsOpen())
                Hud.HandleHover(mousePosition);
            return;
        }
        if (DetailsOverlay != null && IsInstanceValid(DetailsOverlay) && DetailsOverlay.IsOpen())
        {
            if (@event.IsActionPressed("ui_cancel") || @event.IsActionPressed("ui_accept")) { PlayUiCue("ui_cancel"); DetailsOverlay.Close(); }
            else if (@event.IsActionPressed("ui_up")) DetailsOverlay.Scroll(1);
            else if (@event.IsActionPressed("ui_down")) DetailsOverlay.Scroll(-1);
            else if (@event is InputEventMouseButton mb && mb.Pressed)
            {
                if (mb.ButtonIndex == MouseButton.WheelUp) DetailsOverlay.Scroll(1);
                else if (mb.ButtonIndex == MouseButton.WheelDown) DetailsOverlay.Scroll(-1);
                else { PlayUiCue("ui_cancel"); DetailsOverlay.Close(); }
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        // Allow crisp click / Accept to fast-forward blocking cut-ins after initial entrance
        if (Effects.IsBlocking)
        {
            if (@event.IsActionPressed("ui_accept") || (@event is InputEventMouseButton fmb && fmb.Pressed && fmb.ButtonIndex == MouseButton.Left))
            {
                if (Effects.TryFastForward())
                    GetViewport().SetInputAsHandled();
            }
            return;
        }

        bool rightClick = @event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true };
        if (PendingConfirmation.Count > 0)
        {
            if (@event.IsActionPressed("ui_cancel") || rightClick) CancelPendingConfirmation();
            else if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right"))
            {
                Hud.ConfirmFocus = 1 - Hud.ConfirmFocus;
                PlayUiCue("ui_select");
                Hud.QueueRedraw();
            }
            else if (@event.IsActionPressed("ui_accept"))
            {
                if (Hud.ConfirmFocus == 0) ChooseAction(PendingConfirmation);
                else CancelPendingConfirmation();
            }
            else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) Hud.Click(mousePosition);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.I) { OpenCardDetails(); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode == Key.L) { OpenBattleLog(); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode == Key.O) { OpenInFightOptions(); GetViewport().SetInputAsHandled(); return; }
        }
        if (@event is InputEventJoypadButton joy && joy.Pressed)
        {
            if (joy.ButtonIndex == JoyButton.Y) { OpenCardDetails(); GetViewport().SetInputAsHandled(); return; }
            if (joy.ButtonIndex == JoyButton.LeftStick) { OpenBattleLog(); GetViewport().SetInputAsHandled(); return; }
            if (joy.ButtonIndex == JoyButton.Start) { OpenInFightOptions(); GetViewport().SetInputAsHandled(); return; }
        }

        if (rightClick && Hud.Inspected.Count == 0 && Hud.TryInspect(mousePosition))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Hud.Inspected.Count > 0)
        {
            if (@event.IsActionPressed("ui_left")) Hud.InspectMove(-1);
            else if (@event.IsActionPressed("ui_right")) Hud.InspectMove(1);
            else if (@event.IsActionPressed("ui_accept")) Hud.ChooseInspected();
            else if (@event.IsActionPressed("ui_cancel") || rightClick) Hud.CloseInspection();
            else if (@event is InputEventMouseButton mb && mb.Pressed)
            {
                if (mb.ButtonIndex == MouseButton.WheelUp) Hud.InspectMove(-1);
                else if (mb.ButtonIndex == MouseButton.WheelDown) Hud.InspectMove(1);
                else if (mb.ButtonIndex == MouseButton.Left) Hud.TryInspect(mousePosition);
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (Hud.PendingChoices.Count > 0)
        {
            int maxIdx = Hud.PendingChoices.Count;
            if (@event.IsActionPressed("ui_cancel") || rightClick) { Hud.ClearPendingChoices(); PlayUiCue("ui_cancel"); }
            else if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_up"))
            {
                Hud.ChoiceModalFocus = Mathf.PosMod(Hud.ChoiceModalFocus - 1, maxIdx + 1);
                PlayUiCue("ui_select");
                Hud.QueueRedraw();
            }
            else if (@event.IsActionPressed("ui_right") || @event.IsActionPressed("ui_down"))
            {
                Hud.ChoiceModalFocus = Mathf.PosMod(Hud.ChoiceModalFocus + 1, maxIdx + 1);
                PlayUiCue("ui_select");
                Hud.QueueRedraw();
            }
            else if (@event.IsActionPressed("ui_accept"))
            {
                if (Hud.ChoiceModalFocus == maxIdx) { Hud.ClearPendingChoices(); PlayUiCue("ui_cancel"); }
                else { var c = Hud.PendingChoices[Hud.ChoiceModalFocus]; Hud.ClearPendingChoices(); ChooseAction(c); }
            }
            else if (@event is InputEventMouseButton { Pressed: true } button)
            {
                if (button.ButtonIndex == MouseButton.Left) Hud.Click(mousePosition);
                else if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                {
                    int step = button.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
                    Hud.ChoiceModalFocus = Mathf.Clamp(Hud.ChoiceModalFocus + step, 0, maxIdx - 1);
                }
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if ((@event is InputEventKey hk && hk.Pressed && !hk.Echo && hk.Keycode == Key.H)
            || (@event is InputEventJoypadButton hj && hj.Pressed && hj.ButtonIndex == JoyButton.LeftShoulder))
        {
            Hud.ToggleHand();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event.IsActionPressed("ui_cancel") && (Hud.PendingSlotPlayUid > 0 || Hud.IsDraggingHandCard || Hud.HasPendingHandPress))
        {
            Hud.CancelHandDrag();
            PlayUiCue("ui_cancel");
            Hud.QueueRedraw();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event.IsActionPressed("ui_cancel") && Hud.HandleChoiceCancel(@event is InputEventJoypadButton))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event.IsActionPressed("ui_cancel") && Hud.HandOpen)
        {
            Hud.ToggleHand();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event.IsActionPressed("ui_cancel"))
        {
            PlayUiCue("ui_cancel");
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.BackRequested);
            return;
        }

        if (@event is InputEventMouseButton lmb && lmb.Pressed && lmb.ButtonIndex == MouseButton.Left)
        {
            var mpos = mousePosition;
            if (Hud.HandKey.HasPoint(mpos)) { Hud.ToggleHand(); GetViewport().SetInputAsHandled(); return; }
            if (Hud.DetailsKey.HasPoint(mpos)) { OpenCardDetails(); GetViewport().SetInputAsHandled(); return; }
            if (Hud.OptionKey.HasPoint(mpos)) { OpenInFightOptions(); GetViewport().SetInputAsHandled(); return; }
            if (Hud.LogKey.HasPoint(mpos)) { OpenBattleLog(); GetViewport().SetInputAsHandled(); return; }
        }

        if (Options.Count == 0 || Options[0].AsGodotDictionary().GetValueOrDefault("actor", 1).AsInt32() != 0)
            return;

        string phase = State.GetValueOrDefault("phase", "").AsString();
        if (phase is "mulligan" or "discard")
        {
            if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space } or
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X })
            {
                Hud.ToggleCurrentHandBatchCard();
                GetViewport().SetInputAsHandled();
                return;
            }
            bool left = @event.IsActionPressed("ui_left", true) || @event.IsActionPressed("ui_up", true);
            if (left || @event.IsActionPressed("ui_right", true) || @event.IsActionPressed("ui_down", true))
            {
                Hud.MoveBatchFocus(left ? -1 : 1);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_up")) Cycle(-1);
        else if (@event.IsActionPressed("ui_right") || @event.IsActionPressed("ui_down")) Cycle(1);
        else if (@event.IsActionPressed("ui_accept"))
        {
            if (phase == "mulligan") SubmitMulliganSelection();
            else if (phase == "discard") SubmitBatchDiscard();
            else ChooseAction(Options[Choice].AsGodotDictionary());
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) Cycle(-1);
            else if (mb.ButtonIndex == MouseButton.WheelDown) Cycle(1);
            else if (mb.ButtonIndex == MouseButton.Left) Hud.Click(mousePosition);
            else return;
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public void Cycle(int step)
    {
        if (Options.Count == 0) return;
        int prev = Choice;
        if (Hud.PendingSlotPlayUid > 0)
        {
            for (int n = 1; n <= Options.Count; n++)
            {
                int next = Mathf.PosMod(prev + Math.Sign(step) * n, Options.Count);
                var option = Options[next].AsGodotDictionary();
                if (option.GetValueOrDefault("kind", "").AsString() != "play" ||
                    option.GetValueOrDefault("uid", 0).AsInt32() != Hud.PendingSlotPlayUid) continue;
                Choice = next;
                break;
            }
        }
        else Choice = Mathf.PosMod(Choice + step, Options.Count);
        if (Choice != prev) PlayUiCue("ui_select");
        SyncAttackArrow();
        Hud.QueueRedraw();
    }
}
