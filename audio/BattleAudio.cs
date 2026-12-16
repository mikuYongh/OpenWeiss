using Godot;
using GDictionary = Godot.Collections.Dictionary;
using EffectsMap = System.Collections.Generic.Dictionary<string, string>;
using MusicMap = System.Collections.Generic.Dictionary<string, Godot.Vector2I>;

namespace WsoGodot.Audio;

public partial class BattleAudio : Node
{
    private static readonly EffectsMap Effects = new()
    {
        ["play"] = "ONSTAGE_NORMAL",
        ["play_kira"] = "ONSTAGE_KIRA",
        ["event_play"] = "EVENT_USE",
        ["climax_use"] = "CXCARD_USE",
        ["climax_play"] = "CXCARD_PUT",
        ["rest"] = "REST",
        ["trigger"] = "TRIGGER_STEP",
        ["trigger_cutin"] = "TRIGGER_STEP_CUTIN",
        ["damage_reveal"] = "DAMAGE_STEP",
        ["damage_cancelled"] = "DAMAGE_CANCEL_CUTIN",
        ["level_up"] = "LEVELUP_CUTIN",
        ["clock_levelup"] = "CLOCK_LEVELUP",
        ["refresh"] = "REFRESH_CUTIN",
        ["cx_combo"] = "CXCOMBO",
        ["phase_cutin"] = "PHASE_CUTIN",
        ["battle_step_cutin"] = "BATTLE_STEP_CUTIN",
        ["start_cutin"] = "START_CUTIN",
        ["first_or_second"] = "FIRST_OR_SECOND",
        ["first_or_second_shuffle"] = "FIRST_OR_SECOND_SHUFFLE",
        ["draw"] = "DRAW_NORMAL",
        ["draw_kira"] = "DRAW_KIRA",
        ["draw_opponent"] = "DRAW_OPPORNENT",
        ["card_move"] = "CARD_MOVE",
        ["card_open"] = "CARD_OPEN",
        ["clock_put"] = "CLOCK_PUT",
        ["clock_put_lastone"] = "CLOCK_PUT_LASTONE",
        ["damage_lastone"] = "DAMAGE_STEP_LASTONE",
        ["power_up"] = "POWERUP_NORMAL",
        ["power_up_counter"] = "POWERUP_COUNTER",
        ["power_down"] = "POWERDOWN",
        ["soul_up"] = "SOULUP",
        ["soul_down"] = "SOULDOWN",
        ["buff"] = "BUFF",
        ["debuff"] = "DEBUFF",
        ["stand"] = "STAND",
        ["reverse"] = "REVERSE",
        ["stock_use"] = "STOCK_USE",
        ["to_waiting_room"] = "TO_WAITING_ROOM",
        ["shuffle"] = "SHUFFLE",
        ["result_countup"] = "RESULT_COUNTUP",
        ["result_countdown"] = "RESULT_COUNTDOWN",
        ["refresh_before"] = "REFRESH_BEFORE",
        ["trigger_return"] = "TRIGGER_RETURN",
        ["trigger_shot"] = "TRIGGER_SHOT",
        ["start_fade_1"] = "START_FADE_01",
        ["start_fade_2"] = "START_FADE_02",
        ["barrier"] = "BARRIER",
        ["level_change"] = "LEVELCHANGE",
        ["rank"] = "RANK",
        ["rank_down"] = "RANKDOWN",
        ["rank_up"] = "RANKUP",
        ["rank_up_encore"] = "RANKUP_ENCORE",
        ["rank_up_heal"] = "RANKUP_HEAL",
        ["refresh_deck_bottom_put"] = "REFRESH_DECKBOTTOM_PUT",
        ["refresh_deck_top_put"] = "REFRESH_DECKTOP_PUT",
        ["refresh_encore_ng"] = "REFRESH_ENCORE_NG",
        ["refresh_marker"] = "REFRESH_MARKER",
        ["refresh_stand_ng"] = "REFRESH_STAND_NG",
        ["refresh_timer_30sec"] = "REFRESH_TIMER_30SEC",
        ["refresh_timer_60sec"] = "REFRESH_TIMER_60SEC",
        ["hand_in"] = "TEFUDA_IN",
        ["hand_out"] = "TEFUDA_OUT",
        ["clock_damage"] = "CLOCK_PUT",
    };
    private static readonly EffectsMap CommonUiEffects = new()
    {
        ["ui_select"] = "res://audio/SE_COM_SELECT.wav",
        ["ui_decide"] = "res://audio/SE_COM_DECIDE.wav",
        ["ui_cancel"] = "res://audio/SE_COM_CANCEL.wav",
        ["ui_window_open"] = "res://audio/common/SE_COM_WINDOW_OPEN.wav",
        ["ui_error"] = "res://audio/common/SE_COM_ERROR.wav",
        ["ui_tab"] = "res://audio/common/SE_COM_TAB.wav",
    };
    private static readonly MusicMap MusicLoops = new()
    {
        ["NORMAL01"] = new(687866, 4451091),
        ["NORMAL02"] = new(551038, 4314238),
        ["NORMAL03"] = new(431783, 4194983),
        ["RUU"] = new(1226176, 3554552),
        ["WIN"] = new(394922, 1368164),
        ["LOSE"] = new(803485, 2106124),
    };
    private readonly GDictionary _voicePresentations = new();
    private GDictionary _voiceManifest;
    private int _voicePriority;
    private string _voiceId = "";
    private readonly System.Collections.Generic.List<(AudioStreamPlayer Player, string Id)> _effects = new();
    private Node _effectPlayers;

    public WavLibrary Library { get; } = new();
    public AudioStreamPlayer Music { get; private set; }
    public AudioStreamPlayer Voice { get; private set; }
    public GDictionary PlayedPresentations { get; } = new();

    public override void _Ready()
    {
        WavLibrary.EnsureBuses();
        Music = GetNode<AudioStreamPlayer>("Music");
        Voice = GetNode<AudioStreamPlayer>("Voice");
        _effectPlayers = GetNode<Node>("Effects");
    }

    public void ResetMatch()
    {
        PlayedPresentations.Clear();
        _voicePresentations.Clear();
        _voicePriority = 0;
        _voiceId = "";
        StopMusic();
        Voice.Stop();
        foreach (var (player, _) in _effects) player.Stop();
    }

    // Skip only the cut-in's own tails. Leave music, UI and unrelated presentations alone.
    private void StopPresentation(string key)
    {
        if (key.Length == 0) return;
        bool Matches(string id) => id == key || id.StartsWith(key + "/", System.StringComparison.Ordinal) ||
            (key == "opening_deal_cards" && id.StartsWith("open_deal_", System.StringComparison.Ordinal));
        if (Matches(_voiceId)) Voice.Stop();
        foreach (var (player, id) in _effects)
            if (player.Playing && Matches(id)) player.Stop();
    }

    public bool PlayEvent(StringName kind, GDictionary context = null)
    {
        context ??= new GDictionary();
        if (kind == "skip_presentation")
        {
            StopPresentation(Get(context, "presentation_id", "").AsString());
            return false;
        }
        if (kind == "voice") return PlayVoice(Get(context, "character_id").AsInt32(),
                                             Get(context, "cue").AsString(), context);
        var id = Get(context, "presentation_id");
        if (id.VariantType != Variant.Type.Nil && PlayedPresentations.ContainsKey(id)) return false;
        if (Get(context, "skipped").AsBool())
        {
            if (id.VariantType != Variant.Type.Nil) PlayedPresentations[id] = true;
            return false;
        }
        bool played = Dispatch(kind.ToString(), context);
        if (played && id.VariantType != Variant.Type.Nil) PlayedPresentations[id] = true;
        return played;
    }

    public bool PlayVoice(int characterId, StringName cueKind, GDictionary context = null)
    {
        context ??= new GDictionary();
        var id = Get(context, "presentation_id");
        if (id.VariantType != Variant.Type.Nil && _voicePresentations.ContainsKey(id)) return false;
        if (Get(context, "skipped").AsBool())
        {
            if (id.VariantType != Variant.Type.Nil) _voicePresentations[id] = true;
            return false;
        }

        _voiceManifest ??= WavLibrary.ReadCatalog("res://audio/voice/fight_manifest.json");
        string name = cueKind.ToString();
        if (!_voiceManifest.TryGetValue("events", out var events) || !events.AsGodotDictionary().TryGetValue(name, out var entry)) return false;
        var cue = entry.AsGodotDictionary();
        if (!Get(cue, "verified").AsBool()) return false;
        if (!_voiceManifest.TryGetValue("characters", out var characters) ||
            !characters.AsGodotDictionary().TryGetValue($"{characterId:D3}", out var character)) return false;
        // Several non-blocking events can arrive in the same revision (stand/draw, two reversals).
        // Never queue stale speech behind the next visual or cut off a cut-in for a minor reaction.
        int priority = name switch
        {
            "win" or "lose" => 4,
            "battle_start" or "startup_order" or "cx_combo" or "level_up" or "damage_step" or "damage" or "refresh" => 3,
            "attack" or "trigger" or "climax" or "event_play" or "initial_hand" => 2,
            "stand" or "reverse" => 0,
            _ => 1
        };
        if (Voice.Playing && priority < 4 && (priority < _voicePriority ||
            (priority == _voicePriority && Voice.GetPlaybackPosition() < 0.45f)))
        {
            if (id.VariantType != Variant.Type.Nil) _voicePresentations[id] = true;
            return false;
        }
        var indices = cue["indices"].AsGodotArray();
        if (indices.Count == 0) return false;
        int index = indices.PickRandom().AsInt32();
        if (!character.AsGodotDictionary().TryGetValue(index.ToString(), out Variant path)) return false;
        var stream = Library.GetStream(path.AsString());
        if (stream == null) return false;
        _voiceId = id.VariantType == Variant.Type.Nil ? "" : id.AsString();
        _voicePriority = priority;
        WavLibrary.Play(Voice, stream);
        if (id.VariantType != Variant.Type.Nil) _voicePresentations[id] = true;
        return true;
    }

    public void StopMusic() => Music.Stop();

    private static Variant Get(GDictionary data, string key, Variant fallback = default) => data.TryGetValue(key, out var value) ? value : fallback;

    private bool Dispatch(string kind, GDictionary context)
    {
        string id = Get(context, "presentation_id", "").AsString();
        switch (kind)
        {
            case "battle_start":
                return Get(context, "music_route").AsString() switch
                {
                    "normal_pool" => PlayMusic($"NORMAL{Get(context, "normal_track", GD.RandRange(1, 3)).AsInt32():D2}"),
                    "normal_3" => PlayMusic("NORMAL03"),
                    "character" when Get(context, "character_id", -1).AsInt32() == 2 => PlayMusic("RUU"),
                    "character" => PlayMusic("NORMAL03"),
                    _ => false
                };
            case "win":
            case "lose":
                return PlayMusic(kind.ToUpperInvariant());
            case "end_win":
            case "end_lose":
            case "end_draw":
                // The exported end cues contain only silence.
                return false;
            case "damage_hit":
                int count = Get(context, "count").AsInt32();
                if (count < 1) return false;
                string[] sizes = ["S", "M", "L", "XL"];
                return PlayEffect($"HITMARK_{sizes[System.Math.Min(count, 4) - 1]}", id);
            default:
                if (CommonUiEffects.TryGetValue(kind, out string commonPath))
                    return PlayPath(commonPath, id);
                return Effects.TryGetValue(kind, out string effect) && PlayEffect(effect, id);
        }
    }

    private bool PlayPath(string path, string id)
    {
        var stream = Library.GetStream(path);
        if (stream == null) return false;
        int slot = _effects.FindIndex(effect => !effect.Player.Playing);
        if (slot < 0)
        {
            var player = new AudioStreamPlayer { Bus = "se" };
            _effectPlayers.AddChild(player);
            slot = _effects.Count;
            _effects.Add((player, id));
        }
        else _effects[slot] = (_effects[slot].Player, id);
        WavLibrary.Play(_effects[slot].Player, stream);
        return true;
    }

    private bool PlayMusic(string track)
    {
        if (!MusicLoops.TryGetValue(track, out var loop)) return false;
        var stream = Library.GetStream($"res://audio/fight/BGM_FIGHT_{track}.wav");
        if (stream == null) return false;
        if (Music.Stream != stream || !Music.Playing)
        {
            WavLibrary.SetLoop(stream, loop.X, loop.Y);
            WavLibrary.Play(Music, stream);
        }
        return true;
    }

    private bool PlayEffect(string effect, string id) => PlayPath($"res://audio/fight/SE_FIGHT_{effect}.wav", id);
}
