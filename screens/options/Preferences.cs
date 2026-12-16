using Godot;
using Godot.Collections;

namespace WsoGodot.Screens.Options;

public partial class Preferences : CanvasLayer
{
    private const string SavePath = "user://options.cfg";
    private static readonly Vector2I[] Resolutions =
    [
        new(800, 450), new(1024, 576), new(1152, 648), new(1280, 720),
        new(1440, 810), new(1600, 900), new(1680, 945), new(1920, 1080)
    ];
    private static readonly string[] FightKeys =
        ["fight_bgm", "fight_se", "fight_voice", "play_confirm", "counter", "trigger", "ability", "encore", "difficulty"];
    private static readonly Dictionary Defaults = new()
    {
        ["resolution"] = 3, ["window"] = 0, ["brightness"] = 5, ["message"] = 1, ["auto_message"] = 1,
        ["reveal"] = 0, ["fight_bgm"] = 100, ["fight_se"] = 100, ["fight_voice"] = 100, ["play_confirm"] = 1,
        ["counter"] = 1, ["trigger"] = 1, ["ability"] = 0, ["encore"] = 1, ["difficulty"] = 0
    };
    internal static readonly Dictionary Limits = new()
    {
        ["resolution"] = 7, ["window"] = 1, ["brightness"] = 10, ["message"] = 2, ["auto_message"] = 2,
        ["reveal"] = 1, ["fight_bgm"] = 100, ["fight_se"] = 100, ["fight_voice"] = 100, ["play_confirm"] = 1,
        ["counter"] = 1, ["trigger"] = 1, ["ability"] = 1, ["encore"] = 1, ["difficulty"] = 1
    };
    // brightness.tbb, part 1 offset 0x395F80.
    private static readonly float[] Brightness = [2f, 1.8f, 1.6f, 1.4f, 1.15f, 1f, 0.95f, 0.90f, 0.85f, 0.80f, 0.75f];
    private static readonly string[] Channels = ["se", "bgm", "voice"];

    public Dictionary Values { get; } = Defaults.Duplicate();

    private readonly ConfigFile _stored = new();
    private readonly System.Collections.Generic.Dictionary<string, float> _masterLevels = new();
    private ShaderMaterial _brightnessMaterial;
    private Polygon2D _mask;
    private bool _inBattle;

    public override void _Ready()
    {
        Layer = 99;
        _brightnessMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://screens/options/brightness.gdshader") };
        _mask = new Polygon2D
        {
            Name = "Brightness",
            Polygon = [new(-8192, -8192), new(8192, -8192), new(8192, 8192), new(-8192, 8192)],
            Material = _brightnessMaterial
        };
        AddChild(_mask);
        if (_stored.Load(SavePath) == Error.Ok)
        {
            foreach (var key in Defaults.Keys)
            {
                int value = _stored.GetValue("options", key.AsString(), Defaults[key]).AsInt32();
                Values[key] = Mathf.Clamp(value, 0, Limits[key].AsInt32());
            }
        }
        if (_stored.HasSectionKey("options", "window") || _stored.HasSectionKey("options", "resolution"))
            ApplyDisplay();
        ApplyBrightness();
    }

    public void Change(string key, int value)
    {
        if (!Defaults.ContainsKey(key))
            return;
        Values[key] = Mathf.Clamp(value, 0, Limits[key].AsInt32());
        _stored.SetValue("options", key, Values[key]);
        var error = _stored.Save(SavePath);
        if (error != Error.Ok)
            GD.PushError(error.ToString());
        if (key is "resolution" or "window")
            ApplyDisplay();
        if (key == "brightness")
            ApplyBrightness();
        if (_inBattle && key is "fight_bgm" or "fight_se" or "fight_voice")
            RefreshLevel(key[6..]);
    }

    private void ApplyDisplay()
    {
        if (DisplayServer.GetName() == "headless")
            return;
        var window = GetWindow();
        bool fullscreen = Values["window"].AsInt32() != 0;
        window.Mode = fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        if (!fullscreen)
            window.Size = Resolutions[Values["resolution"].AsInt32()];
    }

    private void ApplyBrightness()
    {
        int level = Values["brightness"].AsInt32();
        _brightnessMaterial.SetShaderParameter("exponent", Brightness[level]);
        _mask.Visible = level != 5;
    }

    public Dictionary FightValues()
    {
        var result = new Dictionary();
        foreach (var key in FightKeys)
            result[key] = Values[key];
        return result;
    }

    internal void SetMasterLevel(string channel, int percent)
    {
        _masterLevels[channel] = Mathf.Clamp(percent, 0, 100) / 100f;
        RefreshLevel(channel);
    }

    private void RefreshLevel(string channel)
    {
        int bus = AudioServer.GetBusIndex(channel);
        if (bus < 0 || !_masterLevels.TryGetValue(channel, out float master)) return;
        float gain = _inBattle ? master * Values["fight_" + channel].AsSingle() / 100f : master;
        AudioServer.SetBusMute(bus, gain == 0);
        AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(0.0001f, gain)));
    }

    public void SetBattleAudio(bool active)
    {
        if (active == _inBattle) return;
        _inBattle = active;
        foreach (var channel in Channels) RefreshLevel(channel);
    }
}
