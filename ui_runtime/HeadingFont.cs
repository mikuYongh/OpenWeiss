using Godot;
using System.Collections.Generic;

namespace WsoGodot.UiRuntime;

/// <summary>Proportional display type from the per-language glyph table. Coordinates are in the 1920×1080 canvas.</summary>
public sealed class HeadingFont
{
    private static readonly Dictionary<string, HeadingFont> Cache = new();
    private readonly Dictionary<char, Rect2> _regions = new();
    private readonly Texture2D _atlas;
    private readonly Font _body;
    private readonly float _em;
    private readonly float _center;

    public static HeadingFont For(string locale)
    {
        if (!Cache.TryGetValue(locale, out var font))
            Cache[locale] = font = new HeadingFont(locale);
        return font;
    }

    private HeadingFont(string locale)
    {
        const string dir = "res://screens/fight/presentation/";
        _body = OfficialFont.GetGothic(locale);
        _atlas = GD.Load<Texture2D>($"{dir}font_{locale}.png");
        var data = Json.ParseString(FileAccess.GetFileAsString($"{dir}{locale}.json")).AsGodotDictionary();
        foreach (var kv in data["glyphs"].AsGodotDictionary())
        {
            var key = kv.Key.AsString();
            var rect = kv.Value.AsGodotArray();
            if (key.Length == 1 && rect.Count == 4)
                _regions[key[0]] = new Rect2(rect[0].AsSingle(), rect[1].AsSingle(), rect[2].AsSingle(), rect[3].AsSingle());
        }
        // Every atlas cell is 60 high. The CJK faces fill more of the em than the Latin capitals.
        (_em, _center) = locale switch
        {
            "zh-CN" => (46f, 28f), "ko" => (43f, 29f), "ja" => (44f, 30f), _ => (32f, 32f)
        };
    }

    public bool Covers(string text)
    {
        foreach (var c in text)
            if (c != ' ' && !_regions.ContainsKey(c)) return false;
        return _atlas != null;
    }

    public void Draw(CanvasItem host, Rect2 box, string text, Color tint, bool center = false, float widthScale = 1f)
    {
        if (string.IsNullOrEmpty(text) || box.Size.X <= 0 || box.Size.Y <= 0) return;
        if (!Covers(text))
        {
            OfficialFont.DrawInBox(host, _body, box, text, tint, center ? HorizontalAlignment.Center : HorizontalAlignment.Left);
            return;
        }
        float width = 0;
        foreach (char c in text) width += c == ' ' ? 14f : _regions[c].Size.X;
        float sy = box.Size.Y / _em;
        float sx = Mathf.Min(sy * widthScale, box.Size.X / width);
        float x = box.Position.X + (center ? (box.Size.X - width * sx) * 0.5f : 0f);
        float y = box.GetCenter().Y - _center * sy;
        foreach (char c in text)
        {
            if (c == ' ') { x += 14f * sx; continue; }
            var uv = _regions[c];
            host.DrawTextureRectRegion(_atlas, new Rect2(x, y, uv.Size.X * sx, uv.Size.Y * sy), uv, tint);
            x += uv.Size.X * sx;
        }
    }
}
