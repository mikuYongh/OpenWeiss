using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.UiRuntime;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Fight;

/// <summary>
/// Screen-space battle interface. World-space card locations are projected through the active camera.
/// </summary>
public partial class Hud : Node2D
{
    private const string Dir = "res://screens/fight/presentation/";
    private const string ChrDir = Dir + "characters/";
    private static readonly PackedScene GtsfScenePacked = GD.Load<PackedScene>("res://ui_runtime/gtsf_scene.tscn");

    private static readonly System.Collections.Generic.Dictionary<string, int> PhaseMap = new()
    {
        ["janken"] = 1, ["first_choice"] = 1, ["mulligan"] = 1, ["stand"] = 2, ["draw"] = 3, ["clock"] = 4,
        ["main"] = 5, ["climax"] = 6, ["attack_phase"] = 7, ["attack_declaration"] = 7, ["trigger"] = 7,
        ["attack"] = 7, ["counter"] = 7, ["icons"] = 7, ["trigger_choice"] = 7,
        ["damage"] = 7, ["battle"] = 7, ["encore"] = 7, ["encore_offer"] = 7, ["discard"] = 8, ["end"] = 8, ["finished"] = 8
    };

    private static readonly System.Collections.Generic.Dictionary<string, int> StepMap = new()
    {
        ["attack"] = 11, ["trigger"] = 12, ["icons"] = 12, ["trigger_choice"] = 12,
        ["counter"] = 13, ["damage"] = 14, ["battle"] = 15, ["encore"] = 16, ["encore_offer"] = 16
    };

    private static readonly (string zone, int msgId)[] ZoneOrder =
    {
        ("deck", 9), ("waiting", 11), ("level", 12), ("climax", 13), ("clock", 14), ("stock", 15), ("memory", 16)
    };

    private static readonly System.Collections.Generic.Dictionary<string, string> ActionText = new()
    {
        ["mulligan"] = "7/1", ["clock"] = "7/2", ["play"] = "2/1", ["swap"] = "2/3", ["climax"] = "7/9",
        ["discard"] = "7/14", ["level"] = "7/16", ["level_first"] = "7/30", ["refresh_first"] = "7/31",
        ["encore"] = "0/2", ["retire"] = "7/14", ["treasure_stock"] = "2/9", ["standby"] = "2/1",
        ["backup"] = "2/2", ["resonate"] = "16/17", ["ability"] = "2/4", ["ability_followup"] = "7/24",
        ["riki_hand"] = "2/8", ["riki_stock"] = "2/9", ["icon"] = "7/23", ["trigger_pool"] = "2/9", ["trigger_draw"] = "16/5",
        ["resolve_auto"] = "7/22", ["bond_target"] = "2/8", ["stock_climax"] = "2/9", ["backup_effect"] = "2/2"
    };

    private static readonly System.Collections.Generic.Dictionary<string, string> PassText = new()
    {
        ["clock"] = "0/3", ["main"] = "0/6", ["climax"] = "0/7", ["attack"] = "0/8", ["counter"] = "0/9"
    };

    // Exact verified UVs from fight_base_8888.png
    private Node2D _yourPhase, _theirPhase, _singleStep, _doubleStep, _powerPlate, _powerDiamond;
    private readonly Sprite2D[] _portraits = new Sprite2D[2];
    private static readonly Rect2[] HandSymbols = [new(929, 801, 101, 109), new(1850, 1289, 163, 151), new(1286, 1505, 100, 157)];
    private static readonly Rect2 UvZoneStrip = new(1720, 1434, 212, 102);
    private static readonly Rect2 UvPipYellow = new(2825, 403, 48, 50);
    private static readonly Rect2 UvPipGreen = new(2775, 403, 48, 50);
    private static readonly Rect2 UvPipRed = new(2725, 403, 48, 50);
    private static readonly Rect2 UvPipBlue = new(2675, 403, 48, 50);
    private static readonly Rect2 UvPipOff = new(2875, 403, 48, 50);
    private static readonly Rect2 UvPowerYellow = new(2564, 691, 126, 38);
    private static readonly Rect2 UvPowerGreen = new(3822, 953, 126, 38);
    private static readonly Rect2 UvPowerRed = new(3822, 1004, 126, 38);
    private static readonly Rect2 UvPowerBlue = new(3950, 953, 126, 38);
    private static readonly Rect2 UvSoulEmblem = new(82, 1, 27, 30);
    private static readonly Rect2 UvCheckBadge = new(3124, 1664, 72, 73);
    private static readonly Rect2 UvVsEmblem = new(2762, 1664, 96, 68);
    private static readonly Rect2 UvStarSilver = new(2860, 1664, 67, 67);
    private static readonly Rect2 UvStarGold = new(1792, 1538, 67, 67);

    // Bottom-right official action bar hitboxes (matching 5009060-1.jpg)
    public static readonly Rect2 GuideRect = new(760, 1015, 1160, 65);
    public static readonly Rect2 PassKey = new(785, 1015, 175, 65);
    public static readonly Rect2 ActionKey = new(965, 1015, 263, 65);
    public static readonly Rect2 DetailsKey = new(1228, 1015, 185, 65);
    public static readonly Rect2 OptionKey = new(1413, 1015, 184, 65);
    public static readonly Rect2 LogKey = new(1597, 1015, 150, 65);
    public static readonly Rect2 HandKey = new(1747, 1015, 173, 65);
    private bool _pointerCommands;
    private bool ShowCommandKeys => (_pointerCommands || _table.State.GetValueOrDefault("phase", "").AsString() != "attack" ||
        FocusedAction().GetValueOrDefault("kind", "").AsString() == "pass") &&
        _table.Options.Count > 0 && !_table.Effects.IsBlocking && _table.PendingConfirmation.Count == 0 &&
        PendingChoices.Count == 0 && !ShouldShowStructuredChoiceModal() && !IsOpeningPrompt;
    private bool IsOpeningPrompt => _table.State.GetValueOrDefault("phase", "").AsString() is "janken" or "first_choice";

    private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> UiStrings = new()
    {
        ["en"] = new()
        {
            ["details"] = "Details", ["option"] = "Option", ["log"] = "Log", ["confirm"] = "Confirm", ["pass"] = "Pass",
            ["yes"] = "Yes", ["no"] = "No", ["cancel"] = "Cancel", ["rock"] = "Rock", ["paper"] = "Paper", ["scissors"] = "Scissors",
            ["janken"] = "Rock-Paper-Scissors", ["first_pick"] = "Choose Turn Order", ["first"] = "Go First", ["second"] = "Go Second",
            ["mulligan_ok"] = "Confirm Mulligan", ["discard_ok"] = "Confirm Discard", ["discard_hint"] = "Select {0} card(s) to discard",
            ["pick_slot"] = "Select Stage Slot", ["pick_action"] = "Select Action", ["auto_order"] = "Select Ability / Effect",
            ["slot_0"] = "Front Left", ["slot_1"] = "Front Center", ["slot_2"] = "Front Right", ["slot_3"] = "Back Left", ["slot_4"] = "Back Right",
        },
        ["ja"] = new()
        {
            ["details"] = "詳細", ["option"] = "オプション", ["log"] = "ログ", ["confirm"] = "決定", ["pass"] = "パス",
            ["yes"] = "はい", ["no"] = "いいえ", ["cancel"] = "キャンセル", ["rock"] = "グー", ["paper"] = "パー", ["scissors"] = "チョキ",
            ["janken"] = "じゃんけん", ["first_pick"] = "先攻・後攻を選択", ["first"] = "先攻", ["second"] = "後攻",
            ["mulligan_ok"] = "引き直し決定", ["discard_ok"] = "手札を捨てる", ["discard_hint"] = "控え室に置くカードを{0}枚選択",
            ["pick_slot"] = "舞台の枠を選択", ["pick_action"] = "行動を選択", ["auto_order"] = "効果・処理を選択",
            ["slot_0"] = "前列左", ["slot_1"] = "前列中央", ["slot_2"] = "前列右", ["slot_3"] = "後列左", ["slot_4"] = "後列右",
        },
        ["zh-CN"] = new()
        {
            ["details"] = "详情", ["option"] = "选项", ["log"] = "日志", ["confirm"] = "确定", ["pass"] = "结束/跳过",
            ["yes"] = "是", ["no"] = "否", ["cancel"] = "取消", ["rock"] = "石头", ["paper"] = "布", ["scissors"] = "剪刀",
            ["janken"] = "猜拳决定先后攻", ["first_pick"] = "选择先攻或后攻", ["first"] = "先攻", ["second"] = "后攻",
            ["mulligan_ok"] = "确认换牌", ["discard_ok"] = "确认弃牌", ["discard_hint"] = "请选择 {0} 张手牌弃置至休息室",
            ["pick_slot"] = "请选择舞台位置", ["pick_action"] = "请选择行动", ["auto_order"] = "请选择要结算的能力 / 效果",
            ["slot_0"] = "前列左", ["slot_1"] = "前列中", ["slot_2"] = "前列右", ["slot_3"] = "后列左", ["slot_4"] = "后列右",
        },
        ["ko"] = new()
        {
            ["details"] = "상세", ["option"] = "옵션", ["log"] = "로그", ["confirm"] = "결정", ["pass"] = "패스",
            ["yes"] = "예", ["no"] = "아니오", ["cancel"] = "취소", ["rock"] = "바위", ["paper"] = "보", ["scissors"] = "가위",
            ["janken"] = "가위바위보", ["first_pick"] = "선공/후공 선택", ["first"] = "선공", ["second"] = "후공",
            ["mulligan_ok"] = "멀리건 결정", ["discard_ok"] = "버리기 결정", ["discard_hint"] = "버릴 카드 {0}장 선택",
            ["pick_slot"] = "무대 위치 선택", ["pick_action"] = "행동 선택", ["auto_order"] = "능력 / 효과 선택",
            ["slot_0"] = "앞열 좌", ["slot_1"] = "앞열 중", ["slot_2"] = "앞열 우", ["slot_3"] = "뒷열 좌", ["slot_4"] = "뒷열 우",
        },
        ["es"] = new()
        {
            ["details"] = "Detalles", ["option"] = "Opción", ["log"] = "Registro", ["confirm"] = "Confirmar", ["pass"] = "Pasar",
            ["yes"] = "Sí", ["no"] = "No", ["cancel"] = "Cancelar", ["rock"] = "Piedra", ["paper"] = "Papel", ["scissors"] = "Tijera",
            ["janken"] = "Piedra, Papel o Tijera", ["first_pick"] = "Elegir orden", ["first"] = "Primero", ["second"] = "Segundo",
            ["mulligan_ok"] = "Confirmar cambio", ["discard_ok"] = "Descartar", ["discard_hint"] = "Selecciona {0} carta(s) para descartar",
            ["pick_slot"] = "Elige casilla de escenario", ["pick_action"] = "Elige acción", ["auto_order"] = "Elige habilidad / efecto",
            ["slot_0"] = "Frente Izq.", ["slot_1"] = "Frente Centro", ["slot_2"] = "Frente Der.", ["slot_3"] = "Atrás Izq.", ["slot_4"] = "Atrás Der.",
        },
    };

    private static readonly string[] ColorOrder = { "yellow", "green", "red", "blue" };

    private FightScreen _table;
    public BattleText Lettering { get; } = new();
    public bool TutorialMode { get; set; }
    public int TutorialPhaseOverride { get; set; } = 5;
    internal string TutorialInstruction { get; set; } = "";
    internal bool TutorialTriggerVisible { get; set; }
    public bool HandOpen { get; set; }
    public GDictionary Inspected { get; private set; } = new();
    public int InspectIndex { get; private set; }
    public int ConfirmFocus { get; set; } = 0;

    // Structured Choice Modal (Attack Mode / Multi-Action Card / Ability Picker)
    public List<GDictionary> PendingChoices { get; } = new();
    private string PendingChoiceTitle => PendingChoices.Count > 0 && PendingChoices[0]["kind"].AsString() == "attack"
        ? Msg("12/11") : Loc("pick_action");
    public int ChoiceModalFocus
    {
        get;
        set
        {
            field = value;
            _table?.SyncAttackArrow();
            QueueRedraw();
        }
    }

    // Hand -> Stage intuitive slot placement mode
    public int PendingSlotPlayUid { get; set; }

    // SET-02 Mulligan & END-01 Batch Discard toggle state
    public HashSet<int> BatchSelectedUids { get; } = new();
    // Keep compatibility property name for existing callers/tests
    public HashSet<int> MulliganSelectedUids => BatchSelectedUids;

    // Smooth animation, spring hand cards, drag-to-play, targeting beam & click ripples
    private sealed class CardSpring
    {
        public Vector2 Pos;
        public float Width;
        public float Lift;
        public float Scale = 1f;
        public bool Initialized;
    }

    private sealed class ClickRipple
    {
        public Vector2 Pos;
        public Color Color;
        public float Elapsed;
        public float Duration = 0.28f;
    }

    private readonly System.Collections.Generic.Dictionary<int, CardSpring> _handSprings = new();
    private readonly List<ClickRipple> _ripples = new();
    private float _handBlend;
    private float _springBlend;
    private bool _handAnimating;
    private Transform3D _lastCameraPose;
    private float _lastCameraFov;
    private float _modalBlend = 1.0f;
    private float _pulseTime;
    private int _hoverHandUid;
    private int _hoverSlot = -1;
    private int _hoverBar = -1; // 0=Pass, 1=Action, 2=Details, 3=Option, 4=Log, 5=Hand
    private int _hoverModalCode = -999;
    private int _firstVisibleChoice;

    // Moving the pointer between visible rows must not move the choices under the cursor.
    private int VisibleChoiceStart(int index, int count, int visible)
    {
        if (index < _firstVisibleChoice) _firstVisibleChoice = index;
        if (index >= _firstVisibleChoice + visible) _firstVisibleChoice = index - visible + 1;
        return _firstVisibleChoice = Mathf.Clamp(_firstVisibleChoice, 0, Mathf.Max(0, count - visible));
    }

    internal void ClearModalHits()
    {
        _modalButtons.Clear();
        _hoverModalCode = -999;
    }
    private Vector2 _cursorPos = new(960, 540);
    private int _dragCandidateUid;
    private Vector2 _dragStartPos;
    private bool _isDragging;
    private GDictionary _pendingSingleHandAction;
    private bool _wasOpeningBlocking;

    public bool IsDraggingHandCard => _isDragging && _dragCandidateUid > 0;
    public bool HasPendingHandPress => _dragCandidateUid > 0 || _pendingSingleHandAction != null;

    private readonly List<(Rect2 rect, int uid)> _handHits = new();
    private readonly List<(Rect2 rect, int side, string zone, int slot)> _pileHits = new();
    private readonly List<(Rect2 rect, int index)> _inspectedRects = new();
    private readonly List<Rect2> _slotHits = new();
    private readonly List<Rect2> _opponentHits = new();
    private int _opponentFocus = -1;
    private readonly List<(Rect2 rect, int code)> _modalButtons = new();
    private readonly System.Collections.Generic.Dictionary<string, Texture2D> _images = new();
    private readonly System.Collections.Generic.Dictionary<int, Texture2D> _portraitTextures = new();
    private bool _portraitFramesBuilt;
    private Font _fontUi;
    private int _lastPhase = 1;

    public static int PhaseIdFor(string phase) => PhaseMap.TryGetValue(phase, out int p) ? p : 0;

    public void Configure(FightScreen ownerTable)
    {
        _table = ownerTable;
        Lettering.Configure(_table.LanguageCode);
        foreach (var k in new[] { "guide_cap", "guide_fill", "gamepad" })
            _images[k] = BattleText.LoadPng($"{Dir}{k}.png");
        _images["base"] = BattleText.LoadPng($"{Dir}fight_base_8888.png");
        _images["symbols"] = BattleText.LoadPng($"{Dir}fight_base_4444.png");
        _images["icons"] = BattleText.LoadPng($"{Dir}cardtxticon_base_8888.png");
        _images["focus"] = BattleText.LoadPng("res://screens/deck_select/assets/focus.png");
        _fontUi = OfficialFont.GetGothic(_table.LanguageCode);
        BuildPortraitFrames();
    }

    public void ResetTransientUi()
    {
        BatchSelectedUids.Clear();
        PendingChoices.Clear();
        PendingSlotPlayUid = 0;
        Inspected = new GDictionary();
        HandOpen = false;
        _handBlend = 0f;
        _modalBlend = 1f;
        _hoverHandUid = 0;
        _hoverSlot = _opponentFocus = -1;
        _pointerCommands = false;
        _hoverBar = -1;
        _batchFocusIndex = _firstVisibleChoice = 0;
        ClearModalHits();
        _handSprings.Clear();
        _ripples.Clear();
        _dragCandidateUid = 0;
        _isDragging = false;
        _pendingSingleHandAction = null;
        _wasOpeningBlocking = false;
    }

    public void SpawnClickRipple(Vector2 pos, Color color)
    {
        _ripples.Add(new ClickRipple { Pos = pos, Color = color, Elapsed = 0f });
        QueueRedraw();
    }

    public bool FinishHandDrag(Vector2 at)
    {
        int uid = _dragCandidateUid;
        bool wasDragging = _isDragging;
        var singleAction = _pendingSingleHandAction;
        _dragCandidateUid = 0;
        _isDragging = false;
        _pendingSingleHandAction = null;
        if (uid <= 0) return false;
        if (wasDragging)
        {
            PendingSlotPlayUid = 0;
            QueueRedraw();
            return TryDropHandCard(uid, at);
        }
        if (singleAction != null)
        {
            if (_table == null || _table.Effects.IsBlocking || _table.DetailsOverlay?.IsOpen() == true ||
                PendingChoices.Count > 0 || _table.PendingConfirmation.Count > 0 || ShouldShowStructuredChoiceModal() || IsOpeningPrompt)
                return false;
            // Execute single-action hand card on release only if pointer stayed on the pressed card.
            for (int i = _handHits.Count - 1; i >= 0; i--)
            {
                if (_handHits[i].uid == uid && _handHits[i].rect.HasPoint(at))
                {
                    _table.ChooseAction(singleAction);
                    return true;
                }
            }
            QueueRedraw();
        }
        return false;
    }

    public void CancelHandDrag()
    {
        if (_dragCandidateUid == 0 && PendingSlotPlayUid == 0 && _pendingSingleHandAction == null) return;
        _dragCandidateUid = 0;
        _isDragging = false;
        _pendingSingleHandAction = null;
        PendingSlotPlayUid = 0;
        QueueRedraw();
    }

    public bool TryDropHandCard(int uid, Vector2 at)
    {
        if (uid <= 0 || _table == null || _table.Effects.IsBlocking || _table.DetailsOverlay?.IsOpen() == true ||
            PendingChoices.Count > 0 || _table.PendingConfirmation.Count > 0 || ShouldShowStructuredChoiceModal() ||
            _table.State.GetValueOrDefault("phase", "").AsString() is "janken" or "first_choice" or "mulligan" or "discard") return false;
        if (_slotHits.Count < 5 && _table.Camera != null)
        {
            _slotHits.Clear();
            for (int slot = 0; slot < 5; slot++)
            {
                var pos = _table.Camera.UnprojectPosition(_table.World(0, FightScreen.Front[slot]));
                _slotHits.Add(new Rect2(pos - new Vector2(66, 75), new Vector2(132, 150)));
            }
        }

        // 1. Check stage slots for play
        for (int slot = 0; slot < _slotHits.Count; slot++)
        {
            if (!_slotHits[slot].HasPoint(at)) continue;
            foreach (var optV in _table.Options)
            {
                var opt = optV.AsGodotDictionary();
                if (opt.GetValueOrDefault("kind", "").AsString() == "play"
                    && opt.GetValueOrDefault("uid", 0).AsInt32() == uid
                    && opt.GetValueOrDefault("slot", -1).AsInt32() == slot)
                {
                    PendingSlotPlayUid = 0;
                    SpawnClickRipple(at, new Color("7ceeff"));
                    _table.ChooseAction(opt);
                    return true;
                }
            }
        }
        // 2. Dragging upward onto board triggers single-action clock / climax / event_play / backup!
        if (at.Y < 700f)
        {
            foreach (var optV in _table.Options)
            {
                var opt = optV.AsGodotDictionary();
                if (SelectedCard(opt) == uid && opt.GetValueOrDefault("kind", "").AsString() is "climax" or "clock" or "event_play" or "backup")
                {
                    SpawnClickRipple(at, new Color("ffdf6b"));
                    _table.ChooseAction(opt);
                    return true;
                }
            }
        }
        QueueRedraw();
        return false;
    }

    public void OnStateUpdated(string prevPhase, string nextPhase)
    {
        CancelHandDrag();
        PendingChoices.Clear();
        PendingSlotPlayUid = 0;
        ClearModalHits();
        _firstVisibleChoice = 0;
        _hoverSlot = _opponentFocus = -1;
        _batchFocusIndex = 0;
        var hand = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["hand"].AsGodotArray();
        if (prevPhase != nextPhase || !hand.Contains(_hoverHandUid)) _hoverHandUid = 0;
        foreach (int uid in new List<int>(_handSprings.Keys))
            if (!hand.Contains(uid)) _handSprings.Remove(uid);
        if (nextPhase is not ("mulligan" or "discard"))
            BatchSelectedUids.Clear();
        else if (prevPhase != nextPhase)
            BatchSelectedUids.Clear();

        if (prevPhase != nextPhase && (IsOpeningPrompt || ShouldShowStructuredChoiceModal())) NotifyModalOpened();
    }

    public void NotifyModalOpened()
    {
        CancelHandDrag();
        ClearModalHits();
        _modalBlend = 0f;
        QueueRedraw();
    }

    public void ClearPendingChoices()
    {
        PendingChoices.Clear();
        ClearModalHits();
        _table.SyncAttackArrow();
        QueueRedraw();
    }

    public int RequiredBatchDiscardCount()
    {
        if (_table == null || _table.State.GetValueOrDefault("phase", "").AsString() != "discard") return 0;
        foreach (var optV in _table.Options)
        {
            var opt = optV.AsGodotDictionary();
            if (opt.GetValueOrDefault("kind", "").AsString() == "discard")
                return opt.GetValueOrDefault("count", opt.GetValueOrDefault("max_count", 0)).AsInt32();
        }
        return 0;
    }

    private int _batchFocusIndex;

    public void MoveBatchFocus(int direction)
    {
        var hand = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["hand"].AsGodotArray();
        if (hand.Count == 0) return;
        int previous = hand.IndexOf(_hoverHandUid);
        _batchFocusIndex = Mathf.PosMod((previous >= 0 ? previous : _batchFocusIndex) + direction, hand.Count);
        _hoverHandUid = 0;
        _table.PlayUiCue("ui_select");
        QueueRedraw();
    }

    public void ToggleCurrentHandBatchCard()
    {
        var hand = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["hand"].AsGodotArray();
        if (hand.Count == 0) return;
        var uid = _hoverHandUid > 0 ? _hoverHandUid : hand[Mathf.Clamp(_batchFocusIndex, 0, hand.Count - 1)].AsInt32();
        if (hand.Contains(uid)) ToggleBatchUid(uid);
    }

    private void ToggleBatchUid(int uid)
    {
        string phase = _table.State.GetValueOrDefault("phase", "").AsString();
        if (BatchSelectedUids.Contains(uid))
        {
            BatchSelectedUids.Remove(uid);
            _table.PlayUiCue("ui_cancel");
        }
        else
        {
            if (phase == "discard")
            {
                int req = RequiredBatchDiscardCount();
                if (req > 0 && BatchSelectedUids.Count >= req)
                {
                    _table.PlayUiCue("ui_error");
                    return;
                }
            }
            BatchSelectedUids.Add(uid);
            _table.PlayUiCue("ui_select");
        }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_table == null || _table.State.Count == 0) return;
        float dt = (float)delta;
        // The board anchors follow camera motion even when both hands are empty.
        bool dirty = _lastCameraPose != _table.Camera.GlobalTransform || _lastCameraFov != _table.Camera.Fov;
        _lastCameraPose = _table.Camera.GlobalTransform;
        _lastCameraFov = _table.Camera.Fov;
        _springBlend = 1f - Mathf.Exp(-20f * dt);

        // Detect transition out of opening choreography so Janken modal pops in crisply with audio!
        bool blocking = _table.Effects != null && _table.Effects.IsBlocking;
        if (_wasOpeningBlocking && !blocking)
        {
            string phNow = _table.State.GetValueOrDefault("phase", "").AsString();
            if (phNow is "janken" or "first_choice")
            {
                NotifyModalOpened();
                _table.PlayUiCue("ui_window_open");
            }
            dirty = true;
        }
        _wasOpeningBlocking = blocking;

        string phase = _table.State.GetValueOrDefault("phase", "").AsString();
        bool localTurn = _table.State.GetValueOrDefault("actor", 1).AsInt32() == 0;
        bool wantExpanded = !TutorialMode && !blocking && PendingSlotPlayUid == 0 && !_isDragging
            && (HandOpen || (localTurn && phase is "mulligan" or "discard"));
        float targetBlend = wantExpanded ? 1f : 0f;
        if (Mathf.Abs(_handBlend - targetBlend) > 0.004f)
        {
            _handBlend = Mathf.MoveToward(_handBlend, targetBlend, dt * 7.2f);
            dirty = true;
        }
        else if (_handBlend != targetBlend)
        {
            _handBlend = targetBlend;
            dirty = true;
        }

        if (_modalBlend < 1f)
        {
            _modalBlend = Mathf.Min(1f, _modalBlend + dt * 7.5f);
            dirty = true;
        }

        _pulseTime += dt * 5.2f;
        if (PendingSlotPlayUid > 0 || _isDragging || _handAnimating)
            dirty = true;

        // Advance tactile click ripples
        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            _ripples[i].Elapsed += dt;
            if (_ripples[i].Elapsed >= _ripples[i].Duration) _ripples.RemoveAt(i);
            dirty = true;
        }

        if (dirty) QueueRedraw();
    }

    private void BuildPortraitFrames()
    {
        if (_portraitFramesBuilt) return;
        _portraitFramesBuilt = true;
        var layout = GtsfScenePacked.Instantiate<GtsfScene>();
        AddChild(layout);
        if (layout.LoadInterface(Dir + "fight.json", Dir) != Error.Ok)
            throw new InvalidOperationException("Cannot load fight layout");
        Node2D Mount(int id, int z)
        {
            var node = layout.MakeShape(id);
            node.ZIndex = z;
            layout.AddChild(node);
            return node;
        }
        _yourPhase = Mount(9, -3);
        _theirPhase = Mount(10, -3);
        _singleStep = Mount(11, -3);
        _doubleStep = Mount(12, -3);
        _powerPlate = Mount(302, -2);
        // Use the same backing and diamond as tracks 237 and 238 in the power comparison.
        _powerDiamond = Mount(307, -1);
        _powerPlate.Hide();
        _powerDiamond.Hide();
        for (int side = 0; side < 2; side++)
        {
            Mount(44 + side, -5).Modulate = new Color("151c32");
            Mount(40 + side * 2, -4);
            var crop = side == 0 ? new Rect2(360, 31, 403, 763) : new Rect2(333, -38, 426, 806);
            var portrait = new Sprite2D
            {
                Position = side == 0 ? new Vector2(10, 760) : new Vector2(1746, 10),
                Centered = false, RegionEnabled = true, RegionFilterClipEnabled = true,
                RegionRect = crop, Scale = new Vector2(164, 310) / crop.Size,
                ZIndex = -3
            };
            _portraits[side] = portrait;
            layout.AddChild(portrait);
            Mount(41 + side * 2, -2);
        }
    }

    private Texture2D PortraitTex(int side)
    {
        int cid = _table != null ? _table.CharacterIdFor(side) : (side == 0 ? 1 : 2);
        if (!_portraitTextures.TryGetValue(cid, out var tex))
        {
            string path = $"{ChrDir}vs_chr{cid:D3}_8888.png";
            if (!FileAccess.FileExists(path)) path = $"{ChrDir}vs_chr001_8888.png";
            tex = BattleText.LoadPng(path);
            _portraitTextures[cid] = tex;
        }
        return tex;
    }

    internal string Loc(string key)
    {
        string code = _table?.LanguageCode ?? "en";
        var map = UiStrings.TryGetValue(code, out var m) ? m : UiStrings["en"];
        return map.TryGetValue(key, out var val) ? val : key;
    }

    public string Msg(string key) => Lettering.GetText(key);

    public string ActionMessage(GDictionary a)
    {
        if (a == null || a.Count == 0) return "";
        if (a.GetValueOrDefault("actor", 1).AsInt32() == 1) return Msg("15/0");
        string kind = a.GetValueOrDefault("kind", "").AsString();
        if (kind == "attack")
        {
            string m = a.GetValueOrDefault("mode", "front").AsString();
            int id = m == "direct" ? 5 : (m == "side" ? 7 : 6);
            return Msg($"2/{id}");
        }
        if (kind == "pass")
        {
            string ph = _table.State.GetValueOrDefault("phase", "").AsString();
            return Msg(PassText.GetValueOrDefault(ph, "0/11"));
        }
        if (kind is "play" or "standby" && a.ContainsKey("slot"))
        {
            int sl = a["slot"].AsInt32();
            string target = kind == "standby" || PendingChoices.Count > 0 ? VisibleCardName(SelectedCard(a)) : Msg("2/1");
            return $"{target} ({Loc($"slot_{sl}")})";
        }
        if (kind == "icon") return $"{Msg("12/12")}  {CardDetails.TriggerLabel(a["value"].AsInt32(), Lettering.Locale)}";
        if (kind == "return_trigger") return $"{Msg("2/8")}  {VisibleCardName(SelectedCard(a))}";
        if (kind == "bond_cost") return $"{Msg("7/33")}  {VisibleCardName(SelectedCard(a))}";
        if (kind == "backup_effect" && a.TryGetValue("target_seat", out var seat))
            return $"{Msg(seat.AsInt32() == 0 ? "12/9" : "12/10")}  {Msg("14/9")}";
        if (kind == "swap" && a.ContainsKey("a") && a.ContainsKey("b"))
            return $"{Msg("2/3")} ({Loc($"slot_{a["a"].AsInt32()}")} ⇄ {Loc($"slot_{a["b"].AsInt32()}")})";
        if (kind == "take")
            return $"{Msg(a.GetValueOrDefault("zone", "").AsString() == "hand" ? "2/8" : "2/9")}  {VisibleCardName(SelectedCard(a))}";
        if (kind == "brainstorm_draw")
            return $"{Msg("16/5")}  {a.GetValueOrDefault("count", 0).AsInt32()}";
        if (kind == "event_play") return $"{Msg("2/2")}  {VisibleCardName(SelectedCard(a))}".TrimEnd();
        if (kind is "janken")
        {
            int h = a.GetValueOrDefault("hand", 0).AsInt32();
            return h == 0 ? Loc("rock") : (h == 1 ? Loc("paper") : Loc("scissors"));
        }
        if (kind is "first_choice")
            return a.GetValueOrDefault("first", 0).AsInt32() == 0 ? Loc("first") : Loc("second");
        if (kind is "decline_auto" or "decline_clock")
            return $"{Loc("no")}  {VisibleCardName(a.GetValueOrDefault("source_uid", 0).AsInt32())}".TrimEnd();
        if (kind is "ability" or "ability_followup" or "resolve_auto" or "backup_effect")
            return DescribeEffectChoice(a, kind);
        if (kind is "riki_hand" or "riki_stock" or "bond_target" or "stock_climax")
            return $"{Msg(ActionText[kind])}  {VisibleCardName(SelectedCard(a))}".TrimEnd();
        if (a.TryGetValue("label", out var lv) && !string.IsNullOrEmpty(lv.AsString()))
            return lv.AsString();

        string baseLbl = Msg(ActionText.GetValueOrDefault(kind, "7/23"));
        int uid = SelectedCard(a);
        if (uid > 0 && _table.State.TryGetValue("instances", out var iv) && iv.VariantType == Variant.Type.Dictionary && iv.AsGodotDictionary().ContainsKey(uid))
        {
            string cname = Lettering.GetCardName(iv.AsGodotDictionary()[uid].AsString());
            if (!string.IsNullOrEmpty(cname) && kind is "ability" or "ability_followup" or "encore" or "retire" or "level" or "backup" or "standby")
                return $"{baseLbl}: {cname}";
        }
        return baseLbl;
    }

    public int SelectedCard(GDictionary a)
    {
        if (a == null || a.Count == 0 || a.GetValueOrDefault("actor", 1).AsInt32() != 0) return 0;
        var instances = _table.State.GetValueOrDefault("instances", new GDictionary()).AsGodotDictionary();
        if (a.TryGetValue("uid", out var direct) && direct.AsInt32() > 0) return direct.AsInt32();
        if (a.GetValueOrDefault("kind", "").AsString() is "ability" or "ability_followup" or "resolve_auto" or "backup_effect")
        {
            int target = a.GetValueOrDefault("target_uid", 0).AsInt32();
            if (target > 0 && instances.ContainsKey(target)) return target;
            if (a.TryGetValue("targets", out var targets) && targets.VariantType == Variant.Type.Array)
                foreach (var v in targets.AsGodotArray())
                    if (v.AsInt32() > 0 && instances.ContainsKey(v.AsInt32())) return v.AsInt32();
        }
        return a.GetValueOrDefault("source_uid", 0).AsInt32();
    }

    public int CurrentFocusedUid()
    {
        if (_table == null || _table.State.Count == 0) return 0;
        if (Inspected.Count > 0)
        {
            var cards = InspectionCards();
            if (cards.Count > 0) return cards[Mathf.Clamp(InspectIndex, 0, cards.Count - 1)].AsInt32();
        }
        if (PendingSlotPlayUid > 0) return PendingSlotPlayUid;
        if (PendingChoices.Count > 0 || ShouldShowStructuredChoiceModal()) return SelectedCard(FocusedAction());
        if (_hoverHandUid > 0) return _hoverHandUid;
        if (_table.State["actor"].AsInt32() == 0 && _table.State["phase"].AsString() is "mulligan" or "discard")
        {
            var hand = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["hand"].AsGodotArray();
            if (hand.Count > 0) return hand[Mathf.Clamp(_batchFocusIndex, 0, hand.Count - 1)].AsInt32();
        }
        if (_opponentFocus >= 0)
            return _table.State["players"].AsGodotArray()[1].AsGodotDictionary()["stage"].AsGodotArray()[_opponentFocus].AsInt32();
        if (_hoverSlot >= 0 && _hoverSlot < 5)
        {
            int suid = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["stage"].AsGodotArray()[_hoverSlot].AsInt32();
            if (suid > 0) return suid;
        }
        if (_table.Options.Count > 0)
        {
            var a = _table.Options[Mathf.Clamp(_table.Choice, 0, _table.Options.Count - 1)].AsGodotDictionary();
            int uid = SelectedCard(a);
            if (uid > 0) return uid;
            if (a.GetValueOrDefault("kind", "").AsString() == "attack")
            {
                int slot = a.GetValueOrDefault("slot", -1).AsInt32();
                int actor = a.GetValueOrDefault("actor", 0).AsInt32();
                if (slot >= 0 && slot < 5)
                    return _table.State["players"].AsGodotArray()[actor].AsGodotDictionary()["stage"].AsGodotArray()[slot].AsInt32();
            }
        }
        var p0 = _table.State["players"].AsGodotArray()[0].AsGodotDictionary();
        foreach (var v in p0["stage"].AsGodotArray())
            if (v.AsInt32() > 0) return v.AsInt32();
        if (p0["hand"].VariantType == Variant.Type.Array && p0["hand"].AsGodotArray().Count > 0)
            return p0["hand"].AsGodotArray()[0].AsInt32();
        return 0;
    }

    public void HandleHover(Vector2 at)
    {
        _cursorPos = at;
        if (_table == null || _table.State.Count == 0 || TutorialMode || _table.Effects.IsBlocking) return;
        bool changed = false;
        bool showPointerCommands = at.Y >= 940f && at.X >= GuideRect.Position.X;
        if (_pointerCommands != showPointerCommands)
        {
            _pointerCommands = showPointerCommands;
            changed = true;
        }

        // Promote press on hand card to live click-and-drag once moved > 14px!
        if (_dragCandidateUid > 0 && !_isDragging && Input.IsMouseButtonPressed(MouseButton.Left))
        {
            if (at.DistanceTo(_dragStartPos) > 14f)
            {
                _isDragging = true;
                PendingSlotPlayUid = _dragCandidateUid;
                _table.PlayUiCue("card_move");
                changed = true;
            }
        }
        else if (_dragCandidateUid > 0 && !Input.IsMouseButtonPressed(MouseButton.Left))
        {
            if (_isDragging) CancelHandDrag();
            else _dragCandidateUid = 0;
        }

        // 1. Modal buttons hover
        if (_modalButtons.Count > 0)
        {
            int hitCode = -999;
            foreach (var (rect, code) in _modalButtons)
            {
                if (rect.HasPoint(at)) { hitCode = code; break; }
            }
            if (hitCode != _hoverModalCode)
            {
                _hoverModalCode = hitCode;
                if (hitCode != -999)
                {
                    if (hitCode == -200 && ConfirmFocus != 0) { ConfirmFocus = 0; _table.PlayUiCue("ui_select"); }
                    else if (hitCode == -201 && ConfirmFocus != 1) { ConfirmFocus = 1; _table.PlayUiCue("ui_select"); }
                    else if (PendingChoices.Count > 0)
                    {
                        int nf = hitCode == -300 ? PendingChoices.Count : hitCode;
                        if (nf >= 0 && nf <= PendingChoices.Count && ChoiceModalFocus != nf)
                        {
                            ChoiceModalFocus = nf;
                            _table.PlayUiCue("ui_select");
                        }
                    }
                    else if (hitCode >= 0 && hitCode < _table.Options.Count && _table.Choice != hitCode)
                    {
                        _table.Choice = hitCode;
                        _table.SyncAttackArrow();
                        _table.PlayUiCue("ui_select");
                    }
                }
                changed = true;
            }
        }

        // 2. Inspection cards hover
        if (Inspected.Count > 0)
        {
            foreach (var (rect, idx) in _inspectedRects)
            {
                if (rect.HasPoint(at) && InspectIndex != idx)
                {
                    InspectIndex = idx;
                    _table.PlayUiCue("ui_select");
                    changed = true;
                    break;
                }
            }
            if (changed) QueueRedraw();
            return;
        }

        if (PendingChoices.Count > 0 || _table.PendingConfirmation.Count > 0 || ShouldShowStructuredChoiceModal() || IsOpeningPrompt)
        {
            if (changed) QueueRedraw();
            return;
        }

        // 3. Hand cards hover (top-to-bottom hit order)
        int newHoverHand = 0;
        for (int i = _handHits.Count - 1; i >= 0; i--)
        {
            if (_handHits[i].rect.HasPoint(at))
            {
                newHoverHand = _handHits[i].uid;
                break;
            }
        }
        if (newHoverHand != _hoverHandUid)
        {
            _hoverHandUid = newHoverHand;
            if (newHoverHand > 0) _table.PlayUiCue("ui_select");
            changed = true;
        }

        // 4. Stage slots hover -> lift real 3D card + preview live 3D attack arrow!
        int newHoverSlot = -1;
        if (newHoverHand == 0 || _isDragging || PendingSlotPlayUid > 0)
        {
            for (int s = 0; s < _slotHits.Count; s++)
            {
                if (_slotHits[s].HasPoint(at)) { newHoverSlot = s; break; }
            }
        }
        int opponent = newHoverSlot < 0 && newHoverHand == 0 && !_isDragging && PendingSlotPlayUid == 0
            ? _opponentHits.FindIndex(rect => rect.HasPoint(at)) : -1;
        if (opponent != _opponentFocus)
        {
            _opponentFocus = opponent;
            changed = true;
        }
        if (newHoverSlot != _hoverSlot)
        {
            _hoverSlot = newHoverSlot;
            _table.SetHoveredStageSlot(newHoverSlot);
            if (newHoverSlot >= 0)
            {
                _table.PlayUiCue("ui_select");
                // Live Attack Arrow preview when hovering any standing front-row attacker!
                if (_table.State.GetValueOrDefault("phase", "").AsString() == "attack" && newHoverSlot <= 2)
                {
                    for (int i = 0; i < _table.Options.Count; i++)
                    {
                        var opt = _table.Options[i].AsGodotDictionary();
                        if (opt.GetValueOrDefault("kind", "").AsString() == "attack" && opt.GetValueOrDefault("slot", -1).AsInt32() == newHoverSlot)
                        {
                            _table.Choice = i;
                            _table.SyncAttackArrow();
                            break;
                        }
                    }
                }
            }
            changed = true;
        }

        // 5. Bottom action bar hover
        int newBar = PassKey.HasPoint(at) ? 0 : ActionKey.HasPoint(at) ? 1 : DetailsKey.HasPoint(at) ? 2 : OptionKey.HasPoint(at) ? 3 : LogKey.HasPoint(at) ? 4 : HandKey.HasPoint(at) ? 5 : -1;
        if (newBar != _hoverBar)
        {
            _hoverBar = newBar;
            if (newBar >= 0) _table.PlayUiCue("ui_select");
            changed = true;
        }

        if (changed) QueueRedraw();
    }

    private HashSet<string> ZoneColors(GDictionary p, GDictionary instances)
    {
        var found = new HashSet<string>();
        foreach (var zone in new[] { "level", "clock" })
        {
            if (!p.TryGetValue(zone, out var pv) || pv.VariantType != Variant.Type.Array) continue;
            foreach (var uidV in pv.AsGodotArray())
            {
                int uid = uidV.AsInt32();
                if (uid > 0 && instances.ContainsKey(uid))
                {
                    var def = _table.DisplayCard(instances[uid].AsInt32());
                    string cname = ColorNameFor(def.GetValueOrDefault("color", 0));
                    if (!string.IsNullOrEmpty(cname)) found.Add(cname);
                }
            }
        }
        return found;
    }

    private static string ColorNameFor(Variant raw)
    {
        int id = raw.VariantType is Variant.Type.Int or Variant.Type.Float ? raw.AsInt32() : 0;
        if (id == 1) return "red";
        if (id == 2) return "yellow";
        if (id == 3) return "blue";
        if (id == 4) return "green";
        string s = raw.AsString().ToLowerInvariant();
        return s is "red" or "yellow" or "blue" or "green" ? s : "";
    }

    private static Rect2 PowerBarUvFor(string colorName) => colorName switch
    {
        "yellow" => UvPowerYellow, "green" => UvPowerGreen, "red" => UvPowerRed, _ => UvPowerBlue
    };

    private static Rect2 PipUvFor(string colorName) => colorName switch
    {
        "yellow" => UvPipYellow, "green" => UvPipGreen, "red" => UvPipRed, "blue" => UvPipBlue, _ => UvPipOff
    };

    private int CountClimax(Variant pile, GDictionary instances)
    {
        if (pile.VariantType != Variant.Type.Array) return 0;
        int n = 0;
        foreach (var uidV in pile.AsGodotArray())
        {
            int uid = uidV.AsInt32();
            if (uid > 0 && instances.ContainsKey(uid))
            {
                int cardId = instances[uid].AsInt32();
                var def = _table.DisplayCard(cardId);
                if (def.GetValueOrDefault("kind", "").AsString() == "climax") n++;
            }
        }
        return n;
    }

    private bool ShouldShowStructuredChoiceModal()
    {
        if (TutorialMode || _table == null || _table.State.Count == 0 || _table.Options.Count == 0) return false;
        if (_table.State.GetValueOrDefault("actor", 1).AsInt32() != 0) return false;
        string phase = _table.State.GetValueOrDefault("phase", "").AsString();
        string interrupt = _table.State.GetValueOrDefault("interrupt", "").AsString();
        if (phase is "auto" or "ability_followup" or "trigger_choice" or "brainstorm_draw" or "icons" or "encore_offer" or
            "bond" or "bond_target" or "stock_climax" or "riki_hand" or "riki_stock" or "riki_offer" or "counter")
            return true;
        if (!string.IsNullOrEmpty(interrupt))
            return true;
        return false;
    }

    private void DrawPortraits(GDictionary s)
    {
        var baseTex = _images["base"];
        var players = s["players"].AsGodotArray();
        var instances = s["instances"].AsGodotDictionary();

        for (int side = 0; side < 2; side++)
        {
            var player = players[side].AsGodotDictionary();
            _portraits[side].Texture = PortraitTex(side);
            var level = _table.PileSize(player["level"]);
            var number = side == 0 ? new Rect2(10, 693, 60, 88) : new Rect2(1849, 319, 60, 88);
            OfficialFont.DrawInBox(this, _fontUi, number, level.ToString(), Colors.White);
            var colors = ZoneColors(player, instances);
            for (int i = 0; i < ColorOrder.Length; i++)
            {
                var pt = side == 0 ? new Vector2(16 + i * 29, 797 - i * 22) : new Vector2(1770 + i * 29, 303 - i * 22);
                var uv = colors.Contains(ColorOrder[i]) ? PipUvFor(ColorOrder[i]) : UvPipOff;
                DrawTextureRectRegion(baseTex, new Rect2(pt, new Vector2(42, 44)), uv, new Color(1, 1, 1, colors.Contains(ColorOrder[i]) ? 1f : 0.28f));
            }
        }
    }

    private void DrawVsPowerLive(GDictionary s, GDictionary a)
    {
        int attSlot = -1;
        string mode = "front";
        if (a != null && a.Count > 0 && a.GetValueOrDefault("kind", "").AsString() == "attack" && a.GetValueOrDefault("actor", 1).AsInt32() == 0)
        {
            attSlot = a.GetValueOrDefault("slot", -1).AsInt32();
            mode = a.GetValueOrDefault("mode", "front").AsString();
        }
        _powerPlate.Visible = _powerDiamond.Visible = attSlot is >= 0 and < 3 && mode == "front";
        if (!_powerPlate.Visible) return;

        var players = s["players"].AsGodotArray();
        var instances = s["instances"].AsGodotDictionary();
        int attUid = players[0].AsGodotDictionary()["stage"].AsGodotArray()[attSlot].AsInt32();
        int defUid = players[1].AsGodotDictionary()["stage"].AsGodotArray()[2 - attSlot].AsInt32();
        if (attUid == 0 || defUid == 0)
        {
            _powerPlate.Visible = _powerDiamond.Visible = false;
            return;
        }
        var stats = s.GetValueOrDefault("stage_stats", new GDictionary()).AsGodotDictionary();
        int Power(int uid) => EffectiveStat(stats, uid, "power", _table.DisplayCard(instances[uid].AsInt32()).GetValueOrDefault("power", 0).AsInt32());
        int attPow = Power(attUid), defPow = Power(defUid);

        var baseTex = _images["base"];
        if (baseTex != null)
        {
            DrawTextureRectRegion(baseTex, new Rect2(1461, 507, 96, 68), UvVsEmblem);
        }
        DrawPowerTotal(defPow, 503, defPow > attPow);
        DrawPowerTotal(attPow, 577, attPow > defPow);
    }

    private void DrawPowerTotal(int power, float centerY, bool winning)
    {
        string text = power.ToString();
        var style = winning ? NumStyle.GoldItalicLarge : NumStyle.SilverItalicLarge;
        const float height = 66f;
        float x = 1882 - OfficialFont.MeasureNumber(text, style, height);
        DrawTextureRectRegion(_images["base"], new Rect2(x - 63, centerY - 34, 67, 67), winning ? UvStarGold : UvStarSilver);
        OfficialFont.DrawNumber(this, new Vector2(x, centerY - height * 0.5f), text, style, height);
    }

    private static int EffectiveStat(GDictionary stats, int uid, string key, int fallback)
    {
        if (stats.TryGetValue(uid, out var sv) && sv.VariantType == Variant.Type.Dictionary)
            return sv.AsGodotDictionary().GetValueOrDefault(key, fallback).AsInt32();
        return fallback;
    }

    private HashSet<int> LegalPlaySlotsFor(int uid)
    {
        var slots = new HashSet<int>();
        if (uid <= 0) return slots;
        foreach (var optV in _table.Options)
        {
            var opt = optV.AsGodotDictionary();
            if (opt.GetValueOrDefault("kind", "").AsString() == "play" && opt.GetValueOrDefault("uid", 0).AsInt32() == uid && opt.ContainsKey("slot"))
                slots.Add(opt["slot"].AsInt32());
        }
        return slots;
    }

    public override void _Draw()
    {
        if (_table == null || _table.State.Count == 0) return;
        var s = _table.State;
        var a = FocusedAction();
        var stats = s.GetValueOrDefault("stage_stats", new GDictionary()).AsGodotDictionary();
        string phase = s.GetValueOrDefault("phase", "").AsString();
        if (PhaseMap.TryGetValue(phase, out int pm)) _lastPhase = pm;

        var baseTex = _images["base"];
        DrawPhase(s, phase, a);

        DrawPortraits(s);

        _slotHits.Clear();
        _opponentHits.Clear();
        _pileHits.Clear();
        var players = s["players"].AsGodotArray();
        var instances = s["instances"].AsGodotDictionary();
        var legalPlaySlots = PendingSlotPlayUid > 0 ? LegalPlaySlotsFor(PendingSlotPlayUid) : null;

        for (int side = 0; side < 2; side++)
        {
            var p = players[side].AsGodotDictionary();
            foreach (var (zone, msgId) in ZoneOrder)
                DrawZone(side, zone, msgId, p[zone], instances);

            var stage = p["stage"].AsGodotArray();
            var markersDict = p.GetValueOrDefault("markers", new GDictionary()).AsGodotDictionary();
            for (int slot = 0; slot < 5; slot++)
            {
                int uid = stage[slot].AsInt32();
                bool rested = uid > 0 && s.TryGetValue("poses", out var poses) && poses.AsGodotDictionary().GetValueOrDefault(uid, "").AsString() == "rest";
                var hit = ProjectArea(side, FightScreen.Front[slot], rested ? new Vector2(146, 104) : new Vector2(104, 146), 0.018f);
                var pos = hit.GetCenter();
                if (side == 0) _slotHits.Add(hit);
                else _opponentHits.Add(uid > 0 ? hit : default);

                // Pulsing cyan slot guide when choosing destination slot for a Hand card!
                if (side == 0 && legalPlaySlots != null && legalPlaySlots.Contains(slot))
                {
                    float pulse = 0.55f + 0.35f * Mathf.Sin(_pulseTime);
                    bool hoveredSlot = _hoverSlot == slot;
                    var fill = hoveredSlot ? new Color(0.28f, 0.86f, 1.0f, 0.42f) : new Color(0.18f, 0.72f, 1.0f, 0.20f * pulse);
                    DrawRect(hit.Grow(4), fill);
                    if (_images.TryGetValue("focus", out var fTex) && fTex != null)
                        DrawTextureRect(fTex, hit.Grow(hoveredSlot ? 12 : 8), false, new Color(0.65f, 0.96f, 1.0f, hoveredSlot ? 1f : pulse));
                }

                bool selected = (side == 0 && _hoverSlot == slot && PendingSlotPlayUid == 0) || (a.Count > 0 && a.GetValueOrDefault("actor", 1).AsInt32() == side && (
                    (a.GetValueOrDefault("kind", "").AsString() is "attack" or "play" or "standby" && slot == a.GetValueOrDefault("slot", -1).AsInt32())
                    || (a.ContainsKey("a") && (slot == a["a"].AsInt32() || slot == a["b"].AsInt32()))
                    || (uid != 0 && uid == a.GetValueOrDefault("source_uid", -1).AsInt32())
                ));
                selected |= side == 1 && _opponentFocus == slot;
                if (selected && !_table.Effects.IsBlocking && _images.TryGetValue("focus", out var focTex) && focTex != null)
                    DrawTextureRect(focTex, hit.Grow(9), false);

                if (uid > 0 && instances.ContainsKey(uid))
                {
                    var def = _table.DisplayCard(instances[uid].AsInt32());
                    if (def.Count > 0)
                    {
                        int baseLv = def.GetValueOrDefault("level", 0).AsInt32();
                        int effPow = EffectiveStat(stats, uid, "power", def.GetValueOrDefault("power", 0).AsInt32());
                        int effSoul = EffectiveStat(stats, uid, "soul", def.GetValueOrDefault("soul", 1).AsInt32());
                        int effLv = EffectiveStat(stats, uid, "level", baseLv);
                        string cname = ColorNameFor(def.GetValueOrDefault("color", 3));

                        float scale = side == 0 ? 1f : 0.82f;
                        var slotArea = rested ? ProjectArea(side, FightScreen.Front[slot], new Vector2(104, 146), 0.018f) : hit;
                        float barY = side == 0 ? slotArea.End.Y - 30f : slotArea.Position.Y - 2f;
                        float barX = side == 0 ? pos.X - 63f : pos.X - 59f;
                        var barRect = new Rect2(barX, barY, 126f * scale, 37f * scale);
                        DrawTextureRectRegion(baseTex, barRect, PowerBarUvFor(cname));
                        // Keep the small stage numerals white and condensed, including during a boost.
                        // The comparison plate and live detail view show the relative advantage.
                        DrawSetTransform(barRect.GetCenter(), 0f, new Vector2(0.78f, 1f) * scale);
                        OfficialFont.DrawInBox(this, _fontUi, new Rect2(-70, -16, 140, 31), effPow.ToString(), Colors.White);
                        DrawSetTransform(Vector2.Zero);
                        float soulX = side == 0 ? barRect.Position.X - 22f : barRect.End.X - 5f;
                        var soulAt = new Vector2(soulX, barY);
                        DrawTextureRectRegion(_images["icons"], new Rect2(soulAt, new Vector2(34f, 37f) * scale), UvSoulEmblem);
                        bool preview = side == 0 && !_table.Effects.IsBlocking && a.GetValueOrDefault("kind", "").AsString() == "attack" &&
                            a.GetValueOrDefault("uid", 0).AsInt32() == uid;
                        int soul = preview ? Mathf.Max(0, effSoul + a.GetValueOrDefault("soul_adjustment", 0).AsInt32()) : effSoul;
                        var soulStyle = soul < effSoul ? NumStyle.RedCompact : soul > effSoul ? NumStyle.GoldCompact : NumStyle.WhiteCompact;
                        OfficialFont.DrawNumber(this, soulAt + new Vector2(22, 13) * scale, soul.ToString(), soulStyle, 26f * scale);
                        var lvPos = soulAt + new Vector2(side == 0 ? 8 : 2, side == 0 ? -38 : 40) * scale;
                        if (effLv > 0)
                        {
                            var badge = new Rect2(lvPos, Vector2.One * 35f * scale);
                            var face = _table.TextureNamed(instances[uid].AsString());
                            if (face != null && effLv == baseLv)
                                DrawPrintedLevel(face, badge);
                            else
                                OfficialFont.DrawNumber(this, lvPos + new Vector2(0, 4) * scale, effLv.ToString(), effLv != baseLv ? NumStyle.BlueCompact : NumStyle.WhiteCompact, 26f * scale, HorizontalAlignment.Center, badge.Size.X);
                        }
                    }

                    if (markersDict.TryGetValue(uid, out var mv) && mv.VariantType == Variant.Type.Array && mv.AsGodotArray().Count > 0)
                    {
                        var markerHit = new Rect2(pos + new Vector2(27, 23), new Vector2(57, 39));
                        if (baseTex != null) DrawTextureRectRegion(baseTex, markerHit, UvZoneStrip);
                        OfficialFont.DrawNumber(this, markerHit.Position + new Vector2(8, 4), mv.AsGodotArray().Count.ToString(), NumStyle.WhiteOutlineMedium, 28f);
                        _pileHits.Add((markerHit, side, "marker", slot));
                    }
                }
            }

            if (!TutorialTriggerVisible && !_table.Effects.IsBlocking && p.TryGetValue("resolution", out var resV) && resV.VariantType == Variant.Type.Array && resV.AsGodotArray().Count > 0)
            {
                var resArr = resV.AsGodotArray();
                var resolved = new Rect2(22, 233 + side * 86, 400, 74);
                int ruid = resArr[resArr.Count - 1].AsInt32();
                DrawTextureRect(_table.TextureNamed(instances[ruid].AsString()), new Rect2(resolved.Position, new Vector2(53, 74)), false);
                Lettering.Paint(this, resolved.Position + new Vector2(61, 14), $"{Msg("14/17")}  {resArr.Count}", 28f, 310f);
                _pileHits.Add((resolved, side, "resolution", -1));
            }
        }

        _modalButtons.Clear();
        if (!TutorialMode)
        {
            if (_table.Effects.IsBlocking) _powerPlate.Visible = _powerDiamond.Visible = false;
            else DrawVsPowerLive(s, a);
            if (!_table.Effects.OpeningHandHidden) DrawHands(s, a);
            else _handHits.Clear();
            if (!_table.Effects.IsBlocking && s.TryGetValue("looked_cards", out var lcV) && lcV.VariantType == Variant.Type.Array && lcV.AsGodotArray().Count > 0)
            {
                var area = new Rect2(22, 400, 365, 75);
                Lettering.Paint(this, area.Position, $"{Msg("7/24")}  {lcV.AsGodotArray().Count}", 28f, 355f);
                _pileHits.Add((area, 0, "looked", -1));
            }
        }

        DrawGuide(a);

        // Live animated segmented Bezier targeting beam + drag ghost card!
        if (!TutorialMode && (PendingSlotPlayUid > 0 || _isDragging))
            DrawTargetingBeamAndGhost(instances);

        // Tactile expanding click ripples
        foreach (var rp in _ripples)
        {
            float t = Mathf.Clamp(rp.Elapsed / rp.Duration, 0f, 1f);
            float rad = Mathf.Lerp(10f, 54f, 1f - Mathf.Pow(1f - t, 3f));
            float al = (1f - t) * 0.85f;
            DrawArc(rp.Pos, rad, 0f, Mathf.Tau, 28, new Color(rp.Color.R, rp.Color.G, rp.Color.B, al), Mathf.Lerp(4.5f, 1.5f, t), true);
        }

        // Modals (ALL animated with smooth scale+alpha via OfficialWindow; gated behind opening choreography!)
        bool openingBusy = _table.Effects != null && _table.Effects.IsBlocking;
        if (openingBusy || TutorialMode) return;
        if (_table.PendingConfirmation.Count > 0) DrawConfirmationModal();
        else if (Inspected.Count > 0) DrawInspection();
        else if (PendingChoices.Count > 0) DrawPendingChoiceModal();
        else if (IsOpeningPrompt && s.GetValueOrDefault("actor", 1).AsInt32() == 0) DrawJankenModal(phase);
        else if (ShouldShowStructuredChoiceModal()) DrawStructuredOptionsModal(phase);
    }

    private void DrawTargetingBeamAndGhost(GDictionary instances)
    {
        int uid = _isDragging ? _dragCandidateUid : PendingSlotPlayUid;
        if (uid <= 0) return;
        Vector2 start = new(960, 920);
        foreach (var (r, huid) in _handHits)
            if (huid == uid) { start = r.GetCenter(); break; }
        Vector2 end = _cursorPos;
        Vector2 ctrl = (start + end) * 0.5f + new Vector2(0, -140f);
        const int segs = 14;
        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float inv = 1f - u;
            var pt = inv * inv * start + 2f * inv * u * ctrl + u * u * end;
            float pulse = 0.65f + 0.35f * Mathf.Sin(_pulseTime * 2.2f - i * 0.55f);
            float sz = Mathf.Lerp(7f, 14f, u);
            DrawCircle(pt, sz, new Color(0.24f, 0.86f, 1.0f, 0.52f * pulse));
            DrawCircle(pt, sz * 0.52f, new Color(0.88f, 0.98f, 1.0f, 0.90f * pulse));
        }
        // Translucent tilted ghost card following cursor during live drag
        if (_isDragging && instances.ContainsKey(uid))
        {
            var tex = _table.TextureNamed(instances[uid].AsString());
            if (tex != null)
            {
                float tilt = Mathf.Clamp((end.X - start.X) * 0.00045f, -0.22f, 0.22f);
                DrawSetTransform(end, tilt, Vector2.One);
                DrawTextureRect(tex, new Rect2(-76, -106, 152, 212), false, new Color(1, 1, 1, 0.88f));
                DrawSetTransform(Vector2.Zero);
            }
        }
    }

    private float ModalAlpha() => Mathf.Clamp(_modalBlend, 0f, 1f);
    private Rect2 AnimatedRect(Rect2 target)
    {
        float ease = 1f - Mathf.Pow(1f - ModalAlpha(), 3f);
        float sc = Mathf.Lerp(0.94f, 1.0f, ease);
        var sz = target.Size * sc;
        return new Rect2(target.GetCenter() - sz * 0.5f, sz);
    }

    private void DrawHands(GDictionary s, GDictionary a)
    {
        _handHits.Clear();
        var players = s["players"].AsGodotArray();
        var instances = s["instances"].AsGodotDictionary();
        string phase = s.GetValueOrDefault("phase", "").AsString();
        bool localTurn = s.GetValueOrDefault("actor", 1).AsInt32() == 0 && !_table.Effects.IsBlocking;
        bool isMulligan = phase == "mulligan" && localTurn;
        bool isDiscard = phase == "discard" && localTurn;
        var baseTex = _images["base"];
        float ease = 1f - Mathf.Pow(1f - _handBlend, 3f);

        // Precompute playable hand UIDs for luminous cyan-gold legal play rim
        var playableHand = new HashSet<int>();
        if (localTurn && !isMulligan && !isDiscard)
        {
            foreach (var ov in _table.Options)
            {
                int su = SelectedCard(ov.AsGodotDictionary());
                if (su > 0) playableHand.Add(su);
            }
        }

        _handAnimating = false;
        float dtLerp = _springBlend;
        for (int side = 0; side < 2; side++)
        {
            var pile = players[side].AsGodotDictionary()["hand"];
            int count = _table.PileSize(pile);
            float width = side == 0 ? Mathf.Lerp(143f, 196f, ease) : 111f;
            float compact = Mathf.Min(58f, 425f / Mathf.Max(1, count - 1));
            float expanded = Mathf.Min(177f, (1520f - width) / Mathf.Max(1, count - 1));
            float step = side == 0 ? Mathf.Lerp(compact, expanded, ease) : Mathf.Min(50f, 390f / Mathf.Max(1, count - 1));
            float center = side == 0 ? Mathf.Lerp(1588f, 960f, ease) : 1466f;
            float origin = center - (Mathf.Max(0, count - 1) * step + width) * 0.5f;
            float baseY = side == 0 ? Mathf.Lerp(962f, 720f, ease) : -97f;

            for (int i = 0; i < count; i++)
            {
                int uid = side == 0 ? pile.AsGodotArray()[i].AsInt32() : 0;
                bool toggled = (isMulligan || isDiscard) && BatchSelectedUids.Contains(uid);
                bool hovered = side == 0 && !_table.Effects.IsBlocking && _hoverHandUid == uid;
                bool playable = side == 0 && playableHand.Contains(uid);
                bool batchFocus = (isMulligan || isDiscard) && _hoverHandUid == 0 && i == _batchFocusIndex;
                bool focused = side == 0 && !_table.Effects.IsBlocking && (SelectedCard(a) == uid || PendingSlotPlayUid == uid || toggled || hovered || batchFocus);

                float tgtLift = hovered ? Mathf.Lerp(92f, 64f, ease) : (focused ? Mathf.Lerp(62f, 38f, ease) : (playable ? 12f : 0f));
                float tgtScale = hovered ? 1.12f : (PendingSlotPlayUid == uid ? 1.07f : 1.0f);
                var tgtPos = new Vector2(origin + step * i, baseY);

                Rect2 rect;
                if (side == 0 && uid > 0)
                {
                    if (!_handSprings.TryGetValue(uid, out var sp))
                    {
                        sp = new CardSpring { Pos = tgtPos, Width = width, Lift = tgtLift, Scale = tgtScale, Initialized = true };
                        _handSprings[uid] = sp;
                    }
                    sp.Pos = sp.Pos.Lerp(tgtPos, dtLerp);
                    sp.Width = Mathf.Lerp(sp.Width, width, dtLerp);
                    sp.Lift = Mathf.Lerp(sp.Lift, tgtLift, dtLerp);
                    sp.Scale = Mathf.Lerp(sp.Scale, tgtScale, dtLerp);
                    _handAnimating |= sp.Pos.DistanceSquaredTo(tgtPos) > 0.01f || Mathf.Abs(sp.Width - width) > 0.1f ||
                        Mathf.Abs(sp.Lift - tgtLift) > 0.1f || Mathf.Abs(sp.Scale - tgtScale) > 0.001f || (playable && !focused);
                    float w = sp.Width * sp.Scale;
                    float h = w * 1.397f;
                    rect = new Rect2(sp.Pos.X - (w - sp.Width) * 0.5f, sp.Pos.Y - sp.Lift - (h - sp.Width * 1.397f) * 0.5f, w, h);
                }
                else
                {
                    rect = new Rect2(tgtPos.X, tgtPos.Y, width, width * 1.397f);
                }

                // Luminous playable indicator halo on legal cards in current phase!
                if (playable && !focused)
                {
                    float glow = 0.45f + 0.30f * Mathf.Sin(_pulseTime + i * 0.6f);
                    DrawRect(rect.Grow(3), new Color(0.32f, 0.88f, 1.0f, 0.36f * glow));
                }

                DrawTextureRect(_table.TextureNamed(side == 0 ? instances[uid].AsString() : "sleeve"), rect, false, (_isDragging && _dragCandidateUid == uid) ? new Color(1, 1, 1, 0.42f) : Colors.White);
                if (focused && _images.TryGetValue("focus", out var ft) && ft != null)
                    DrawTextureRect(ft, rect.Grow(8), false, toggled ? new Color("ffdf6b") : (hovered ? new Color("9ceeff") : Colors.White));
                if (toggled && baseTex != null)
                    DrawTextureRectRegion(baseTex, new Rect2(rect.Position + new Vector2(rect.Size.X - 60, 8), new Vector2(54, 54)), UvCheckBadge);
                if (side == 0) _handHits.Add((rect, uid));
            }
        }

        // SET-02 Mulligan Confirm Bar
        if (isMulligan)
        {
            var btnRect = new Rect2(780, 610, 360, 68);
            string lbl = $"{Loc("mulligan_ok")} ({BatchSelectedUids.Count})";
            OfficialWindow.DrawButton(this, btnRect, lbl, _fontUi, true, 28);
            _modalButtons.Add((btnRect, -100));
        }
        // END-01 Batch Discard Confirm Bar (Fixes End-Phase >7 Hand Discard!)
        else if (isDiscard)
        {
            int req = RequiredBatchDiscardCount();
            bool ready = req > 0 && BatchSelectedUids.Count == req;
            if (_fontUi != null)
            {
                string hint = string.Format(Loc("discard_hint"), req);
                OfficialFont.DrawOutlinedText(this, _fontUi, new Vector2(560, 588), hint, HorizontalAlignment.Center, 800, 30, new Color("ffdf7e"), 2);
            }
            var btnRect = new Rect2(760, 608, 400, 68);
            string lbl = $"{Loc("discard_ok")} ({BatchSelectedUids.Count} / {req})";
            OfficialWindow.DrawButton(this, btnRect, lbl, _fontUi, ready, 28, ready ? 1.0f : 0.65f);
            _modalButtons.Add((btnRect, -101));
        }

        // The modal or reveal already supplies its own preview, with a different focus than the hand.
        if (_table.Effects.IsBlocking || Inspected.Count > 0 || PendingChoices.Count > 0 ||
            _table.PendingConfirmation.Count > 0 || ShouldShowStructuredChoiceModal()) return;
        int target = PendingSlotPlayUid > 0 ? PendingSlotPlayUid : (_hoverHandUid > 0 ? _hoverHandUid : SelectedCard(a));
        if (_hoverHandUid == 0 && a.GetValueOrDefault("kind", "").AsString() == "attack") target = 0;
        if (target > 0 && instances.ContainsKey(target))
        {
            string cardName = Lettering.GetCardName(instances[target].AsString());
            Lettering.Paint(this, new Vector2(48, 170), cardName, 29f, 430f);
            var p0 = players[0].AsGodotDictionary();
            bool inHand = p0["hand"].VariantType == Variant.Type.Array && p0["hand"].AsGodotArray().Contains(target);
            bool onStage = p0["stage"].AsGodotArray().Contains(target);
            if ((!inHand && !onStage) || _hoverHandUid == target || PendingSlotPlayUid == target)
                DrawTextureRect(_table.TextureNamed(instances[target].AsString()), new Rect2(35, 315, 224, 312), false);
        }
    }

    private GDictionary FindPassAction()
    {
        // A decline belongs to the focused automatic ability, even when several share the same source.
        var focused = FocusedAction();
        int token = focused.GetValueOrDefault("auto_token", -1).AsInt32();
        foreach (var optV in _table.Options)
        {
            var opt = optV.AsGodotDictionary();
            if (opt.GetValueOrDefault("actor", 1).AsInt32() != 0 || opt.GetValueOrDefault("auto_token", -1).AsInt32() != token) continue;
            string k = opt.GetValueOrDefault("kind", "").AsString();
            if (k is "pass" or "decline_auto" or "decline_clock") return opt;
            if (opt.TryGetValue("payload", out var pv) && pv.VariantType == Variant.Type.Dictionary &&
                (pv.AsGodotDictionary().GetValueOrDefault("stop", false).AsBool() || pv.AsGodotDictionary().GetValueOrDefault("skip", false).AsBool()))
                return opt;
        }
        return new GDictionary();
    }

    internal bool HandleChoiceCancel(bool gamepad)
    {
        bool modal = IsOpeningPrompt || ShouldShowStructuredChoiceModal();
        if (!modal && !(gamepad && ShowCommandKeys && !HandOpen)) return false;
        var pass = FindPassAction();
        if (pass.Count == 0) _table.PlayUiCue("ui_error");
        else _table.ChooseAction(pass);
        return true;
    }

    private void DrawGuide(GDictionary a)
    {
        if (TutorialMode)
        {
            var tutGuide = new Rect2(1418, 1015, 502, 65);
            DrawTextureRect(_images["guide_cap"], new Rect2(tutGuide.Position, new Vector2(106, 65)), false);
            DrawTextureRect(_images["guide_fill"], new Rect2(tutGuide.Position + new Vector2(105, 0), tutGuide.Size - new Vector2(105, 0)), false);
            DrawKey(1524, new Rect2(0, 52, 39, 40), Loc("confirm"), 130);
            DrawKey(1726, new Rect2(0, 92, 39, 40), Loc("option"), 134);
            return;
        }

        if (_table.Effects.OpeningHandHidden || IsOpeningPrompt || _table.State.GetValueOrDefault("winner", -2).AsInt32() != -2) return;
        bool showActions = ShowCommandKeys;
        var passAct = showActions ? FindPassAction() : new GDictionary();
        var barRect = passAct.Count > 0 ? GuideRect : showActions ? new Rect2(919, 1015, 1001, 65) : new Rect2(1130, 1015, 790, 65);
        DrawTextureRect(_images["guide_cap"], new Rect2(barRect.Position, new Vector2(106, 65)), false);
        DrawTextureRect(_images["guide_fill"], new Rect2(barRect.Position + new Vector2(105, 0), barRect.Size - new Vector2(105, 0)), false);

        // Subtle highlight glow on hovered bottom-bar key
        Rect2[] keyRects = { PassKey, ActionKey, DetailsKey, OptionKey, LogKey, HandKey };
        if (_hoverBar >= 0 && _hoverBar < keyRects.Length && (_hoverBar != 0 || passAct.Count > 0))
            DrawRect(keyRects[_hoverBar].Grow(-3), new Color(1f, 0.92f, 0.55f, 0.16f));

        foreach (float x in (System.ReadOnlySpan<float>)[1408, 1590, 1744])
            DrawLine(new Vector2(x - 30, 1073), new Vector2(x + 13, 1022), new Color("929398"), 1.4f, true);
        if (passAct.Count > 0)
        {
            DrawTextureRectRegion(_images["gamepad"], new Rect2(800, 1030, 35, 35), new Rect2(40, 52, 39, 40));
            if (_fontUi != null)
                DrawString(_fontUi, new Vector2(842, 1057), Loc("pass"), HorizontalAlignment.Left, 125, 26, _hoverBar == 0 ? Colors.White : new Color("ffdf7e"));
        }
        if (showActions && a.GetValueOrDefault("actor", 1).AsInt32() == 0)
            DrawKey(977, new Rect2(0, 52, 39, 40), ActionMessage(a), 189, _hoverBar == 1);
        DrawKey(1236, new Rect2(120, 52, 39, 40), Loc("details"), 110, _hoverBar == 2);
        DrawKey(1425, new Rect2(0, 92, 39, 40), Loc("option"), 111, _hoverBar == 3);
        DrawKey(1613, new Rect2(69, 169, 35, 40), Loc("log"), 75, _hoverBar == 4);
        DrawKey(1759, new Rect2(208, 169, 47, 38), Msg("14/10"), 100, _hoverBar == 5 || HandOpen);
    }

    private void DrawKey(float x, Rect2 icon, string label, int width, bool highlight = false)
    {
        DrawTextureRectRegion(_images["gamepad"], new Rect2(x, 1028, icon.Size.X, icon.Size.Y), icon);
        OfficialFont.DrawInBox(this, _fontUi, new Rect2(x + 55, 1032, width, 32), label,
            highlight ? new Color("ffdf7e") : Colors.White, HorizontalAlignment.Left);
    }

    private void DrawConfirmationModal()
    {
        float alpha = ModalAlpha();
        OfficialWindow.DrawBackdrop(this, 0.56f * alpha);
        var win = AnimatedRect(new Rect2(493, 280, 934, 534));
        OfficialWindow.DrawWindow(this, win, true, alpha);
        string question = ActionMessage(_table.PendingConfirmation);
        OfficialFont.DrawInBox(this, _fontUi, new Rect2(590, 462, 740, 36), question, new Color(OfficialWindow.InkDark, alpha));
        var yesRect = new Rect2(681, 648, 258, 68);
        var noRect = new Rect2(982, 648, 258, 68);
        OfficialWindow.DrawButton(this, yesRect, Loc("yes"), _fontUi, ConfirmFocus == 0, 30, alpha);
        OfficialWindow.DrawButton(this, noRect, Loc("no"), _fontUi, ConfirmFocus == 1, 30, alpha);
        _modalButtons.Add((yesRect, -200));
        _modalButtons.Add((noRect, -201));
    }

    private void DrawPendingChoiceModal()
    {
        float alpha = ModalAlpha();
        OfficialWindow.DrawBackdrop(this, 0.48f * alpha);
        int n = PendingChoices.Count;
        bool vertical = n > 3 || PendingChoices.Exists(option =>
            _fontUi.GetStringSize(ActionMessage(option), fontSize: 26).X > 208);
        float winH = vertical ? Mathf.Clamp(260f + n * 76f, 400f, 760f) : 400f;
        var win = AnimatedRect(new Rect2(520, (1080f - winH) * 0.5f, 880, winH));
        OfficialWindow.DrawWindow(this, win, true, alpha);
        Lettering.Heading.Draw(this, new Rect2(580, win.Position.Y + 80, 760, 26), PendingChoiceTitle,
            new Color(OfficialWindow.InkDark, alpha), true);

        if (!vertical)
        {
            float btnW = 240f;
            float gap = 30f;
            float startX = 960f - (n * btnW + (n - 1) * gap) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect2(startX + i * (btnW + gap), win.Position.Y + 178f, btnW, 68);
                OfficialWindow.DrawButton(this, r, ActionMessage(PendingChoices[i]), _fontUi, ChoiceModalFocus == i, 26, alpha);
                _modalButtons.Add((r, i));
            }
            var cancelRect = new Rect2(840, win.End.Y - 102f, 240, 56);
            OfficialWindow.DrawButton(this, cancelRect, Loc("cancel"), _fontUi, ChoiceModalFocus == n, 25, alpha);
            _modalButtons.Add((cancelRect, -300));
        }
        else
        {
            float y = win.Position.Y + 136f;
            int maxShow = Mathf.Min(n, 6);
            int start = VisibleChoiceStart(ChoiceModalFocus, n, maxShow);
            for (int i = 0; i < maxShow; i++)
            {
                int index = start + i;
                var r = new Rect2(640, y + i * 74f, 640, 62);
                OfficialWindow.DrawButton(this, r, ActionMessage(PendingChoices[index]), _fontUi, ChoiceModalFocus == index, 26, alpha);
                _modalButtons.Add((r, index));
            }
            if (n > maxShow)
                OfficialFont.DrawInBox(this, _fontUi, new Rect2(1090, win.End.Y - 74, 170, 26), $"{start + 1}–{start + maxShow} / {n}", OfficialWindow.InkDark);
            var cancelRect = new Rect2(840, win.End.Y - 88f, 240, 54);
            OfficialWindow.DrawButton(this, cancelRect, Loc("cancel"), _fontUi, ChoiceModalFocus == n, 24, alpha);
            _modalButtons.Add((cancelRect, -300));
        }
    }

    private void DrawStructuredOptionsModal(string phase)
    {
        float alpha = ModalAlpha();
        OfficialWindow.DrawBackdrop(this, 0.44f * alpha);
        int n = _table.Options.Count;
        int visible = Mathf.Min(n, 6);
        int start = VisibleChoiceStart(_table.Choice, n, visible);
        float winH = Mathf.Clamp(220f + visible * 74f, 470f, 700f);
        var win = AnimatedRect(new Rect2(440, (1080f - winH) * 0.5f, 1040, winH));
        OfficialWindow.DrawWindow(this, win, true, alpha);

        string header = phase switch
        {
            "trigger_choice" or "icons" => Msg("12/12"),
            "encore_offer" => Msg("12/16"),
            "brainstorm_draw" => Msg("16/5"),
            "counter" => Msg("12/21"),
            "bond" => Msg("7/33"),
            "bond_target" or "stock_climax" or "riki_hand" or "riki_stock" => Msg("7/24"),
            _ => Loc("auto_order")
        };
        header = _table.State.GetValueOrDefault("interrupt", "").AsString() switch
        {
            "level" => Msg("7/16"), "order" => Msg("7/29"), _ => header
        };
        Lettering.Heading.Draw(this, new Rect2(500, win.Position.Y + 70, 920, 26), header, new Color(OfficialWindow.InkDark, alpha), true);

        // Focused option card preview on left side of modal
        var focusedOpt = _table.Options[Mathf.Clamp(_table.Choice, 0, n - 1)].AsGodotDictionary();
        int focusedUid = SelectedCard(focusedOpt);
        var instances = _table.State.GetValueOrDefault("instances", new GDictionary()).AsGodotDictionary();
        bool hasPreview = focusedUid > 0 && instances.ContainsKey(focusedUid);
        if (hasPreview)
            DrawTextureRect(_table.TextureNamed(instances[focusedUid].AsString()), new Rect2(500, win.Position.Y + 130f, 190, 266), false, new Color(1, 1, 1, alpha));

        bool reservePreview = hasPreview;
        for (int i = 0; !reservePreview && i < visible; i++)
            reservePreview = instances.ContainsKey(SelectedCard(_table.Options[start + i].AsGodotDictionary()));
        float btnX = reservePreview ? 715f : 560f;
        float btnW = reservePreview ? 690f : 800f;
        float y = win.Position.Y + 126f + Mathf.Max(0, (266f - visible * 72f) / 2f);
        for (int i = 0; i < visible; i++)
        {
            int idx = start + i;
            var r = new Rect2(btnX, y + i * 72f, btnW, 60);
            string lbl = ActionMessage(_table.Options[idx].AsGodotDictionary());
            OfficialWindow.DrawButton(this, r, lbl, _fontUi, _table.Choice == idx, 25, alpha);
            _modalButtons.Add((r, idx));
        }
        if (n > visible && _fontUi != null)
            DrawString(_fontUi, new Vector2(btnX, win.End.Y - 46f), $"{_table.Choice + 1} / {n}", HorizontalAlignment.Center, btnW, 24, OfficialWindow.InkMuted);
    }

    private void DrawJankenModal(string phase)
    {
        float alpha = ModalAlpha();
        OfficialWindow.DrawBackdrop(this, 0.56f * alpha);
        var win = AnimatedRect(new Rect2(440, 240, 1040, 580));
        OfficialWindow.DrawWindow(this, win, true, alpha);

        var p0Tex = PortraitTex(0);
        if (p0Tex != null) DrawTextureRectRegion(p0Tex, new Rect2(495, 315, 165, 210), new Rect2(270, 30, 460, 585), new Color(1, 1, 1, alpha));
        var p1Tex = PortraitTex(1);
        if (p1Tex != null) DrawTextureRectRegion(p1Tex, new Rect2(1260, 315, 165, 210), new Rect2(270, 30, 460, 585), new Color(1, 1, 1, alpha));

        if (_images["base"] != null)
            DrawTextureRectRegion(_images["base"], new Rect2(912, 435, 96, 68), UvVsEmblem, new Color(1, 1, 1, alpha));

        if (_fontUi != null)
        {
            string title = phase == "first_choice" ? Loc("first_pick") : Loc("janken");
            Lettering.Heading.Draw(this, new Rect2(650, 351, 620, 28), title, new Color(OfficialWindow.InkDark, alpha), true);
        }
        int n = _table.Options.Count;
        float btnW = n == 3 ? 250f : 290f;
        float gap = 36f;
        float startX = 960f - (n * btnW + Mathf.Max(0, n - 1) * gap) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            var opt = _table.Options[i].AsGodotDictionary();
            bool focus = _table.Choice == i;
            var r = new Rect2(startX + i * (btnW + gap), 618, btnW, 76);
            if (phase == "janken" && opt.GetValueOrDefault("hand", -1).AsInt32() is >= 0 and < 3)
            {
                var symbol = HandSymbols[opt["hand"].AsInt32()];
                var frame = focus ? new Rect2(2312, 1080, 276, 363) : new Rect2(1265, 1664, 288, 362);
                var frameBox = new Rect2(r.GetCenter().X - 76, 518 + (focus ? -12 : 0), 152, 194);
                DrawTextureRectRegion(_images["base"], frameBox, frame, new Color(1, 1, 1, alpha));
                float k = 83f / Mathf.Max(symbol.Size.X, symbol.Size.Y);
                DrawTextureRectRegion(_images["symbols"], new Rect2(frameBox.GetCenter() - symbol.Size * (k / 2f), symbol.Size * k), symbol,
                    new Color(focus ? new Color("135b8a") : OfficialWindow.InkDark, alpha));
                r.Position = new Vector2(r.Position.X, 696);
                OfficialWindow.DrawButton(this, r, ActionMessage(opt), _fontUi, focus, 30, alpha);
                r = r.Merge(frameBox);
            }
            else OfficialWindow.DrawButton(this, r, ActionMessage(opt), _fontUi, focus, 30, alpha);
            _modalButtons.Add((r, i));
        }
    }

    public GArray InspectionCards()
    {
        if (Inspected.Count == 0) return new GArray();
        var p = _table.State["players"].AsGodotArray()[Inspected["side"].AsInt32()].AsGodotDictionary();
        string zone = Inspected["zone"].AsString();
        if (zone == "looked") return _table.State.GetValueOrDefault("looked_cards", new GArray()).AsGodotArray();
        if (zone == "marker")
        {
            int uid = p["stage"].AsGodotArray()[Inspected["slot"].AsInt32()].AsInt32();
            return p["markers"].AsGodotDictionary().GetValueOrDefault(uid, new GArray()).AsGodotArray();
        }
        return p.TryGetValue(zone, out var pv) && pv.VariantType == Variant.Type.Array ? pv.AsGodotArray() : new GArray();
    }

    private void DrawInspection()
    {
        var cards = InspectionCards();
        _inspectedRects.Clear();
        if (cards.Count == 0) return;
        InspectIndex = Mathf.Clamp(InspectIndex, 0, cards.Count - 1);

        float alpha = ModalAlpha();
        OfficialWindow.DrawBackdrop(this, 0.62f * alpha);
        var win = AnimatedRect(new Rect2(244, 178, 1432, 678));
        OfficialWindow.DrawWindow(this, win, true, alpha);
        var instances = _table.State["instances"].AsGodotDictionary();

        int page = (InspectIndex / 7) * 7;
        int count = Mathf.Min(7, cards.Count - page);
        for (int i = 0; i < count; i++)
        {
            int index = page + i;
            int uid = cards[index].AsInt32();
            var dst = new Rect2(960 - count * 91 + i * 182, 305, 167, 234);
            if (index == InspectIndex) dst.Position = new Vector2(dst.Position.X, dst.Position.Y - 12f);
            string key = uid > 0 && instances.ContainsKey(uid) ? instances[uid].AsString() : "sleeve";
            DrawTextureRect(_table.TextureNamed(key), dst, false, new Color(1, 1, 1, alpha));
            if (index == InspectIndex && _images.TryGetValue("focus", out var ft) && ft != null)
                DrawTextureRect(ft, dst.Grow(11), false, new Color(1, 1, 1, alpha));
            _inspectedRects.Add((dst, index));
        }

        if (cards.Count > 7)
        {
            var prevBtn = new Rect2(290, 700, 120, 54);
            var nextBtn = new Rect2(1510, 700, 120, 54);
            OfficialWindow.DrawButton(this, prevBtn, "<", _fontUi, _hoverModalCode == -401, 28, alpha);
            OfficialWindow.DrawButton(this, nextBtn, ">", _fontUi, _hoverModalCode == -402, 28, alpha);
            _modalButtons.Add((prevBtn, -401));
            _modalButtons.Add((nextBtn, -402));
        }

        int chosen = cards[InspectIndex].AsInt32();
        if (chosen > 0 && instances.ContainsKey(chosen) && _fontUi != null)
        {
            string cname = Lettering.GetCardName(instances[chosen].AsString());
            OfficialFont.DrawInBox(this, _fontUi, new Rect2(360, 616, 1200, 34), cname, OfficialWindow.InkDark);
        }
        if (_fontUi != null)
            DrawString(_fontUi, new Vector2(860, 735), $"{InspectIndex + 1} / {cards.Count}", HorizontalAlignment.Center, 200, 28, OfficialWindow.InkMuted);
    }

    public bool TryInspect(Vector2 at)
    {
        if (Inspected.Count > 0)
        {
            foreach (var (rect, code) in _modalButtons)
            {
                if (!rect.HasPoint(at)) continue;
                if (code == -401) { InspectMove(-7); return true; }
                if (code == -402) { InspectMove(7); return true; }
            }
            foreach (var (rect, idx) in _inspectedRects)
            {
                if (rect.HasPoint(at))
                {
                    InspectIndex = idx;
                    QueueRedraw();
                    ChooseInspected();
                    return true;
                }
            }
            CloseInspection();
            return true;
        }
        if (PendingChoices.Count > 0 || IsOpeningPrompt) return false;
        bool inChoice = ShouldShowStructuredChoiceModal();
        if (inChoice && new Rect2(440, 190, 1040, 700).HasPoint(at)) return false;
        // Marker counters overlap their host card and take precedence inside the small counter rectangle.
        bool markerHit = _pileHits.Exists(hit => hit.zone == "marker" && hit.rect.HasPoint(at));
        for (int side = 0; side < 2 && !inChoice && !markerHit; side++)
        {
            int idx = (side == 0 ? _slotHits : _opponentHits).FindIndex(area => area.HasPoint(at));
            if (idx < 0) continue;
            int uid = _table.State["players"].AsGodotArray()[side].AsGodotDictionary()["stage"].AsGodotArray()[idx].AsInt32();
            if (uid <= 0) continue;
            _table.OpenVisibleDetails(uid);
            return true;
        }
        foreach (var (rect, side, zone, slot) in _pileHits)
        {
            if (rect.HasPoint(at))
            {
                Inspected = new GDictionary { ["side"] = side, ["zone"] = zone, ["slot"] = slot };
                InspectIndex = 0;
                if (InspectionCards().Count == 0) Inspected = new GDictionary();
                else
                {
                    NotifyModalOpened();
                    _table.PlayUiCue("ui_window_open");
                }
                QueueRedraw();
                return Inspected.Count > 0;
            }
        }
        return false;
    }

    public void InspectMove(int delta)
    {
        var cards = InspectionCards();
        if (cards.Count == 0) return;
        if (Mathf.Abs(delta) == 7)
        {
            int page = Mathf.PosMod(InspectIndex / 7 + delta / 7, (cards.Count + 6) / 7);
            InspectIndex = Mathf.Min(page * 7 + InspectIndex % 7, cards.Count - 1);
        }
        else InspectIndex = Mathf.PosMod(InspectIndex + delta, cards.Count);
        _table.PlayUiCue("ui_select");
        QueueRedraw();
    }

    public void CloseInspection()
    {
        if (Inspected.Count > 0) _table.PlayUiCue("ui_cancel");
        Inspected = new GDictionary();
        _inspectedRects.Clear();
        ClearModalHits();
        QueueRedraw();
    }

    public void ChooseInspected()
    {
        var cards = InspectionCards();
        if (cards.Count == 0) return;
        int uid = cards[Mathf.Clamp(InspectIndex, 0, cards.Count - 1)].AsInt32();
        if (uid <= 0) return;
        var matches = new List<GDictionary>();
        foreach (var offered in _table.Options)
        {
            var action = offered.AsGodotDictionary();
            if (SelectedCard(action) == uid) matches.Add(action);
        }
        if (matches.Count == 0) return;
        if (matches.Count > 1)
        {
            // The same card may have multiple destinations, costs or Standby slots.
            Inspected = new GDictionary();
            OpenPendingChoices(matches);
            return;
        }
        _table.ChooseAction(matches[0]);
        var remaining = InspectionCards();
        bool stillChoosing = false;
        foreach (var offered in _table.Options)
        {
            int next = SelectedCard(offered.AsGodotDictionary());
            if (next > 0 && remaining.Contains(next)) { stillChoosing = true; break; }
        }
        if (!stillChoosing) Inspected = new GDictionary();
        else InspectIndex = Mathf.Clamp(InspectIndex, 0, remaining.Count - 1);
        QueueRedraw();
    }

    public void ToggleHand()
    {
        HandOpen = !HandOpen;
        CancelHandDrag();
        _table.EmitBattleCue(HandOpen ? "hand_in" : "hand_out");
        QueueRedraw();
    }

    public void Click(Vector2 at)
    {
        SpawnClickRipple(at, new Color("8ceeff"));
        // Modal buttons take top priority
        foreach (var (rect, code) in _modalButtons)
        {
            if (!rect.HasPoint(at)) continue;
            if (code == -100) { _table.SubmitMulliganSelection(); return; }
            if (code == -101) { _table.SubmitBatchDiscard(); return; }
            if (code == -200) { ConfirmFocus = 0; _table.ChooseAction(_table.PendingConfirmation); return; }
            if (code == -201) { _table.CancelPendingConfirmation(); return; }
            if (code == -300) { ClearPendingChoices(); _table.PlayUiCue("ui_cancel"); return; }
            if (PendingChoices.Count > 0 && code >= 0 && code < PendingChoices.Count)
            {
                var chosen = PendingChoices[code];
                ClearPendingChoices();
                _table.ChooseAction(chosen);
                return;
            }
            if (code >= 0 && code < _table.Options.Count)
            {
                _table.Choice = code;
                _table.ChooseAction(_table.Options[code].AsGodotDictionary());
                return;
            }
        }

        if (PendingChoices.Count > 0 || ShouldShowStructuredChoiceModal() || _table.PendingConfirmation.Count > 0 || IsOpeningPrompt)
            return;

        if (ShowCommandKeys && PassKey.HasPoint(at))
        {
            var passAct = FindPassAction();
            if (passAct.Count > 0) { _table.ChooseAction(passAct); return; }
        }
        if (ShowCommandKeys && ActionKey.HasPoint(at))
        {
            string ph = _table.State.GetValueOrDefault("phase", "").AsString();
            if (ph == "mulligan") _table.SubmitMulliganSelection();
            else if (ph == "discard") _table.SubmitBatchDiscard();
            else _table.ChooseAction(_table.Options[_table.Choice].AsGodotDictionary());
            return;
        }

        string phase = _table.State.GetValueOrDefault("phase", "").AsString();
        bool localTurn = _table.State.GetValueOrDefault("actor", 1).AsInt32() == 0;
        if ((phase == "mulligan" || phase == "discard") && localTurn)
        {
            for (int i = _handHits.Count - 1; i >= 0; i--)
            {
                if (_handHits[i].rect.HasPoint(at))
                {
                    ToggleBatchUid(_handHits[i].uid);
                    return;
                }
            }
            return;
        }

        // If awaiting destination slot for a Hand card play, check stage slot click first!
        if (PendingSlotPlayUid > 0)
        {
            for (int slot = 0; slot < _slotHits.Count; slot++)
            {
                if (!_slotHits[slot].HasPoint(at)) continue;
                foreach (var optV in _table.Options)
                {
                    var opt = optV.AsGodotDictionary();
                    if (opt.GetValueOrDefault("kind", "").AsString() == "play"
                        && opt.GetValueOrDefault("uid", 0).AsInt32() == PendingSlotPlayUid
                        && opt.GetValueOrDefault("slot", -1).AsInt32() == slot)
                    {
                        PendingSlotPlayUid = 0;
                        _table.ChooseAction(opt);
                        return;
                    }
                }
            }
            // Clicking outside valid slots cancels slot pick (or picks another hand card below)
            PendingSlotPlayUid = 0;
            QueueRedraw();
        }

        // Hand card click -> intuitive single-action execute, multi-slot highlight (+ drag arm), or choice popup
        for (int i = _handHits.Count - 1; i >= 0; i--)
        {
            if (!_handHits[i].rect.HasPoint(at)) continue;
            int uid = _handHits[i].uid;
            _dragCandidateUid = uid;
            _dragStartPos = at;
            var matches = new List<GDictionary>();
            bool allPlaySlots = true;
            foreach (var optV in _table.Options)
            {
                var opt = optV.AsGodotDictionary();
                if (SelectedCard(opt) != uid) continue;
                matches.Add(opt);
                if (opt.GetValueOrDefault("kind", "").AsString() != "play") allPlaySlots = false;
            }
            if (matches.Count == 0) { _dragCandidateUid = 0; _pendingSingleHandAction = null; _table.PlayUiCue("ui_error"); return; }
            if (matches.Count == 1)
            {
                _pendingSingleHandAction = matches[0];
                for (int index = 0; index < _table.Options.Count; index++)
                {
                    if (SelectedCard(_table.Options[index].AsGodotDictionary()) == uid)
                    {
                        _table.Choice = index;
                        break;
                    }
                }
                QueueRedraw();
                return;
            }
            if (allPlaySlots)
            {
                PendingSlotPlayUid = uid;
                // Keyboard confirmation after a mouse pick must play this card, never an unrelated pass.
                for (int index = 0; index < _table.Options.Count; index++)
                {
                    var candidate = _table.Options[index].AsGodotDictionary();
                    if (candidate.GetValueOrDefault("kind", "").AsString() != "play" || SelectedCard(candidate) != uid) continue;
                    _table.Choice = index;
                    if (candidate.GetValueOrDefault("replaces_uid", 0).AsInt32() == 0) break;
                }
                _table.PlayUiCue("ui_select");
                QueueRedraw();
                return;
            }
            _dragCandidateUid = 0;
            OpenPendingChoices(matches);
            return;
        }

        int opponent = _opponentHits.FindIndex(rect => rect.HasPoint(at));
        if (opponent >= 0)
        {
            int uid = _table.State["players"].AsGodotArray()[1].AsGodotDictionary()["stage"].AsGodotArray()[opponent].AsInt32();
            var targets = new List<GDictionary>();
            foreach (var option in _table.Options)
            {
                var action = option.AsGodotDictionary();
                if (uid > 0 && action.GetValueOrDefault("target_uid", 0).AsInt32() == uid) targets.Add(action);
            }
            if (targets.Count > 0) OpenPendingChoices(targets);
            else _table.OpenVisibleDetails(uid);
            return;
        }

        // Stage slot click -> Attack Mode popup, single execute, or multi-action popup
        for (int slot = 0; slot < _slotHits.Count; slot++)
        {
            if (!_slotHits[slot].HasPoint(at)) continue;
            var attackModes = new List<GDictionary>();
            var slotActions = new List<GDictionary>();
            int stageUid = _table.State["players"].AsGodotArray()[0].AsGodotDictionary()["stage"].AsGodotArray()[slot].AsInt32();
            foreach (var optV in _table.Options)
            {
                var opt = optV.AsGodotDictionary();
                string k = opt.GetValueOrDefault("kind", "").AsString();
                if (k == "attack" && opt.GetValueOrDefault("slot", -1).AsInt32() == slot)
                    attackModes.Add(opt);
                if ((k is "standby" or "attack" or "play" && opt.GetValueOrDefault("slot", -1).AsInt32() == slot)
                    || (stageUid > 0 && opt.GetValueOrDefault("source_uid", 0).AsInt32() == stageUid)
                    || (k == "swap" && stageUid > 0 && (opt["a"].AsInt32() == slot || opt["b"].AsInt32() == slot)))
                    slotActions.Add(opt);
            }
            if (attackModes.Count > 1)
            {
                OpenPendingChoices(attackModes);
                return;
            }
            if (attackModes.Count == 1)
            {
                _table.ChooseAction(attackModes[0]);
                return;
            }
            if (slotActions.Count == 1)
            {
                _table.ChooseAction(slotActions[0]);
                return;
            }
            if (slotActions.Count > 1)
            {
                OpenPendingChoices(slotActions);
                return;
            }
            return;
        }
    }

    private void OpenPendingChoices(List<GDictionary> choices)
    {
        PendingChoices.Clear();
        PendingChoices.AddRange(choices);
        _firstVisibleChoice = 0;
        ChoiceModalFocus = 0;
        NotifyModalOpened();
        _table.PlayUiCue("ui_window_open");
        QueueRedraw();
    }
}
