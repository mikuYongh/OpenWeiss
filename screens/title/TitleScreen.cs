using System.Collections.Generic;
using Godot;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.Title;

public partial class TitleScreen : Node2D
{
    [Signal] public delegate void StartRequestedEventHandler();
    [Signal] public delegate void OptionsRequestedEventHandler();
    [Signal] public delegate void QuitRequestedEventHandler();
    [Signal] public delegate void ReturnedToGridEventHandler();
    [Signal] public delegate void SelectionChangedEventHandler();
    [Signal] public delegate void NewGameConfirmedEventHandler();
    [Signal] public delegate void GridAcceptedEventHandler();
    [Signal] public delegate void GridOpenedEventHandler();
    [Signal] public delegate void UnavailableRequestedEventHandler();

    public string LanguageCode { get; set; } = "zh-CN";
    public bool ResumeOptions { get; set; }
    public bool HasLoadableSave { get; set; }

    private const string ConfirmDir = "res://screens/title/confirm/";
    private const string Layouts = "res://original/layouts/";
    private const string Atlases = "res://original/atlases";
    private const float FrameRate = 60f;
    private static readonly Rect2[] ConfirmButtons = [new(681, 648, 258, 68), new(982, 648, 258, 68)];

    private sealed record Row(int Item, Rect2 Rect, Node2D Root, Sprite2D[] Sprites);
    private readonly List<Row> _rows = new();
    private readonly List<GtsfScene> _layers = new();
    private readonly Sprite2D[] _confirmMarks = new Sprite2D[2];
    private readonly Sprite2D[] _confirmLabels = new Sprite2D[2];
    private Node2D _grid;
    private Node2D _confirmation;
    private int _confirmationFocus;
    private int _selected;
    private float _elapsedFrames;
    private float _gridFrame;
    private float _focusStarted;
    private bool _waiting;
    private bool _leaving;

    public override void _Ready()
    {
        var template = GD.Load<PackedScene>("res://ui_runtime/gtsf_scene.tscn");
        (string File, string Root)[] specs =
        [
            ("title.json", "MAID_TITLE_V2_IN"),
            ($"title-{LanguageCode}.json", "MAID_TITLE_LANG_V1_IN"),
            ($"trial-title-{LanguageCode}.json", "MAID_TRIAL_TITLE_LANG_IN"),
            ($"title-{LanguageCode}.json", "MAID_TITLE_LANG_PRESS_V1_IN")
        ];
        foreach (var (file, root) in specs)
        {
            var layer = template.Instantiate<GtsfScene>();
            AddChild(layer);
            if (layer.LoadInterface(Layouts + file, Atlases) != Error.Ok || layer.ShowRoot(root) != Error.Ok)
            {
                SetProcess(false);
                return;
            }

            _layers.Add(layer);
        }

        BuildGrid();
        if (ResumeOptions)
        {
            _elapsedFrames = 100f;
            OpenGrid(true);
        }
    }

    public override void _Process(double delta)
    {
        if (_layers.Count != 4)
            return;
        _elapsedFrames += (float)delta * FrameRate;
        if (!_waiting && _elapsedFrames >= 36f)
        {
            _waiting = true;
            _layers[0].ShowRoot("MAID_TITLE_V2_WAIT");
        }

        _layers[0].SetFrame(_waiting ? (_elapsedFrames - 36f) % 200f : _elapsedFrames);
        _layers[1].SetFrame(Mathf.Min(_elapsedFrames, 60f));
        _layers[2].SetFrame(Mathf.Min(_elapsedFrames, 60f));
        if (_grid.Visible)
        {
            _gridFrame += (float)delta * FrameRate;
            UpdateRows();
        }
        else
            _layers[3].SetFrame(_elapsedFrames % 150f);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_leaving || _layers.Count != 4)
            return;
        if (_confirmation != null)
        {
            ConfirmationInput(@event);
            return;
        }
        if (!_grid.Visible)
        {
            if (@event is InputEventKey { Pressed: true, Echo: false } or
                InputEventMouseButton { Pressed: true } or InputEventJoypadButton { Pressed: true })
            {
                GetViewport().SetInputAsHandled();
                OpenGrid(false);
            }
            return;
        }
        if (@event is InputEventMouse mouse && (mouse is InputEventMouseMotion || ScreenAssets.IsLeftClick(mouse)))
        {
            var point = ((InputEventMouse)MakeInputLocal(mouse)).Position;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].Rect.HasPoint(point))
                    continue;
                Select(i);
                if (mouse is InputEventMouseButton)
                    Accept();
                GetViewport().SetInputAsHandled();
                return;
            }
            return;
        }
        if (@event.IsActionPressed("ui_up") || @event.IsActionPressed("ui_down"))
            Select(Mathf.PosMod(_selected + (@event.IsActionPressed("ui_down") ? 1 : -1), _rows.Count));
        else if (@event.IsActionPressed("ui_accept"))
            Accept();
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    private void BuildGrid()
    {
        var layout = ScreenAssets.ReadTable(Layouts + $"title-{LanguageCode}.json");
        var baseLayout = ScreenAssets.ReadTable(Layouts + "title.json");
        var primitives = baseLayout["shapes"].AsGodotArray()[0].AsGodotDictionary()["primitives"].AsGodotArray();
        var bounds = ScreenAssets.Rect(primitives[2].AsGodotDictionary()["local_xywh"]);
        var gap = ScreenAssets.Rect(primitives[3].AsGodotDictionary()["local_xywh"]);
        var atlas = layout["atlases"].AsGodotArray()[0].AsGodotDictionary();
        var uvRects = atlas["xywh"].AsGodotArray();
        var texture = ScreenAssets.Png($"{Atlases}/{atlas["stem"]}.png");
        var shapes = layout["shapes"].AsGodotArray();
        _grid = new Node2D { Visible = false };
        AddChild(_grid);
        foreach (int item in new[] { 0, 1, 2, 4 })
        {
            if (item == 1 && !HasLoadableSave)
                continue;
            var root = new Node2D();
            _grid.AddChild(root);
            var sprites = new Sprite2D[3];
            for (int state = 0; state < sprites.Length; state++)
            {
                var shape = shapes[7 + item * 3 + state].AsGodotDictionary();
                var primitive = shape["primitives"].AsGodotArray()[1].AsGodotDictionary();
                var local = ScreenAssets.Point(primitive["local_xywh"]);
                var sprite = new Sprite2D
                {
                    Centered = false,
                    Texture = texture,
                    RegionEnabled = true,
                    RegionFilterClipEnabled = true,
                    RegionRect = ScreenAssets.Rect(uvRects[primitive["uv_ref"].AsInt32()]),
                    Position = local
                };
                if (state == 2)
                {
                    sprite.Position = ScreenAssets.Point(shape["pair_raw"]);
                    sprite.Offset = local - sprite.Position;
                }
                root.AddChild(sprite);
                sprites[state] = sprite;
            }

            var rect = new Rect2(bounds.Position + Vector2.Down * (_rows.Count * (bounds.Size.Y + gap.Size.Y)), bounds.Size);
            _rows.Add(new Row(item, rect, root, sprites));
        }
    }

    private void OpenGrid(bool restoring)
    {
        _gridFrame = restoring ? 64f : 0f;
        _selected = (HasLoadableSave ? 1 : 0) + (restoring ? 1 : 0);
        _grid.Show();
        _layers[3].Hide();
        UpdateRows();
        if (!restoring)
            EmitSignal(SignalName.GridOpened);
    }

    private void UpdateRows()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            float t = Mathf.Clamp((_gridFrame - i * 2f) / 10f, 0f, 1f);
            row.Root.Position = row.Rect.Position + new Vector2(0, 50f * (1f - t));
            row.Root.Modulate = new Color(Colors.White, t);
            row.Sprites[0].Visible = i != _selected;
            row.Sprites[1].Visible = i == _selected;
            var pulse = row.Sprites[2];
            float frame = Mathf.Clamp(_gridFrame - _focusStarted, 0f, 40f);
            float decay = Mathf.Clamp((frame - 6f) / 34f, 0f, 1f);
            pulse.Visible = i == _selected && frame < 40f;
            pulse.Modulate = new Color(Colors.White, (3277f / 4096f) * Mathf.Min(frame / 6f, 1f) * (1f - decay));
            pulse.Scale = Vector2.One * Mathf.Lerp(1f, 4915f / 4096f, decay);
        }
    }

    private void Select(int index)
    {
        if (_selected == index)
            return;
        _selected = index;
        _focusStarted = _gridFrame;
        UpdateRows();
        EmitSignal(SignalName.SelectionChanged);
    }

    private void Accept()
    {
        EmitSignal(SignalName.GridAccepted);
        switch (_rows[_selected].Item)
        {
            case 0 when HasLoadableSave: OpenConfirmation(); break;
            case 0:
            case 1: LeaveVia(SignalName.StartRequested); break;
            case 2: LeaveVia(SignalName.OptionsRequested); break;
            case 4: LeaveVia(SignalName.QuitRequested); break;
        }
    }

    private void LeaveVia(StringName signal)
    {
        if (GetSignalConnectionList(signal).Count == 0)
            return;
        _leaving = true;
        EmitSignal(signal);
    }

    private Sprite2D ConfirmationSprite(string name, Vector2 position, bool centered = false)
    {
        var sprite = new Sprite2D
        {
            Centered = centered,
            Position = position,
            Texture = ScreenAssets.Png(ConfirmDir + name + ".png")
        };
        _confirmation.AddChild(sprite);
        return sprite;
    }

    private void OpenConfirmation()
    {
        _confirmation = new Node2D { Modulate = new Color(Colors.White, 0f) };
        AddChild(_confirmation);
        _confirmation.AddChild(new Polygon2D
        {
            Polygon = [new(0, 0), new(1920, 0), new(1920, 1080), new(0, 1080)],
            Color = new Color(0f, 0f, 0f, 127f / 255f)
        });
        ConfirmationSprite("window", new Vector2(493, 280));
        ConfirmationSprite(LanguageCode, new Vector2(600, 423));
        _confirmationFocus = 1;
        for (int i = 0; i < ConfirmButtons.Length; i++)
        {
            var box = ConfirmButtons[i];
            ConfirmationSprite("button", box.Position);
            _confirmMarks[i] = ConfirmationSprite("focus", box.Position);
            _confirmLabels[i] = ConfirmationSprite(LanguageCode + (i == 0 ? "_yes" : "_no"), box.GetCenter(), true);
        }
        UpdateConfirmationFocus();
        CreateTween().TweenProperty(_confirmation, "modulate:a", 1f, 6f / FrameRate);
    }

    private void UpdateConfirmationFocus()
    {
        for (int i = 0; i < ConfirmButtons.Length; i++)
        {
            bool focused = i == _confirmationFocus;
            _confirmMarks[i].Visible = focused;
            _confirmLabels[i].Modulate = focused ? OfficialWindow.InkDark : Colors.White;
        }
    }

    private void ConfirmationInput(InputEvent @event)
    {
        int choice = -1;
        int focus = _confirmationFocus;
        if (@event.IsActionPressed("ui_cancel"))
            choice = 1;
        else if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right"))
            focus = 1 - focus;
        else if (@event.IsActionPressed("ui_accept"))
            choice = focus;
        else if (@event is InputEventMouse mouse)
        {
            var point = ((InputEventMouse)MakeInputLocal(mouse)).Position;
            for (int i = 0; i < ConfirmButtons.Length; i++)
            {
                if (!ConfirmButtons[i].HasPoint(point))
                    continue;
                focus = i;
                if (ScreenAssets.IsLeftClick(mouse))
                    choice = i;
                break;
            }
        }
        else
            return;
        GetViewport().SetInputAsHandled();

        if (focus != _confirmationFocus)
        {
            _confirmationFocus = focus;
            UpdateConfirmationFocus();
            EmitSignal(SignalName.SelectionChanged);
        }
        if (choice < 0)
            return;
        _confirmation.Hide();
        _confirmation.QueueFree();
        _confirmation = null;
        if (choice == 1)
            EmitSignal(SignalName.ReturnedToGrid);
        else
            LeaveVia(SignalName.NewGameConfirmed);
    }
}
