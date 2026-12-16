using System.Collections.Generic;
using System.Text;
using Godot;
using WsoGodot.Screens.Language;
using Array = Godot.Collections.Array;

namespace WsoGodot.Screens.Story;

/// <summary>Sprite text from the original FontM atlas on the native 1920×1080 canvas.</summary>
public partial class StoryText : Node2D
{
    private const string FontDir = "res://screens/story/original/font/";
    private readonly Dictionary<int, Texture2D> _pages = new();
    private Godot.Collections.Dictionary _glyphs = new();
    private string _tag = "";

    public void SetLanguage(string code)
    {
        string tag = code is "ko" or "zh-CN" ? code : "default";
        if (_tag == tag)
            return;
        _tag = tag;
        _pages.Clear();
        _glyphs = ScreenAssets.ReadTable($"res://screens/story/data/glyphs-{tag}.json");
    }

    public void Clear()
    {
        foreach (var child in GetChildren())
            child.Free();
    }

    private Array Glyph(Rune character) =>
        _glyphs.TryGetValue(character.ToString(), out var value) ? value.AsGodotArray() : null;

    private float AdvanceWidth(Rune character) => Glyph(character)?[5].AsSingle() ?? 0f;

    private float Measure(string line, float factor)
    {
        float width = 0f;
        foreach (var rune in line.EnumerateRunes())
            width += AdvanceWidth(rune) * factor;
        return width;
    }

    private List<string> Wrap(string text, float width, float factor)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            float used = 0f;
            foreach (var rune in paragraph.EnumerateRunes())
            {
                float span = AdvanceWidth(rune) * factor;
                if (used + span > width && line.Length > 0)
                {
                    int split = line.LastIndexOf(' ');
                    if (split > line.Length / 2 && rune.Value < 256)
                    {
                        lines.Add(line[..split]);
                        line = line[(split + 1)..];
                        used = Measure(line, factor);
                    }
                    else
                    {
                        lines.Add(line);
                        line = "";
                        used = 0f;
                    }
                }
                line += rune.ToString();
                used += span;
            }
            lines.Add(line);
        }
        return lines;
    }

    public void Put(string text, Vector2 origin, float width, float lineHeight, Color tint,
        HorizontalAlignment alignment = HorizontalAlignment.Left, float factor = 1f)
    {
        float y = origin.Y;
        foreach (string line in Wrap(text, width, factor))
        {
            float remaining = width - Measure(line, factor);
            float x = origin.X + (alignment switch
            {
                HorizontalAlignment.Center => remaining * 0.5f,
                HorizontalAlignment.Right => remaining,
                _ => 0f
            });
            foreach (var rune in line.EnumerateRunes())
            {
                var glyph = Glyph(rune);
                if (glyph == null)
                    continue;
                if (!Rune.IsWhiteSpace(rune))
                {
                    int page = glyph[0].AsInt32();
                    if (!_pages.TryGetValue(page, out var texture))
                    {
                        texture = ScreenAssets.Png($"{FontDir}m-{_tag}-{page}.png", rawFirst: true);
                        _pages[page] = texture;
                    }
                    if (texture != null)
                    {
                        AddChild(new Sprite2D
                        {
                            Texture = texture,
                            Centered = false,
                            RegionEnabled = true,
                            RegionFilterClipEnabled = true,
                            RegionRect = new Rect2(glyph[1].AsSingle(), glyph[2].AsSingle(), glyph[3].AsSingle(), glyph[4].AsSingle()),
                            Position = new Vector2(Mathf.Round(x), Mathf.Round(y)),
                            Scale = Vector2.One * factor,
                            Modulate = tint
                        });
                    }
                }
                x += glyph[5].AsSingle() * factor;
            }
            y += lineHeight;
        }
    }
}
