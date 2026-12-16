using Godot;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.Vs;

public partial class VsScreen : Node2D
{
    [Signal] public delegate void FinishedEventHandler();

    public string LanguageCode { get; set; } = "en";
    public string PlayerDeck { get; set; } = "";
    public string OpponentDeck { get; set; } = "";
    public int PlayerCharId { get; set; } = 1;
    public int OpponentCharId { get; set; } = 2;
    public double Duration { get; set; } = 2.2;

    private const string BasePath = "res://screens/vs/";
    private const string CharacterPath = "res://screens/fight/presentation/characters/";
    private double _elapsed;
    private bool _done;
    private Font _nameFont;
    private string _playerLabel;
    private string _opponentLabel;

    public void Configure(string pDeck, string eDeck, string lang, int pChr = 1, int eChr = 2)
    {
        PlayerDeck = pDeck;
        OpponentDeck = eDeck;
        LanguageCode = lang;
        PlayerCharId = pChr;
        OpponentCharId = eChr;
    }

    public override void _Ready()
    {
        LoadLabels();
        AddChild(new Polygon2D
        {
            Polygon = [new(0, 0), new(1920, 0), new(1920, 1080), new(0, 1080)],
            VertexColors = [new("101728"), new("1d2945"), new("28162c"), new("101728")]
        });
        Attach("MAID_VS_BG_IN");
        MountCharacter(PlayerCharId, new Vector2(360, 596), false);
        MountCharacter(OpponentCharId, new Vector2(1560, 596), true);
        Attach("MAID_VS_READY_P_IN");
        Attach("MAID_VS_READY_E_IN");
        // WAIT_CIRCLE contains only the two online wait stencils. Both seats are already ready offline.
        Attach("MAID_VS_BG_VSLOGO_IN");

        var overlay = new Node2D { Name = "Labels" };
        overlay.Draw += () => DrawLabels(overlay);
        AddChild(overlay);
    }

    private void Attach(string root, bool loop = false)
    {
        var layer = new GtsfScene();
        AddChild(layer);
        if (layer.LoadInterface(BasePath + "vs_base.json", BasePath) == Error.Ok && layer.ShowRoot(root) == Error.Ok)
            layer.Play(60f, loop);
    }

    private void MountCharacter(int id, Vector2 target, bool mirror)
    {
        var texture = ScreenAssets.Png(CharacterPath + $"vs_chr{id:000}_8888.png", rawFirst: true)
            ?? ScreenAssets.Png(CharacterPath + "vs_chr001_8888.png", rawFirst: true);
        if (texture == null)
            return;

        var sprite = new Sprite2D
        {
            Texture = texture,
            FlipH = mirror,
            Scale = new Vector2(0.95f, 0.95f),
            Position = target + new Vector2(mirror ? 260 : -260, 0),
            Modulate = new Color(Colors.White, 0f)
        };
        AddChild(sprite);
        var tween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "position", target, 0.36);
        tween.TweenProperty(sprite, "modulate:a", 1f, 0.28);
    }

    private void LoadLabels()
    {
        var locales = ScreenAssets.ReadTable("res://screens/deck_select/locale/labels.json");
        var code = locales.ContainsKey(LanguageCode) ? LanguageCode : "en";
        var decks = locales[code].AsGodotDictionary()["decks"].AsGodotDictionary();
        _playerLabel = decks.GetValueOrDefault(PlayerDeck, PlayerDeck).AsString();
        _opponentLabel = decks.GetValueOrDefault(OpponentDeck, OpponentDeck).AsString();
        _nameFont = OfficialFont.GetGothic(code);
    }

    private void DrawLabels(Node2D canvas)
    {
        canvas.DrawColoredPolygon([new(60, 915), new(780, 915), new(740, 995), new(60, 995)], new Color(0.08f, 0.11f, 0.19f, 0.86f));
        canvas.DrawColoredPolygon([new(1180, 915), new(1860, 915), new(1860, 995), new(1140, 995)], new Color(0.22f, 0.09f, 0.14f, 0.86f));
        OfficialFont.DrawInBox(canvas, _nameFont, new Rect2(95, 936, 620, 38), _playerLabel, Colors.White, HorizontalAlignment.Left);
        OfficialFont.DrawInBox(canvas, _nameFont, new Rect2(1200, 936, 620, 38), _opponentLabel, Colors.White, HorizontalAlignment.Right);
        string ready = LanguageCode switch { "zh-CN" => "准备就绪", "es" => "LISTO", _ => "READY" };
        canvas.DrawString(_nameFont, new Vector2(20, 597), ready, HorizontalAlignment.Center, 220, 32, Colors.White);
        canvas.DrawString(_nameFont, new Vector2(1680, 597), ready, HorizontalAlignment.Center, 220, 32, Colors.White);
    }

    public override void _Process(double delta)
    {
        if (_done)
            return;
        _elapsed += delta;
        if (_elapsed >= Duration)
            Complete();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_done || _elapsed < 0.35)
            return;
        if (@event.IsActionPressed("ui_accept") || ScreenAssets.IsLeftClick(@event))
        {
            GetViewport().SetInputAsHandled();
            Complete();
        }
    }

    private void Complete()
    {
        if (_done)
            return;
        _done = true;
        EmitSignal(SignalName.Finished);
    }
}
