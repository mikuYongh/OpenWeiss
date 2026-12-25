using Godot;
using Godot.Collections;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.MainMenu;

public partial class MainMenu : Node2D
{
    [Signal] public delegate void EntryRequestedEventHandler(StringName entry);
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void SelectionChangedEventHandler();
    [Signal] public delegate void UnavailableRequestedEventHandler();

    [Export] public string LanguageCode { get; set; } = "en";

    private const string LayoutPath = "res://original/layouts/main-menu.json";
    private const string AtlasDir = "res://original/atlases";
    private static readonly string[] Entries = ["story", "fight", "deck", "shop", "prof", "tut", "tips", "option"];

    private readonly Rect2[] _hits = new Rect2[Entries.Length];
    private Node2D _banners;
    private Node2D _captions;
    private GtsfScene _selection;
    private GtsfScene _background;
    private Array _shapes;
    private Array _atlases;
    private Texture2D[] _textures;
    private Array _titles;
    private int _selected;
    private int _pressed = -1;

    public override void _Ready()
    {
        var layout = ScreenAssets.ReadTable(LayoutPath);
        var texts = ScreenAssets.ReadTable("res://screens/main_menu/menu_text.json");
        _titles = texts.GetValueOrDefault(LanguageCode, texts["en"]).AsGodotDictionary()["titles"].AsGodotArray();
        _shapes = layout["shapes"].AsGodotArray();
        _atlases = layout["atlases"].AsGodotArray();
        _textures = new Texture2D[_atlases.Count];
        for (int i = 0; i < _atlases.Count; i++)
            _textures[i] = ScreenAssets.Png($"{AtlasDir}/{_atlases[i].AsGodotDictionary()["stem"]}.png");

        _banners = GetNode<Node2D>("Banners");
        _captions = GetNode<Node2D>("Captions");
        _selection = GetNode<GtsfScene>("Selection");
        _selection.LoadInterface(LayoutPath, AtlasDir);
        var backgroundBase = GetNode<GtsfScene>("BackgroundBase");
        _background = GetNode<GtsfScene>("Background");
        const string commonDir = "res://screens/main_menu/background";
        backgroundBase.LoadInterface(commonDir + "/common.json", commonDir);
        _background.LoadInterface(commonDir + "/common.json", commonDir);
        backgroundBase.ShowRoot("MAID_CMN_BG_CHANGE_WHITE");
        backgroundBase.Play();
        _background.ShowRoot("MAID_CMN_BG_BLK_IN");
        _background.Play();
        GetTree().CreateTimer(24.0 / 60.0, false).Timeout += BackgroundIdle;

        for (int i = 0; i < Entries.Length; i++)
            CreateBanner(i);
        ShowSelection();
    }

    private void BackgroundIdle()
    {
        if (!IsInstanceValid(_background) || !_background.IsInsideTree())
            return;
        _background.ShowRoot("MAID_CMN_BG_BLK_WAIT");
        _background.Play(60f, true);
    }

    private Array Primitives(int shape) => _shapes[shape].AsGodotDictionary()["primitives"].AsGodotArray();

    private Rect2 ShapeRect(int shape, int index = 0) =>
        ScreenAssets.Rect(Primitives(shape)[index].AsGodotDictionary()["local_xywh"]);

    private void AddShape(Node2D host, int shape)
    {
        foreach (var entry in Primitives(shape))
        {
            var primitive = entry.AsGodotDictionary();
            int slot = primitive["texture_slot"].AsInt32();
            if (slot < 0)
                continue;
            var atlas = _atlases[slot].AsGodotDictionary();
            var uv = ScreenAssets.Rect(atlas["xywh"].AsGodotArray()[primitive["uv_ref"].AsInt32()]);
            if (!uv.HasArea())
                continue;
            var rect = ScreenAssets.Rect(primitive["local_xywh"]);
            host.AddChild(new Sprite2D
            {
                Centered = false,
                Texture = _textures[slot],
                RegionEnabled = true,
                RegionFilterClipEnabled = true,
                RegionRect = uv,
                Position = rect.Position,
                Scale = rect.Size / uv.Size
            });
        }
    }

    private static bool IsLocked(int index) => index is 2 or 3 or 4 or 6;

    private void CreateBanner(int index)
    {
        int row = index / 4;
        var origin = ShapeRect(66, row).Position + new Vector2(ShapeRect(68, row).Size.X * (index % 4), 0);
        var banner = new Node2D { Name = Entries[index], Position = origin };
        _banners.AddChild(banner);
        var hit = ShapeRect(row == 0 ? 24 : 43);
        _hits[index] = new Rect2(hit.Position + origin, hit.Size);

        AddShape(banner, row == 0 ? 1 : 32);
        if (IsLocked(index))
        {
            AddShape(banner, row == 0 ? 30 : 48);
            return;
        }

        AddShape(banner, row == 0 ? 5 - index : 33);
        AddShape(banner, row == 0 ? 6 + index : 41 - index);
        var caption = new Node2D { Position = origin + ShapeRect(67, 1 - row).Position };
        _captions.AddChild(caption);
        AddShape(caption, 49);
        AddShape(caption, 59 - index);
        caption.SetMeta("source_text", _titles[index]);
        string path = $"res://screens/main_menu/labels/{LanguageCode}_{Entries[index]}.png";
        var texture = ScreenAssets.Png(path);
        if (texture == null)
        {
            GD.PushError("Missing original menu label: " + path);
            return;
        }
        var box = ShapeRect(65);
        caption.AddChild(new Sprite2D
        {
            Centered = false,
            Texture = texture,
            Position = box.Position + new Vector2(0, (box.Size.Y - texture.GetHeight()) * 0.5f)
        });
    }

    private void ShowSelection()
    {
        for (int i = 0; i < Entries.Length; i++)
            _banners.GetChild<Node2D>(i).Visible = i != _selected || IsLocked(i);
        _selection.Visible = !IsLocked(_selected);
        if (_selection.Visible)
        {
            _selection.Position = _banners.GetChild<Node2D>(_selected).Position;
            _selection.ShowRoot("MAID_MAINMENU_BANNER_" + Entries[_selected].ToUpperInvariant());
            _selection.Play();
        }
    }

    private void Select(int index)
    {
        if (_selected == index)
            return;
        _selected = index;
        ShowSelection();
        EmitSignal(SignalName.SelectionChanged);
    }

    private void Activate()
    {
        if (IsLocked(_selected))
            EmitSignal(SignalName.UnavailableRequested);
        else
            EmitSignal(SignalName.EntryRequested, new StringName(Entries[_selected]));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;
        if (@event is InputEventMouse mouse)
        {
            var point = ((InputEventMouse)MakeInputLocal(mouse)).Position;
            int hit = System.Array.FindIndex(_hits, rect => rect.HasPoint(point));
            if (hit >= 0)
                Select(hit);
            if (mouse is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
                return;
            if (button.Pressed)
                _pressed = hit;
            else
            {
                int wasPressed = _pressed;
                _pressed = -1;
                if (hit >= 0 && hit == wasPressed)
                    Activate();
            }
        }
        else if (@event.IsActionPressed("ui_accept"))
            Activate();
        else if (@event.IsActionPressed("ui_cancel"))
            EmitSignal(SignalName.BackRequested);
        else if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right"))
            Select((_selected & 4) + Mathf.PosMod(_selected % 4 + (@event.IsActionPressed("ui_left") ? -1 : 1), 4));
        else if (@event.IsActionPressed("ui_up") || @event.IsActionPressed("ui_down"))
            Select(_selected ^ 4);
        else
            return;
        GetViewport().SetInputAsHandled();
    }
}
