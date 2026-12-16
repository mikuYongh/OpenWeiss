using Godot;
using Godot.Collections;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.FightMenu;

public partial class FightMenu : Node2D
{
    [Signal] public delegate void ChoosePlayerDeckEventHandler();
    [Signal] public delegate void ChooseCpuDeckEventHandler();
    [Signal] public delegate void CpuRequestedEventHandler();
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void SelectionChangedEventHandler();
    [Signal] public delegate void StartRequestedEventHandler(string playerName, string opponentName);

    public string PlayerName { get; set; } = "";
    public string OpponentName { get; set; } = "";
    public string LanguageCode
    {
        get => _languageCode;
        set
        {
            _languageCode = value;
            if (IsNodeReady())
                LoadCaptions();
        }
    }

    private const string BasePath = "res://screens/fight_menu/";
    private static readonly Rect2[] Areas = [new(1047, 165, 786, 282), new(1038, 471, 803, 130), new(1047, 625, 786, 282)];
    private static readonly Rect2[] CaptionBoxes = [new(1120, 287, 640, 40), new(1200, 534, 480, 40), new(1120, 746, 640, 40)];

    private string _languageCode = "ja";
    private int _selected;
    private Node2D _captions;
    private Dictionary _recipeNames;
    private Array _captionWidths;
    private Texture2D _captionTexture;
    private Texture2D _focusTexture;
    private Font _nameFont;

    private void LoadCaptions()
    {
        var data = ScreenAssets.ReadTable(BasePath + "captions.json");
        string code = data.ContainsKey(LanguageCode) ? LanguageCode : "ja";
        _captionWidths = data[code].AsGodotDictionary()["widths"].AsGodotArray();
        var locales = ScreenAssets.ReadTable("res://screens/deck_select/locale/labels.json");
        _recipeNames = locales[code].AsGodotDictionary()["decks"].AsGodotDictionary();
        _captionTexture = ScreenAssets.Png(BasePath + $"captions-{code}.png", rawFirst: true);
        _nameFont = OfficialFont.GetGothic(code);
        _captions.QueueRedraw();
    }

    public override void _Ready()
    {
        _captions = GetNode<Node2D>("Captions");
        _focusTexture = ScreenAssets.Png("res://screens/deck_select/assets/focus.png");
        LoadCaptions();
        var texture = ScreenAssets.Png(BasePath + "fightmenu_bg_8888.png", rawFirst: true);
        for (int i = 0; i < 2; i++)
        {
            AddChild(new Sprite2D
            {
                Texture = texture,
                Centered = false,
                RegionEnabled = true,
                RegionRect = new Rect2(0, 0, 960, 1013),
                Scale = new Vector2(1f, 1080f / 1013f),
                FlipH = i == 1,
                Position = new Vector2(i * 960, 0)
            });
        }

        var layer = new GtsfScene();
        AddChild(layer);
        if (layer.LoadInterface(BasePath + "fight_menu.json", BasePath) == Error.Ok &&
            layer.ShowRootById(89) == Error.Ok)
            layer.Play();

        MountPortrait("HeroPortrait", "fightmenu_cputop_chr001_8888.png", new Vector2(110, 145));
        MountPortrait("RivalPortrait", "fightmenu_cputop_chr002_8888.png", new Vector2(110, 565));
        _captions.Draw += DrawCaptions;
        MoveChild(_captions, -1);
    }

    private void MountPortrait(string name, string file, Vector2 position)
    {
        var texture = ScreenAssets.Png(BasePath + file, rawFirst: true);
        if (texture == null)
            return;
        var host = new Node2D { Name = name, Position = position };
        AddChild(host);
        host.AddChild(new Polygon2D
        {
            Polygon = [new(0, 0), new(560, 0), new(560, 320), new(0, 320)],
            VertexColors = [new("292c32e6"), new("626872cc"), new("626872cc"), new("292c32e6")]
        });
        host.AddChild(new Sprite2D
        {
            Texture = texture,
            Centered = false,
            RegionEnabled = true,
            RegionRect = new Rect2(142, 0, 370, 265),
            Position = new Vector2(95, 16),
            Scale = new Vector2(1.12f, 1.12f)
        });
    }

    public void ApplySelectedDeck(string role, string deck)
    {
        if (role == "player")
            PlayerName = deck;
        else if (role == "cpu")
            OpponentName = deck;
        else
            return;
        _captions?.QueueRedraw();
    }

    private void DrawCaptions()
    {
        if (_focusTexture != null)
            _captions.DrawTextureRect(_focusTexture, Areas[_selected].Grow(14), false);
        string[] names =
        [
            _recipeNames.GetValueOrDefault(PlayerName, PlayerName).AsString(),
            "",
            _recipeNames.GetValueOrDefault(OpponentName, OpponentName).AsString()
        ];
        for (int i = 0; i < names.Length; i++)
        {
            var tint = _selected == i ? new Color("ffdf7e") : Colors.White;
            var box = CaptionBoxes[i];
            if (names[i].Length == 0)
            {
                float width = _captionWidths[i].AsSingle();
                var size = new Vector2(Mathf.Min(box.Size.X, width), box.Size.Y);
                if (_captionTexture != null)
                    _captions.DrawTextureRectRegion(_captionTexture, new Rect2(box.GetCenter() - size / 2, size), new Rect2(0, i * 40, width, 40), tint);
                continue;
            }

            int fontSize = 32;
            float measured = _nameFont.GetStringSize(names[i], fontSize: fontSize).X;
            if (measured > box.Size.X)
                fontSize = Mathf.Max(1, Mathf.FloorToInt(fontSize * box.Size.X / measured));
            float baseline = box.GetCenter().Y + (_nameFont.GetAscent(fontSize) - _nameFont.GetDescent(fontSize)) / 2;
            _captions.DrawString(_nameFont, new Vector2(box.Position.X, baseline), names[i], HorizontalAlignment.Center, box.Size.X, fontSize, tint);
        }
    }

    private void Confirm()
    {
        if (_selected == 0 || (_selected == 1 && PlayerName.Length == 0))
            EmitSignal(SignalName.ChoosePlayerDeck);
        else if (_selected == 2 || OpponentName.Length == 0)
            EmitSignal(SignalName.ChooseCpuDeck);
        else
        {
            EmitSignal(SignalName.CpuRequested);
            EmitSignal(SignalName.StartRequested, PlayerName, OpponentName);
        }
    }

    private void Select(int index)
    {
        if (_selected != index)
        {
            _selected = index;
            EmitSignal(SignalName.SelectionChanged);
        }
        _captions.QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;
        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.BackRequested);
            return;
        }
        if (@event.IsActionPressed("ui_up", true))
            Select(Mathf.Max(0, _selected - 1));
        else if (@event.IsActionPressed("ui_down", true))
            Select(Mathf.Min(2, _selected + 1));
        else if (@event.IsActionPressed("ui_accept"))
            Confirm();
        else if (@event is InputEventMouse mouse)
        {
            var point = ((InputEventMouse)MakeInputLocal(mouse)).Position;
            int hit = System.Array.FindIndex(Areas, area => area.HasPoint(point));
            if (hit < 0)
                return;
            Select(hit);
            if (!ScreenAssets.IsLeftClick(mouse))
                return;
            Confirm();
        }
        else
            return;
        GetViewport().SetInputAsHandled();
    }
}
