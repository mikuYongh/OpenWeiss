using Godot;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.DeckSelect;

public partial class DeckBars : Node2D
{
    [Export] public Texture2D TitlePlate { get; set; }
    [Export] public Texture2D CountPlate { get; set; }
    [Export] public Texture2D FilterPlate { get; set; }
    [Export] public Texture2D FooterPlate { get; set; }

    internal static readonly Rect2 FilterButton = new(1628, 42, 175, 60);
    internal static readonly Rect2 BackButton = new(1714, 1015, 206, 65);
    private static readonly Texture2D Gamepad = GD.Load<Texture2D>("res://screens/fight/presentation/gamepad.png");
    private string _locale;
    private string _title, _filter, _help, _back;
    private int _count;

    internal void SetLanguage(string locale, Godot.Collections.Dictionary labels)
    {
        _locale = locale;
        _title = labels["title"].AsString();
        _filter = labels["filter"].AsString();
        _help = labels["help"].AsString();
        _back = labels["back"].AsString();
        QueueRedraw();
    }

    internal void SetCount(int count)
    {
        _count = count;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_locale == null) return;
        var body = OfficialFont.GetGothic(_locale);
        var latin = OfficialFont.GetGothic("en");
        DrawFrame();
        // The artwork already contains English text. Sample blank bands along
        // the gradient axis, retaining the original endcaps, icons and shadow.
        DrawTextureRectRegion(TitlePlate, new Rect2(0, 0, 68, 86), new Rect2(0, 0, 68, 86));
        DrawTextureRectRegion(TitlePlate, new Rect2(68, 0, 300, 64), new Rect2(68, 1, 300, 6));
        DrawTextureRectRegion(TitlePlate, new Rect2(68, 64, 300, 22), new Rect2(68, 64, 300, 22));
        DrawTextureRectRegion(TitlePlate, new Rect2(368, 0, 217, 86), new Rect2(368, 0, 217, 86));
        HeadingFont.For(_locale).Draw(this, new Rect2(75, 20.5f, 333, 27), _title, new Color("c4c4c5"));

        DrawTextureRectRegion(CountPlate, new Rect2(0, 90, 68, 54), new Rect2(0, 0, 68, 54));
        DrawTextureRectRegion(CountPlate, new Rect2(68, 90, 400, 54), new Rect2(68, 0, 400, 4));
        DrawSetTransform(new Vector2(82, 114), 0, new Vector2(1, 1.27f));
        OfficialFont.DrawInBox(this, latin, new Rect2(0, -24.5f, 200, 49), $"{_count}/200", new Color("52545c"), HorizontalAlignment.Left);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);

        DrawFilterButton(body, latin);
        DrawTextureRectRegion(FooterPlate, new Rect2(0, 1015, 1920, 65), new Rect2(780, 0, 128, 65));
        OfficialFont.DrawInBox(this, body, new Rect2(43, 1029, 1580, 38), _help, Colors.White, HorizontalAlignment.Left);
        DrawLine(new Vector2(1715, 1072), new Vector2(1760, 1022), new Color("8b8d90"), 1.5f, true);
        DrawTextureRectRegion(Gamepad, new Rect2(1760, 1032, 30, 30), new Rect2(40, 52, 39, 40));
        OfficialFont.DrawInBox(this, body, new Rect2(1807, 1033, 104, 29), _back, Colors.White, HorizontalAlignment.Left);
    }

    private void DrawFilterButton(Font body, Font latin)
    {
        var origin = FilterButton.Position;
        for (int i = 12; i > 0; i--)
            DrawRect(new Rect2(origin + new Vector2(5, 7), FilterButton.Size).Grow(i), new Color(0.05f, 0.07f, 0.12f, 0.035f));
        DrawTextureRectRegion(FilterPlate, new Rect2(origin, new Vector2(8, 60)), new Rect2(0, 0, 8, 60));
        DrawTextureRectRegion(FilterPlate, new Rect2(1636, 42, 159, 60), new Rect2(36, 0, 10, 60));
        DrawTextureRectRegion(FilterPlate, new Rect2(1795, 42, 8, 60), new Rect2(167, 0, 8, 60));

        // Left shoulder keycap and the three faders on the original button.
        DrawPolyline([new(1650, 61), new(1670, 61), new(1670, 83), new(1644, 83), new(1644, 67)], Colors.White, 1.6f, true);
        DrawArc(new Vector2(1650, 67), 6, Mathf.Pi, 1.5f * Mathf.Pi, 10, Colors.White, 1.6f, true);
        OfficialFont.DrawInBox(this, latin, new Rect2(1646, 61, 22, 22), "L", Colors.White);
        void Slider(float y, float x, Color color)
        {
            DrawRect(new Rect2(1687, y - 2, 34, 4), color);
            DrawRect(new Rect2(x - 2, y - 6, 4, 12), color);
        }
        Slider(61, 1713, new Color("bfc2c9"));
        Slider(72, 1696, new Color("e5e6e8"));
        Slider(83, 1707, new Color("bec1c7"));
        OfficialFont.DrawInBox(this, body, new Rect2(1728, 57, 69, 30), _filter, Colors.White, HorizontalAlignment.Left);
    }

    private void DrawFrame()
    {
        var border = new Color(1, 1, 1, 0.17f);
        DrawRect(new Rect2(30.5f, 30.5f, 1859, 1019), border, false, 1);
        DrawRect(new Rect2(38.5f, 38.5f, 1843, 1003), new Color(border, 0.10f), false, 1);
        var line = new Color(0.13f, 0.19f, 0.29f, 0.22f);
        foreach (int dy in new[] { 0, 9 })
        {
            DrawLine(new Vector2(0, 312 + dy), new Vector2(410, dy), line, 1f, true);
            DrawLine(new Vector2(1920, 756 + dy), new Vector2(1510, 1068 + dy), line, 1f, true);
            DrawLine(new Vector2(1496, dy), new Vector2(1920, 322 + dy), line, 1f, true);
            DrawLine(new Vector2(0, 756 + dy), new Vector2(410, 1068 + dy), line, 1f, true);
        }
    }
}
