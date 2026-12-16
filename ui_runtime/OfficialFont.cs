using System;
using System.Collections.Generic;
using Godot;

namespace WsoGodot.UiRuntime;

public enum NumStyle
{
    GoldItalicLarge,    // num_base shapes 201..210 (VS diamond & Battle Clash highlighted power)
    SilverItalicLarge,  // num_base shapes 211..220 (VS diamond & Battle Clash normal power)
    WhiteOutlineMedium, // num_base shapes 0..9     (Zone counters & card power normal)
    GoldOutlineMedium,  // num_base shapes 252..261 (Card power buffed)
    WhiteCompact,       // num_base shapes 55..64   (Soul / Level normal)
    GoldCompact,        // num_base shapes 23..32   (Soul / Level buffed)
    BlueCompact,        // num_base shapes 242..251 (Blue buffed compact)
    RedCompact          // num_base shapes 69..78   (Debuffed red)
}

/// <summary>
/// Unified official font & metallic numeric glyph renderer:
/// - Gothic FontM / FontL pages loaded safely from screens/story/original/font (resilient to fresh --import)
/// - Official num_base_8888.png metallic digit sprites with exact UVs from num_base.json
/// </summary>
public static class OfficialFont
{
    private const string FontDir = "res://screens/story/original/font/";
    private const string NumAtlasPath = "res://screens/fight/presentation/num_base_8888.png";

    private static readonly Dictionary<string, Font> UiFonts = new();
    private static Texture2D _numAtlas;

    // Exact verified UVs from num_base.json (0..9 for each style)
    private static readonly Dictionary<NumStyle, Rect2[]> DigitUvs = new()
    {
        [NumStyle.GoldItalicLarge] = new[]
        {
            new Rect2(199, 277, 57, 69), new Rect2(838, 81, 47, 67), new Rect2(699, 183, 60, 68),
            new Rect2(637, 183, 60, 68), new Rect2(670, 90, 59, 67), new Rect2(885, 183, 59, 68),
            new Rect2(58, 372, 55, 69),  new Rect2(317, 277, 56, 68), new Rect2(548, 90, 59, 69),
            new Rect2(1, 372, 55, 69)
        },
        [NumStyle.SilverItalicLarge] = new[]
        {
            new Rect2(258, 277, 57, 69), new Rect2(887, 81, 47, 67), new Rect2(823, 183, 60, 68),
            new Rect2(761, 183, 60, 68), new Rect2(731, 90, 59, 67), new Rect2(946, 183, 59, 68),
            new Rect2(172, 372, 55, 69), new Rect2(375, 277, 56, 68), new Rect2(609, 90, 59, 69),
            new Rect2(115, 372, 55, 69)
        },
        [NumStyle.WhiteOutlineMedium] = new[]
        {
            new Rect2(229, 372, 32, 46), new Rect2(643, 277, 28, 44), new Rect2(433, 372, 32, 45),
            new Rect2(503, 277, 33, 45), new Rect2(573, 277, 33, 44), new Rect2(467, 372, 32, 45),
            new Rect2(263, 372, 32, 46), new Rect2(569, 372, 31, 45), new Rect2(297, 372, 32, 46),
            new Rect2(433, 277, 33, 46)
        },
        [NumStyle.GoldOutlineMedium] = new[]
        {
            new Rect2(331, 372, 32, 46), new Rect2(673, 277, 28, 44), new Rect2(501, 372, 32, 45),
            new Rect2(538, 277, 33, 45), new Rect2(608, 277, 33, 44), new Rect2(535, 372, 32, 45),
            new Rect2(365, 372, 32, 46), new Rect2(602, 372, 31, 45), new Rect2(399, 372, 32, 46),
            new Rect2(468, 277, 33, 46)
        },
        [NumStyle.WhiteCompact] = new[]
        {
            new Rect2(763, 46, 25, 31), new Rect2(920, 46, 22, 31), new Rect2(790, 46, 25, 31),
            new Rect2(487, 325, 23, 33), new Rect2(924, 372, 26, 31), new Rect2(682, 46, 25, 32),
            new Rect2(709, 46, 25, 32), new Rect2(817, 46, 25, 31), new Rect2(870, 46, 24, 31),
            new Rect2(869, 372, 25, 33)
        },
        [NumStyle.GoldCompact] = new[]
        {
            new Rect2(682, 1, 31, 39),  new Rect2(433, 325, 25, 37), new Rect2(737, 277, 31, 38),
            new Rect2(935, 277, 30, 38), new Rect2(880, 1, 32, 37),  new Rect2(967, 277, 30, 38),
            new Rect2(770, 277, 31, 38), new Rect2(635, 372, 29, 38), new Rect2(715, 1, 31, 39),
            new Rect2(748, 1, 31, 39)
        },
        [NumStyle.BlueCompact] = new[]
        {
            new Rect2(781, 1, 31, 39),  new Rect2(460, 325, 25, 37), new Rect2(803, 277, 31, 38),
            new Rect2(836, 277, 31, 38), new Rect2(914, 1, 32, 37),  new Rect2(869, 277, 31, 38),
            new Rect2(902, 277, 31, 38), new Rect2(666, 372, 29, 38), new Rect2(814, 1, 31, 39),
            new Rect2(847, 1, 31, 39)
        },
        [NumStyle.RedCompact] = new[]
        {
            new Rect2(952, 372, 25, 31), new Rect2(896, 46, 22, 31), new Rect2(979, 372, 25, 31),
            new Rect2(999, 277, 23, 33), new Rect2(896, 372, 26, 31), new Rect2(628, 46, 25, 32),
            new Rect2(655, 46, 25, 32), new Rect2(736, 46, 25, 31), new Rect2(844, 46, 24, 31),
            new Rect2(842, 372, 25, 33)
        }
    };

    private static readonly Rect2 UvSlashMedium = new(25, 443, 27, 52);
    private static readonly Rect2 UvCxSmall = new(936, 122, 40, 24);
    private static readonly Rect2 UvDashCompact = new(507, 164, 19, 12);

    public static Font GetGothic(string languageCode)
    {
        string tag = languageCode is "zh-CN" or "ko" ? languageCode : "default";
        if (UiFonts.TryGetValue(tag, out var cached) && cached != null)
            return cached;

        var fv = new FontVariation();
        fv.BaseFont = LoadFnt(tag);
        var fallbacks = new Godot.Collections.Array<Font>();
        foreach (var fb in new[] { "default", "zh-CN", "ko" })
        {
            if (fb != tag)
            {
                var f = LoadFnt(fb);
                if (f != null)
                    fallbacks.Add(f);
            }
        }
        fv.Fallbacks = fallbacks;
        UiFonts[tag] = fv;
        return fv;
    }

    private static Font LoadFnt(string tag)
    {
        string path = $"{FontDir}font-{tag}.fnt";
        if (ResourceLoader.Exists(path))
            return ResourceLoader.Load<Font>(path);
        return null;
    }

    public static Texture2D NumAtlas()
    {
        if (_numAtlas != null)
            return _numAtlas;
        if (ResourceLoader.Exists(NumAtlasPath, "Texture2D"))
            _numAtlas = ResourceLoader.Load<Texture2D>(NumAtlasPath);
        if (_numAtlas == null && FileAccess.FileExists(NumAtlasPath))
        {
            var img = new Image();
            if (img.LoadPngFromBuffer(FileAccess.GetFileAsBytes(NumAtlasPath)) == Error.Ok)
                _numAtlas = ImageTexture.CreateFromImage(img);
        }
        return _numAtlas;
    }

    public static float MeasureNumber(string text, NumStyle style, float height)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;
        var uvs = DigitUvs[style];
        float refH = uvs[0].Size.Y;
        float scale = height / refH;
        float overlap = style is NumStyle.GoldItalicLarge or NumStyle.SilverItalicLarge ? -15f : -2f;
        float w = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= '0' && c <= '9')
                w += (uvs[c - '0'].Size.X + (i + 1 < text.Length ? overlap : 0f)) * scale;
            else if (c == '/')
                w += (UvSlashMedium.Size.X * (refH / UvSlashMedium.Size.Y)) * scale;
            else if (c == '-')
                w += 18f * scale;
            else if (c == ' ')
                w += 12f * scale;
        }
        return w;
    }

    public static void DrawNumber(
        CanvasItem host,
        Vector2 origin,
        string text,
        NumStyle style,
        float height,
        HorizontalAlignment align = HorizontalAlignment.Left,
        float boxWidth = 0f,
        float alpha = 1.0f)
    {
        var tex = NumAtlas();
        if (tex == null || string.IsNullOrEmpty(text))
            return;

        var uvs = DigitUvs[style];
        float refH = uvs[0].Size.Y;
        float scale = height / refH;
        float overlap = style is NumStyle.GoldItalicLarge or NumStyle.SilverItalicLarge ? -15f : -2f;
        float totalW = MeasureNumber(text, style, height);
        float x = origin.X;
        if (align == HorizontalAlignment.Right)
            x = origin.X + boxWidth - totalW;
        else if (align == HorizontalAlignment.Center)
            x = origin.X + (boxWidth - totalW) * 0.5f;

        var tint = new Color(1, 1, 1, alpha);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= '0' && c <= '9')
            {
                var uv = uvs[c - '0'];
                var sz = uv.Size * scale;
                float yOff = (height - sz.Y) * 0.5f;
                host.DrawTextureRectRegion(tex, new Rect2(x, origin.Y + yOff, sz.X, sz.Y), uv, tint);
                x += (uv.Size.X + overlap) * scale;
            }
            else if (c == '/')
            {
                float s2 = height / UvSlashMedium.Size.Y;
                var sz = UvSlashMedium.Size * s2;
                host.DrawTextureRectRegion(tex, new Rect2(x, origin.Y, sz.X, sz.Y), UvSlashMedium, tint);
                x += sz.X;
            }
            else if (c == '-')
            {
                float s2 = height * 0.28f / UvDashCompact.Size.Y;
                var sz = UvDashCompact.Size * s2;
                host.DrawTextureRectRegion(tex, new Rect2(x, origin.Y + (height - sz.Y) * 0.5f, sz.X, sz.Y), UvDashCompact, tint);
                x += 18f * scale;
            }
            else if (c == ' ')
            {
                x += 12f * scale;
            }
        }
    }

    public static void DrawCxBadge(CanvasItem host, Vector2 pos, float height, float alpha = 1.0f)
    {
        var tex = NumAtlas();
        if (tex == null)
            return;
        float s = height / UvCxSmall.Size.Y;
        host.DrawTextureRectRegion(tex, new Rect2(pos, UvCxSmall.Size * s), UvCxSmall, new Color(1, 1, 1, alpha));
    }

    public static void DrawInBox(CanvasItem host, Font font, Rect2 box, string text, Color tint,
        HorizontalAlignment align = HorizontalAlignment.Center, int outline = 0)
    {
        if (font == null || string.IsNullOrEmpty(text) || box.Size.X <= 0 || box.Size.Y <= 0) return;
        int size = Mathf.Max(1, Mathf.RoundToInt(box.Size.Y));
        float measured = font.GetStringSize(text, fontSize: size).X;
        if (measured > box.Size.X)
            size = Mathf.Max(1, Mathf.FloorToInt(size * box.Size.X / measured));
        var baseline = new Vector2(box.Position.X, Mathf.Round(box.GetCenter().Y + (font.GetAscent(size) - font.GetDescent(size)) * 0.5f));
        DrawOutlinedText(host, font, baseline, text, align, box.Size.X, size, tint, outline);
    }

    public static void DrawOutlinedText(
        CanvasItem host,
        Font font,
        Vector2 baselinePos,
        string text,
        HorizontalAlignment align,
        float width,
        int fontSize,
        Color color,
        int outlineSize = 3,
        Color? outlineColor = null)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var oc = outlineColor ?? new Color(0.08f, 0.10f, 0.15f, 0.92f * color.A);
        if (outlineSize > 0)
        {
            // BMFont pages have no vector contours. Godot's DrawStringOutline skips these glyphs.
            if (font is FontVariation { BaseFont: FontFile file } && file.FixedSize > 0)
            {
                float r = Mathf.Clamp(outlineSize * 0.6f, 1f, 2.5f);
                for (int i = 0; i < 8; i++)
                    host.DrawString(font, baselinePos + Vector2.FromAngle(i * Mathf.Pi / 4f) * r, text, align, width, fontSize, oc);
            }
            else
                host.DrawStringOutline(font, baselinePos, text, align, width, fontSize, outlineSize, oc);
        }
        host.DrawString(font, baselinePos, text, align, width, fontSize, color);
    }
}
