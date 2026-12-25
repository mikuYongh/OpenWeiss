using Godot;
using Godot.Collections;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;
using FileAccess = Godot.FileAccess;

namespace WsoGodot.Screens.Result;

public partial class ResultScreen : Node2D
{
    [Signal] public delegate void ContinueRequestedEventHandler();

    public string LanguageCode { get; set; } = "en";
    public int Winner { get; set; } = -1;
    public Dictionary Settlement { get; set; } = new();
    public bool ShowBreakdown { get; set; }
    public double CountupDuration { get; set; } = 0.85;

    private const string BasePath = "res://screens/result/";
    private const string CountupSound = "res://audio/fight/SE_FIGHT_RESULT_COUNTUP.wav";
    private const string DecideSound = "res://audio/SE_COM_DECIDE.wav";
    private const int MaxVisibleRows = 5;
    private static readonly Color Gold = new("ffdf7e");

    private bool _breakdown;
    private bool _dismissed;
    private double _countupElapsed;
    private int _scrollOffset;
    private Node2D _bannerHost;
    private Node2D _breakdownHost;
    private Node2D _textCanvas;
    private Font _font;
    private AudioStreamPlayer _soundPlayer;
    private Dictionary _locale;
    private Array Rows => Settlement.GetValueOrDefault("rows", new Array()).AsGodotArray();

    public override void _Ready()
    {
        _font = OfficialFont.GetGothic(LanguageCode);
        var locales = ScreenAssets.ReadTable("res://battle/settlement_data.json")["locales"].AsGodotDictionary();
        _locale = locales.GetValueOrDefault(LanguageCode, locales["en"]).AsGodotDictionary();
        _soundPlayer = new AudioStreamPlayer { Bus = "se" };
        AddChild(_soundPlayer);

        _bannerHost = new Node2D { Name = "BannerStage" };
        AddChild(_bannerHost);
        _breakdownHost = new Node2D { Name = "BreakdownStage", Visible = false };
        AddChild(_breakdownHost);
        _textCanvas = new Node2D { Name = "BreakdownText", ZIndex = 20 };
        _textCanvas.Draw += DrawBreakdown;
        _breakdownHost.AddChild(_textCanvas);

        int root = Winner < 0 ? 34 : Winner == 0 ? 0 : 23;
        string outcome = Winner < 0 ? "DRAW" : Winner == 0 ? "WIN" : "LOSE";
        Attach(_bannerHost, "base", renderer => renderer.ShowRootById(root), 0f);
        string langFile = LanguageCode is "ko" or "es" ? LanguageCode : "default";
        Attach(_bannerHost, langFile, renderer => renderer.ShowRoot("MAID_RSLT_LANG_" + outcome + "_IN"), 0f);
        ShowBreakdown |= Settlement.Count > 0;
    }

    private static GtsfScene Attach(Node2D host, string layout, System.Func<GtsfScene, Error> show,
        float? startFrame = null, Vector2 position = default)
    {
        var layer = new GtsfScene { Position = position };
        host.AddChild(layer);
        if (layer.LoadInterface(BasePath + layout + ".json", BasePath) != Error.Ok || show(layer) != Error.Ok)
        {
            layer.QueueFree();
            return null;
        }
        if (startFrame is float frame)
        {
            layer.Play();
            layer.SetFrame(frame);
        }
        return layer;
    }

    private void AddShape(int shape, Vector2 position = default, int index = -1)
    {
        var layer = Attach(_breakdownHost, "base", renderer => renderer.ShowShape(shape), position: position);
        if (layer != null && index >= 0)
            _breakdownHost.MoveChild(layer, index);
    }

    private void PlaySound(string path)
    {
        AudioStreamWav stream = null;
        if (ResourceLoader.Exists(path, "AudioStreamWAV"))
            stream = GD.Load<AudioStreamWav>(path);
        if (stream == null && FileAccess.FileExists(path))
            stream = AudioStreamWav.LoadFromBuffer(FileAccess.GetFileAsBytes(path));
        if (stream == null)
            return;
        _soundPlayer.Stream = stream;
        _soundPlayer.Play();
    }

    public void OpenBreakdown()
    {
        if (_breakdown || _bannerHost == null)
            return;
        _breakdown = true;
        _countupElapsed = 0;
        _scrollOffset = 0;
        _bannerHost.Hide();
        _breakdownHost.Show();

        AddShape(0, index: 0);
        AddShape(29, index: 1);
        var texture = ScreenAssets.Png("res://screens/fight/presentation/characters/vs_chr001_8888.png", rawFirst: true);
        if (texture != null)
        {
            _breakdownHost.AddChild(new Sprite2D
            {
                Texture = texture,
                Position = new Vector2(400, 1080 - texture.GetHeight() * 0.41f),
                Scale = new Vector2(0.82f, 0.82f)
            });
        }
        int count = Mathf.Clamp(Rows.Count, 1, MaxVisibleRows);
        for (int i = 0; i < count; i++)
            AddShape(23, new Vector2(830, 175 + i * 116));
        AddShape(26);

        if (Settlement.GetValueOrDefault("gained", 0).AsInt32() > 0)
            PlaySound(CountupSound);
        _textCanvas.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_breakdown || _countupElapsed >= CountupDuration)
            return;
        _countupElapsed = Mathf.Min(CountupDuration, _countupElapsed + delta);
        _textCanvas.QueueRedraw();
    }

    private void DrawBreakdown()
    {
        if (!_breakdown)
            return;
        string title = _locale.GetValueOrDefault("title", "Earned Points").AsString();
        string header = _locale.GetValueOrDefault("header", "Earned WSP").AsString();
        string total = _locale.GetValueOrDefault("total", "Owned WSP").AsString();
        HeadingFont.For(LanguageCode).Draw(_textCanvas, new Rect2(845, 94, 980, 36), title, Colors.White, true);

        var rows = Rows;
        int maxScroll = Mathf.Max(0, rows.Count - MaxVisibleRows);
        _scrollOffset = Mathf.Clamp(_scrollOffset, 0, maxScroll);
        float t = CountupDuration <= 0 ? 1f : (float)Mathf.Clamp(_countupElapsed / CountupDuration, 0.0, 1.0);
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        for (int i = 0; i < Mathf.Min(MaxVisibleRows, rows.Count); i++)
        {
            var row = rows[_scrollOffset + i].AsGodotDictionary();
            var pos = new Vector2(830, 175 + i * 116);
            string label = row.GetValueOrDefault("label", "").AsString();
            int award = row.GetValueOrDefault("award", 0).AsInt32();
            OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(pos + new Vector2(62, 31), new Vector2(698, 32)),
                label, new Color("202530"), HorizontalAlignment.Left);
            OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(pos + new Vector2(783, 30), new Vector2(185, 34)),
                $"+{award} WSP", Gold, HorizontalAlignment.Right);
        }
        if (rows.Count == 0)
        {
            string empty = _locale.GetValueOrDefault("rows", new Dictionary()).AsGodotDictionary().GetValueOrDefault("0", "None").AsString();
            _textCanvas.DrawString(_font, new Vector2(892, 241), empty, HorizontalAlignment.Left, 700, 32, new Color("384050"));
        }
        if (maxScroll > 0)
            _textCanvas.DrawString(_font, new Vector2(1680, 770), $"{_scrollOffset + 1} / {maxScroll + 1}", HorizontalAlignment.Right, 140, 26, new Color("b8c2d8"));

        int gained = Settlement.GetValueOrDefault("gained", 0).AsInt32();
        int before = Settlement.GetValueOrDefault("balance_before", 0).AsInt32();
        int after = Settlement.GetValueOrDefault("balance_after", before).AsInt32();
        int shownGained = Mathf.RoundToInt(gained * eased);
        int shownTotal = before + Mathf.RoundToInt((after - before) * eased);
        OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(1306, 877, 235, 30), header, new Color("d4dbe8"), HorizontalAlignment.Left);
        OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(1546, 874, 260, 36), $"+{shownGained}", Gold, HorizontalAlignment.Right);
        OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(1306, 950, 235, 32), total, Colors.White, HorizontalAlignment.Left);
        OfficialFont.DrawInBox(_textCanvas, _font, new Rect2(1546, 946, 260, 40), $"{shownTotal} WSP", new Color("9ce8ff"), HorizontalAlignment.Right);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_dismissed)
            return;
        if (_breakdown)
        {
            int step = 0;
            if (@event.IsActionPressed("ui_up") || @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp })
                step = -1;
            else if (@event.IsActionPressed("ui_down") || @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown })
                step = 1;
            if (step != 0)
            {
                _scrollOffset = Mathf.Clamp(_scrollOffset + step, 0, Mathf.Max(0, Rows.Count - MaxVisibleRows));
                _textCanvas.QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (!@event.IsActionPressed("ui_accept") && !@event.IsActionPressed("ui_cancel") && !ScreenAssets.IsLeftClick(@event))
            return;
        GetViewport().SetInputAsHandled();
        if (!_breakdown && ShowBreakdown)
        {
            PlaySound(DecideSound);
            OpenBreakdown();
        }
        else if (_breakdown && _countupElapsed < CountupDuration)
        {
            _countupElapsed = CountupDuration;
            _soundPlayer?.Stop();
            _textCanvas.QueueRedraw();
        }
        else
        {
            PlaySound(DecideSound);
            _dismissed = true;
            EmitSignal(SignalName.ContinueRequested);
        }
    }
}
