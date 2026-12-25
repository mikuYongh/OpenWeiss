using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.Battle;
using WsoGodot.UiRuntime;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

/// <summary>Plays public battle events in order, including the audio and camera cues for each reveal.</summary>
public partial class BattleEffects : Node2D
{
    private const string Dir = "res://screens/fight/presentation";
    private readonly Queue<GDictionary> _pending = new();
    private readonly List<FloatingPopup> _popups = new();
    private readonly HashSet<int> _damageFlips = new();
    private FightScreen _table;
    private BattleText _text;
    private Font _fontUi;
    private GDictionary _phaseBanner;
    private int _cursor;
    private int _phaseSide = -1;
    private string _lastPhaseBanner = "";
    private string _kind = "";
    private float _elapsed;
    private float _totalTime;
    private float _skipAfter;
    private const float OpeningFrames = 75 + 50 + 100 + 20;
    private const float OrderFrames = 46 + 84 + 30 + 42 + 6;
    private int _side;
    private int _cardId;
    private bool _horizontal;
    private bool _dealQueued;
    private bool _cameraFocused;
    private bool _suspended;

    private sealed class FloatingPopup
    {
        public Vector2 Pos;
        public string Text;
        public Color Color;
        public float Elapsed;
        public float Duration;
        public int FontSize;
    }

    public GDictionary Current { get; private set; } = new();
    public bool OpeningHandHidden { get; private set; }
    public bool IsBlocking => Suspended || (Current.Count > 0 && Current.GetValueOrDefault("blocking", true).AsBool());
    public bool Suspended
    {
        get => _suspended;
        set
        {
            _suspended = value;
            if (value) _phaseAnim?.Stop();
            else if (_phaseSide >= 0 && _phaseAnim != null && _phaseAnim.Visible) _phaseAnim.Play(60, true);
        }
    }

    public override void _Ready()
    {
        ZIndex = 25;
        _phaseAnim = GetNode<GtsfScene>("Phase");
        _eventAnim = GetNode<GtsfScene>("Event");
        _language = GetNode<GtsfScene>("Language");
        _additiveLayer = new Node2D
        {
            Name = "AdditiveFx", ShowBehindParent = true,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
        _additiveLayer.Draw += DrawComboLight;
        AddChild(_additiveLayer);
    }

    public void Configure(FightScreen ownerTable, BattleText bitmapText)
    {
        _table = ownerTable;
        _text = bitmapText;
        _phaseAnim.LoadInterface(Dir + "/fight.json", Dir);
        _eventAnim.LoadInterface(Dir + "/fight.json", Dir);
        ChangeLanguage();
        _fightBaseTex = BattleText.LoadPng(Dir + "/fight_base_8888.png");
        _triggerIconTex = BattleText.LoadPng(Dir + "/cardtxticon_base_8888.png");
    }

    internal void ChangeLanguage()
    {
        _fontUi = OfficialFont.GetGothic(_table.LanguageCode);
        _language.LoadInterface($"{Dir}/fight_lang_{_text.Locale}.json", Dir);
        if (_kind == "phase_cut") ShowLanguage(Current["lang_shape"].AsInt32());
        _thinking = "";
    }

    public void Reset()
    {
        _pending.Clear();
        _popups.Clear();
        _damageFlips.Clear();
        _phaseBanner = null;
        _cursor = 0;
        _phaseSide = -1;
        _lastPhaseBanner = "";
        _dealQueued = false;
        ReleaseCamera();
        OpeningHandHidden = true;
        Suspended = false;
        _phaseAnim?.Stop();
        _phaseAnim?.Hide();
        ClearPresentation();
    }

    public void SpawnFloatingStat(Vector2 screenPos, string text, Color color, int fontSize = 30, float duration = 0.92f)
    {
        if (string.IsNullOrEmpty(text) || duration <= 0) return;
        _popups.Add(new FloatingPopup { Pos = screenPos, Text = text, Color = color, Duration = duration, FontSize = fontSize });
        QueueRedraw();
    }

    public bool TryFastForward()
    {
        if (Suspended || Current.Count == 0 || _elapsed < _skipAfter) return false;
        // A skip during the entrance should still show what was revealed, especially on a CPU choice.
        float reveal = _kind switch
        {
            "match_start" => 145 / OpeningFrames, "first_chosen" => 174 / OrderFrames,
            "janken_result" or "trigger" => 0.54f, "attack_decl" => 0.52f,
            "level_up" => 0.58f, "damage_cancel" => 0.43f, _ => 0
        };
        StopCurrentAudio();
        if (_elapsed < reveal * _totalTime)
        {
            _elapsed = reveal * _totalTime;
            SampleTracks(reveal);
            _skipAfter = _elapsed + 0.14f;
            QueueRedraw();
            return true;
        }
        Advance();
        return true;
    }

    private static GDictionary Presentation(string kind, string key, int side, float seconds, string cue = "", string voice = "")
    {
        var item = new GDictionary
        {
            ["kind"] = kind, ["presentation_id"] = key, ["side"] = side, ["seconds"] = seconds,
            ["blocking"] = kind != "phase_cut" && seconds > 0
        };
        if (cue.Length > 0) item["cue"] = cue;
        if (voice.Length > 0) item["voice"] = voice;
        return item;
    }

    public void QueueOpeningChoreography()
    {
        Suspended = false;
        OpeningHandHidden = true;
        _pending.Enqueue(Presentation("opening_fade", "opening_fade_curtain", 0, 0.35f, "start_fade_1"));
        _pending.Enqueue(Presentation("match_start", "match_start_cutin", 0, OpeningFrames / 60, "start_cutin", "battle_start"));
        // StartMulligan publishes first_chosen and the two five-card draws, even for a fixed first seat.
        if (Current.Count == 0) Advance();
    }

    public void QueueMatchStart() => QueueOpeningChoreography();

    public void Synchronize(GDictionary state, bool openingDealQueued = false)
    {
        if (Suspended) return;
        int active = state.GetValueOrDefault("active", 0).AsInt32();
        int turn = state.GetValueOrDefault("turn", 1).AsInt32();
        if (turn > 0 && _phaseSide != active) StartPhaseSweep(active);

        var events = state.GetValueOrDefault("public_events", new GArray()).AsGodotArray();
        bool hasNewPresentation = false;
        for (int index = _cursor; index < events.Count; index++)
        {
            var e = events[index].AsGodotDictionary();
            var d = e.GetValueOrDefault("data", new GDictionary()).AsGodotDictionary();
            string kind = e.GetValueOrDefault("kind", "").AsString();
            int side = d.GetValueOrDefault("player", d.GetValueOrDefault("actor", active)).AsInt32();
            int cardId = d.GetValueOrDefault("card_id", 0).AsInt32();
            string key = $"{index}/{kind}";

            GDictionary Add(string name, float seconds, string cue = "", string voice = "", int? seat = null)
            {
                var item = Presentation(name, key, seat ?? side, seconds, cue, voice);
                if (cardId > 0) item["id"] = cardId;
                if (seconds > 0)
                {
                    hasNewPresentation = true;
                    _phaseBanner = null;
                }
                _pending.Enqueue(item);
                return item;
            }

            switch (kind)
            {
                case "janken_result":
                {
                    var hands = d.GetValueOrDefault("hands", new GArray()).AsGodotArray();
                    if (hands.Count != 2) break;
                    var item = Add(kind, 1.05f, "card_open");
                    item["p0"] = hands[0];
                    item["p1"] = hands[1];
                    item["winner"] = d.GetValueOrDefault("winner", -1);
                    break;
                }
                case "first_chosen":
                {
                    int first = d.GetValueOrDefault("first", side).AsInt32();
                    Add(kind, OrderFrames / 60, "first_or_second", seat: first)["first"] = first;
                    if (!_dealQueued)
                    {
                        _dealQueued = true;
                        _pending.Enqueue(Presentation("opening_deal", "opening_deal_cards", 0, 0.68f, voice: "initial_hand"));
                    }
                    break;
                }
                case "phase_changed":
                {
                    string phase = d.GetValueOrDefault("phase", "").AsString();
                    // 'attack' is the repeated declaration prompt, 'attack_phase' is the phase boundary.
                    int shape = phase switch
                    {
                        "stand" => 1, "draw" => 2, "clock" => 3, "main" => 4,
                        "climax" => 5, "attack_phase" => 6, "end" => 7, _ => 0
                    };
                    if (shape == 0) break;
                    int seat = d.GetValueOrDefault("active", active).AsInt32();
                    int number = d.GetValueOrDefault("turn", turn).AsInt32();
                    string bannerKey = $"{number}/{seat}/{phase}";
                    if (bannerKey == _lastPhaseBanner) break;
                    _lastPhaseBanner = bannerKey;
                    // One rules revision may advance through several headings. A stale banner must
                    // never hold up a reveal or let input pass through a queued blocking cut-in.
                    _phaseBanner = Presentation("phase_cut", key, seat, 0.60f, "phase_cutin");
                    _phaseBanner["phase"] = phase;
                    _phaseBanner["turn"] = number;
                    _phaseBanner["lang_shape"] = shape;
                    if (phase is "draw" or "end") Add("sound", 0, voice: phase == "draw" ? "draw" : "end_phase", seat: seat);
                    break;
                }
                case "stand": Add("sound", 0, "stand", "stand"); break;
                case "attack_declared":
                {
                    var item = Add("attack_decl", 0.73f, "rest", "attack");
                    string mode = d.GetValueOrDefault("mode", "front").AsString();
                    item["mode"] = mode;
                    item["text"] = mode switch { "direct" => "2/5", "side" => "2/7", _ => "2/6" };
                    break;
                }
                case "cx_combo":
                {
                    var item = Add(kind, 1.06f, "cx_combo", "cx_combo");
                    item["climax_id"] = d.GetValueOrDefault("climax_id", 0);
                    item["card_id"] = cardId;
                    item["lang_shape"] = 26;
                    break;
                }
                case "trigger":
                    // A check can reveal no icons, or require a later choice of resolution order.
                    Add("trigger_reveal", 0.32f, "trigger", "trigger")["text"] = "12/12";
                    break;
                case "trigger_icon":
                {
                    int icon = d.GetValueOrDefault("icon", 0).AsInt32();
                    var definition = OfflineBattle.TriggerDefinition(icon);
                    if (definition.Count == 0) break;
                    var item = Add("trigger", 1.04f, "trigger_cutin");
                    item["icon"] = icon;
                    item["lang_shape"] = definition["shape"];
                    item["cause"] = d.GetValueOrDefault("cause", "trigger");
                    break;
                }
                case "damage_reveal":
                {
                    int i = d.GetValueOrDefault("index", 0).AsInt32();
                    if (i == 0) _damageFlips.Clear();
                    _damageFlips.Add(i);
                    int target = d.GetValueOrDefault("target", 1 - side).AsInt32();
                    QueueDamageFlip(key, target, cardId, i, d.GetValueOrDefault("amount", i + 1).AsInt32(),
                        d.GetValueOrDefault("last", false).AsBool());
                    hasNewPresentation = true;
                    _phaseBanner = null;
                    break;
                }
                case "damage_cancelled":
                case "damage_dealt":
                {
                    int target = d.GetValueOrDefault("target", 1 - side).AsInt32();
                    var ids = d.GetValueOrDefault("card_ids", new GArray()).AsGodotArray();
                    // Old histories only have settlement. New ones can contain refresh/level
                    // interrupts and span several Synchronize calls between the same packet's flips.
                    for (int i = 0; i < ids.Count; ++i)
                        if (!_damageFlips.Contains(i))
                            QueueDamageFlip($"{key}/flip/{i}", target, ids[i].AsInt32(), i, ids.Count, i == ids.Count - 1);
                    _damageFlips.Clear();
                    if (kind == "damage_cancelled")
                    {
                        var item = Add("damage_cancel", 0.68f, "damage_cancelled", "damage_step", target);
                        item["lang_shape"] = 24;
                        item["id"] = ids.Count > 0 ? ids[ids.Count - 1].AsInt32() : 0;
                    }
                    else if (ids.Count > 0)
                        Add("damage_impact", 0.38f, "damage_hit", "damage", target)["count"] = ids.Count;
                    break;
                }
                case "brainstorm_reveal":
                case "reveal":
                case "resonance_reveal":
                    if (cardId > 0) Add(kind, kind == "brainstorm_reveal" ? 0.24f : 0.45f, "card_open");
                    break;
                case "level":
                {
                    int level = d.GetValueOrDefault("level", 0).AsInt32();
                    if (level == 0 && state.TryGetValue("players", out var players) && players.AsGodotArray().Count > side)
                        level = _table.PileSize(players.AsGodotArray()[side].AsGodotDictionary()["level"]);
                    if (level is < 1 or > 3) break;
                    var item = Add("level_up", 1.17f, "level_up", "level_up");
                    item["level"] = level;
                    item["lang_shape"] = 9 + level;
                    break;
                }
                case "refresh": Add(kind, 0.66f, "refresh", "refresh")["lang_shape"] = 8; break;
                case "power_comparison":
                    Add("battle_clash", 0.74f, "battle_step_cutin")["power"] = new GArray
                        { d.GetValueOrDefault("attacker", 0), d.GetValueOrDefault("defender", 0) };
                    break;
                case "play_climax": Add("climax_play", 0.54f, "climax_use", "climax"); break;
                case "play_character": Add("sound", 0, voice: "play"); break;
                case "play_event": Add("sound", 0, "event_play", "event_play"); break;
                case "counter_played":
                    // A backup also logs 'backup'. A zero-power event counter already logged 'play_event'.
                    if (d.GetValueOrDefault("power", 0).AsInt32() > 0) Add("sound", 0, "power_up_counter", "power_up");
                    break;
                case "card_reversed": Add("sound", 0, "reverse", "reverse"); break;
                case "draw_card":
                    if (!openingDealQueued && !(_dealQueued && d.GetValueOrDefault("count", 1).AsInt32() == 5 && e.GetValueOrDefault("phase", "").AsString() == "mulligan"))
                        Add("sound", 0, side == 0 ? "draw" : "draw_opponent")["draw_flight"] = true;
                    break;
                case "clock_put": Add("sound", 0, "clock_put", "clock"); break;
                case "end_discard":
                case "climax_to_waiting": Add("sound", 0, "to_waiting_room"); break;
            }
        }
        _cursor = events.Count;
        if (state.GetValueOrDefault("winner", -2).AsInt32() != -2) _phaseBanner = null;
        if (_kind == "phase_cut" && !hasNewPresentation && _phaseBanner == null)
        {
            while (_pending.TryPeek(out var sound) && sound["kind"].AsString() == "sound") EmitCues(_pending.Dequeue());
        }
        else if (Current.Count == 0 || _kind == "phase_cut") Advance();
    }

    private void QueueDamageFlip(string key, int target, int cardId, int index, int amount, bool last)
    {
        var flip = Presentation("damage_flip", key, target, last ? 0.29f : 0.22f, last ? "damage_lastone" : "damage_reveal");
        flip["id"] = cardId;
        flip["step_idx"] = index + 1;
        flip["step_total"] = amount;
        flip["text"] = "12/14";
        _pending.Enqueue(flip);
    }

    private void EmitCues(GDictionary item)
    {
        string key = item["presentation_id"].AsString();
        // A drawn card was private in the previous snapshot, so its old UID has no projected position.
        if (item.ContainsKey("draw_flight"))
        {
            int side = item["side"].AsInt32();
            _table.Arena3D.SpawnTransientCardFlight(_table.TextureNamed("sleeve"), _table.World(side, FightScreen.Zones["deck"], 0.15f),
                new Vector3(side == 0 ? 1.45f : 1.85f, 1.1f, side == 0 ? 4.35f : -1.80f), Mathf.Pi * side, 0.26f, 0.23f);
        }
        if (item.TryGetValue("cue", out var cue))
        {
            var context = new GDictionary { ["presentation_id"] = key };
            if (item.TryGetValue("count", out var count)) context["count"] = count;
            _table.EmitBattleCue(cue.AsString(), context);
        }
        if (item.TryGetValue("voice", out var voice)) EmitVoice(item["side"].AsInt32(), voice.AsString(), key);
    }

    private void EmitVoice(int side, string cue, string key) => _table.EmitBattleCue("voice", new GDictionary
    {
        ["character_id"] = _table.CharacterIdFor(side), ["cue"] = cue, ["presentation_id"] = key + "/vo"
    });

    private void PlayAccent(string cue) => _table.EmitBattleCue(cue,
        new GDictionary { ["presentation_id"] = $"{Current["presentation_id"].AsString()}/{cue}" });

    private void StopCurrentAudio() => _table.EmitBattleCue("skip_presentation",
        new GDictionary { ["presentation_id"] = Current["presentation_id"] });

    private void Advance()
    {
        if (Suspended) return;
        if (Current.Count > 0 && (Engine.TimeScale > 1 || _kind == "phase_cut" && _elapsed < _totalTime))
            StopCurrentAudio();
        if (_kind == "opening_deal")
        {
            OpeningHandHidden = false;
            _table.Hud?.QueueRedraw();
        }
        bool wasBlocking = IsBlocking;
        if (_kind == "opening_fade") _phaseAnim.SetFrame(10);
        if (_kind == "match_start") _phaseAnim.Hide();
        ClearPresentation();
        _table.Hud?.QueueRedraw();
        while (_pending.TryPeek(out var next) && next["kind"].AsString() == "sound") EmitCues(_pending.Dequeue());
        if (_pending.Count != 0) Current = _pending.Dequeue();
        else if (_phaseBanner != null)
        {
            Current = _phaseBanner;
            _phaseBanner = null;
        }
        if (wasBlocking && !IsBlocking)
        {
            ReleaseCamera();
            _table.SyncAttackArrow();
        }
        if (Current.Count == 0) return;

        _kind = Current["kind"].AsString();
        _totalTime = Current["seconds"].AsSingle();
        _elapsed = 0;
        // The fifth pair of initial cards lands at 4 * .075 + .34 seconds.
        _skipAfter = _kind switch
        {
            "opening_deal" => 0.64f,
            "trigger_reveal" or "damage_flip" or "brainstorm_reveal" => _totalTime * 0.72f,
            _ => 0.14f
        };
        _side = Current["side"].AsInt32();
        _cardId = Current.GetValueOrDefault("id", 0).AsInt32();
        _horizontal = _cardId > 0 && _table.DisplayCard(_cardId).GetValueOrDefault("kind", "").AsString() == "climax";
        BeginTracks();
        SampleTracks(0);
        EmitCues(Current);
        PlayArenaCues();
    }

    private void ReleaseCamera()
    {
        if (!_cameraFocused) return;
        _cameraFocused = false;
        _table?.Arena3D?.FocusCamera("default");
    }

    private void PlayArenaCues()
    {
        var arena = _table.Arena3D;
        if (_kind == "opening_fade") PlayAccent("shuffle");
        if (_kind == "opening_deal") _table.TriggerOpeningDealFlights();
        if (arena == null || !IsInstanceValid(arena)) return;
        if (_kind is "attack_decl" or "trigger_reveal")
        {
            _cameraFocused = true;
            arena.FocusCamera(_kind == "attack_decl" ? "attack" : "trigger");
        }
        switch (_kind)
        {
            case "opening_fade": arena.PlayOpeningCameraSwoop(0.68f); break;
            case "match_start": arena.FlashRimLights(Arena3D.Gold, 0.9f); break;
            case "opening_deal": arena.FlashRimLights(new Color("7de6ff"), 0.5f); break;
            case "trigger_reveal":
            case "damage_flip":
            case "brainstorm_reveal":
                if (_cardId > 0)
                    arena.SpawnCardFlip3D(_table.TextureNamed(_cardId.ToString()),
                        _table.World(_side, FightScreen.Zones["deck"], 0.16f), Arena3D.StageCenter + Vector3.Up * 0.45f,
                        new Color(_kind == "damage_flip" ? "ff8896" : "7de6ff"), _totalTime * 0.68f);
                break;
            case "trigger": arena.FlashRimLights(new Color("66e8ff"), 0.65f); break;
            case "damage_impact":
            case "damage_cancel":
            {
                bool cancel = _kind == "damage_cancel";
                Color color = new(cancel ? "66e8ff" : "ff4d5a");
                var target = _table.World(_side, FightScreen.Zones["clock"], 0.06f);
                arena.SpawnImpactRing(target, color, cancel ? 1.85f : 1.65f, 0.45f);
                arena.FlashRimLights(color, 0.55f);
                if (cancel) arena.SpawnBurstParticles3D(target, color, 14, 0.44f);
                else arena.ShakeCamera(0.085f, 0.26f);
                break;
            }
            case "battle_clash": arena.ShakeCamera(0.065f, 0.24f); break;
            case "cx_combo":
            case "climax_play":
            case "level_up":
                arena.ShakeCamera(0.075f, 0.30f);
                arena.FlashRimLights(_kind == "cx_combo" ? new Color("ffbc39") : Arena3D.Gold, 0.85f);
                arena.SpawnBurstParticles3D(Arena3D.StageCenter + Vector3.Up * 0.15f, Arena3D.Gold, 16, 0.52f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (Suspended) return;
        float dt = (float)delta;
        if (_popups.Count > 0 && !IsBlocking)
        {
            for (int i = _popups.Count - 1; i >= 0; --i)
            {
                var item = _popups[i];
                item.Elapsed += dt;
                if (item.Elapsed >= item.Duration) _popups.RemoveAt(i);
            }
            QueueRedraw();
        }
        if (Current.Count == 0)
        {
            UpdateThinking(dt);
            return;
        }
        _elapsed = Mathf.Min(_elapsed + dt, _totalTime);
        SampleTracks(_elapsed / _totalTime);
        if (_elapsed >= _totalTime) Advance();
        else
        {
            QueueRedraw();
            if (_kind == "cx_combo") _additiveLayer.QueueRedraw();
        }
    }
}
