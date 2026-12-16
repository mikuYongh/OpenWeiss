using Godot;
using Godot.Collections;
using FileAccess = Godot.FileAccess;

namespace WsoGodot.Screens.Language;

public partial class LanguageScreen : Node2D
{
    [Signal] public delegate void LanguageConfirmedEventHandler(string code);
    [Signal] public delegate void SelectionChangedEventHandler();

    internal static readonly string[] Codes = ["ja", "en", "zh-CN", "ko", "es"];
    private static readonly Rect2 Row = new(246, 436, 1430, 95);
    private static readonly Rect2 Confirm = new(864, 805, 182, 61);

    public string LanguageCode { get; set; } = "en";

    private readonly Sprite2D[] _sparks = new Sprite2D[4];
    private Sprite2D _value;
    private int _choice;
    private double _elapsed;
    private bool _confirmed;

    internal static Texture2D ValueArt(string code) => ScreenAssets.Png($"res://screens/language/{code}.png");

    public override void _Ready()
    {
        _value = GetNode<Sprite2D>("Value");
        for (int i = 0; i < _sparks.Length; i++)
            _sparks[i] = GetNode<Sprite2D>($"Focus/Spark{i}");
        _choice = System.Array.IndexOf(Codes, LanguageCode);
        if (_choice < 0)
            _choice = 1;
        ShowChoice();
    }

    private void ShowChoice()
    {
        _value.Texture = ValueArt(Codes[_choice]);
        _value.Scale = new Vector2(104f / ValueArt("en").GetWidth(), 33f / 34f);
        _value.Position = new Vector2(1386f - _value.Texture.GetWidth() * _value.Scale.X * 0.5f, _value.Position.Y);
    }

    private void Step(int direction)
    {
        _choice = Mathf.PosMod(_choice + direction, Codes.Length);
        ShowChoice();
        EmitSignal(SignalName.SelectionChanged);
    }

    private void ConfirmChoice()
    {
        _confirmed = true;
        EmitSignal(SignalName.LanguageConfirmed, Codes[_choice]);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_confirmed)
            return;

        if (@event.IsActionPressed("ui_left"))
            Step(-1);
        else if (@event.IsActionPressed("ui_right"))
            Step(1);
        else if (@event.IsActionPressed("ui_accept"))
            ConfirmChoice();
        else if (ScreenAssets.IsLeftClick(@event))
        {
            var point = ((InputEventMouse)MakeInputLocal(@event)).Position;
            if (Confirm.HasPoint(point))
                ConfirmChoice();
            else if (Row.HasPoint(point) && Mathf.Abs(point.X - 1155f) < 40f)
                Step(-1);
            else if (Row.HasPoint(point) && Mathf.Abs(point.X - 1617f) < 40f)
                Step(1);
            else
                return;
        }
        else
            return;

        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        for (int i = 0; i < _sparks.Length; i++)
        {
            float phase = (float)Mathf.PosMod(_elapsed * 0.12 + i * 0.23, 1.0);
            _sparks[i].Position = new Vector2(231f + phase * 1430f, i % 2 == 0 ? 421f : 514f);
            _sparks[i].Modulate = new Color(_sparks[i].Modulate, Mathf.Pow(Mathf.Sin(phase * Mathf.Pi), 2f));
        }
    }
}

internal static class ScreenAssets
{
    internal static Variant GetValueOrDefault(this Dictionary table, Variant key, Variant fallback) =>
        table.TryGetValue(key, out var value) ? value : fallback;

    internal static Variant ReadJson(string path) => Json.ParseString(FileAccess.GetFileAsString(path));
    internal static Dictionary ReadTable(string path) => ReadJson(path).AsGodotDictionary();

    internal static Texture2D Png(string path, bool rawFirst = false)
    {
        if (!rawFirst && ResourceLoader.Exists(path, "Texture2D"))
        {
            var texture = ResourceLoader.Load<Texture2D>(path);
            if (texture != null)
                return texture;
        }

        if (FileAccess.FileExists(path))
        {
            using var image = new Image();
            if (image.LoadPngFromBuffer(FileAccess.GetFileAsBytes(path)) == Error.Ok)
                return ImageTexture.CreateFromImage(image);
        }

        return rawFirst && ResourceLoader.Exists(path, "Texture2D")
            ? ResourceLoader.Load<Texture2D>(path)
            : null;
    }

    internal static Rect2 Rect(Variant value)
    {
        var data = value.AsGodotArray();
        return new Rect2(data[0].AsSingle(), data[1].AsSingle(), data[2].AsSingle(), data[3].AsSingle());
    }

    internal static Vector2 Point(Variant value)
    {
        var data = value.AsGodotArray();
        return new Vector2(data[0].AsSingle(), data[1].AsSingle());
    }

    internal static bool IsLeftClick(InputEvent @event) =>
        @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };
}
