using System.Collections.Generic;
using Godot;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.Tutorial;

public partial class ArtNode : Node2D
{
    public const string Dir = "res://screens/tutorial/art/";
    private static readonly Dictionary<string, Texture2D> TextureCache = new();
    protected static Font UiFont;

    protected readonly List<(string text, Vector2 pos, int size, float width, HorizontalAlignment align)> Captions = new();
    protected Color Ink = Colors.White;

    public static void UseLanguage(string code)
    {
        UiFont = OfficialFont.GetGothic(code);
    }

    public static Texture2D LoadArt(string path)
    {
        if (!TextureCache.TryGetValue(path, out var tex))
        {
            if (ResourceLoader.Exists(path, "Texture2D"))
                tex = ResourceLoader.Load<Texture2D>(path);
            else if (FileAccess.FileExists(path))
            {
                var img = new Image();
                var bytes = FileAccess.GetFileAsBytes(path);
                bool ok = path.EndsWith(".webp") ? img.LoadWebpFromBuffer(bytes) == Error.Ok : img.LoadPngFromBuffer(bytes) == Error.Ok;
                if (ok) tex = ImageTexture.CreateFromImage(img);
            }
            TextureCache[path] = tex;
        }
        return tex;
    }

    public Sprite2D AddSprite(string path, Rect2 rect)
    {
        var tex = LoadArt(path);
        var item = new Sprite2D { Texture = tex, Centered = false, Position = rect.Position };
        if (tex != null && tex.GetWidth() > 0 && tex.GetHeight() > 0)
            item.Scale = rect.Size / tex.GetSize();
        AddChild(item);
        return item;
    }

    public Sprite2D AddArrow(Vector2 at, float angle, Vector2? extent = null)
    {
        var ext = extent ?? new Vector2(40, 40);
        var icon = AddSprite(Dir + "arrow.png", new Rect2(at, ext));
        icon.Centered = true;
        icon.Rotation = angle;
        return icon;
    }

    public void TextAt(string value, Vector2 at, int size, float width, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        Captions.Add((value, at, size, width, alignment));
        QueueRedraw();
    }

    public override void _Draw()
    {
        UiFont ??= OfficialFont.GetGothic("en");
        if (UiFont == null) return;
        foreach (var (text, pos, size, width, align) in Captions)
        {
            if (Ink == Colors.White)
                DrawMultilineStringOutline(UiFont, pos, text, align, width, size, -1, 3, new Color("232531"));
            DrawMultilineString(UiFont, pos, text, align, width, size, -1, Ink);
        }
    }
}
