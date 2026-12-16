using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.Fight;

/// <summary>
/// Localized messages use the exported display glyphs for headings and the body font for labels.
/// </summary>
public partial class BattleText : RefCounted
{
    public const string Dir = "res://screens/fight/presentation/";
    public string Locale { get; private set; } = "en";
    public Dictionary Messages { get; private set; } = new();
    public Dictionary Cards { get; private set; } = new();
    public Font GothicFont { get; private set; }
    public HeadingFont Heading { get; private set; }

    public void Configure(string locale)
    {
        Locale = locale is "en" or "ja" or "ko" or "zh-CN" or "es" ? locale : "en";
        var parsed = Json.ParseString(FileAccess.GetFileAsString($"{Dir}{Locale}.json"));
        if (parsed.VariantType == Variant.Type.Dictionary)
        {
            var data = parsed.AsGodotDictionary();
            Messages = data.GetValueOrDefault("messages", new Dictionary()).AsGodotDictionary();
            Cards = data.GetValueOrDefault("cards", new Dictionary()).AsGodotDictionary();
        }
        GothicFont = OfficialFont.GetGothic(Locale);
        Heading = HeadingFont.For(Locale);
    }

    public static Texture2D LoadPng(string path)
    {
        if (ResourceLoader.Exists(path, "Texture2D"))
            return ResourceLoader.Load<Texture2D>(path);
        if (FileAccess.FileExists(path))
        {
            var img = new Image();
            if (img.LoadPngFromBuffer(FileAccess.GetFileAsBytes(path)) == Error.Ok)
                return ImageTexture.CreateFromImage(img);
        }
        return null;
    }

    public string GetText(string key) =>
        Messages.ContainsKey(key) ? Messages[key].AsString() : "";

    public string GetCardName(string cardId) =>
        Cards.ContainsKey(cardId) ? Cards[cardId].AsString() : "";

    public float MeasureWidth(string words, float height)
    {
        if (GothicFont == null || string.IsNullOrEmpty(words))
            return 0f;
        int sz = Mathf.Max(12, Mathf.RoundToInt(height * 0.84f));
        return GothicFont.GetStringSize(words, HorizontalAlignment.Left, -1f, sz).X;
    }

    public void Paint(
        CanvasItem host,
        Vector2 origin,
        string words,
        float height,
        float maxWidth = 1920.0f,
        Color? tint = null,
        HorizontalAlignment align = HorizontalAlignment.Left,
        int outlineSize = 3)
    {
        if (GothicFont == null || string.IsNullOrEmpty(words))
            return;
        int fontSize = Mathf.Max(12, Mathf.RoundToInt(height * 0.84f));
        float measured = GothicFont.GetStringSize(words, HorizontalAlignment.Left, -1f, fontSize).X;
        if (measured > maxWidth && maxWidth > 10f)
            fontSize = Mathf.Max(12, Mathf.FloorToInt(fontSize * (maxWidth / measured)));

        var color = tint ?? Colors.White;
        float baselineY = origin.Y + height * 0.78f;
        var pos = new Vector2(origin.X, baselineY);
        if (outlineSize > 0 && color.Luminance > 0.45f)
            OfficialFont.DrawOutlinedText(host, GothicFont, pos, words, align, maxWidth, fontSize, color, outlineSize);
        else
            host.DrawString(GothicFont, pos, words, align, maxWidth, fontSize, color);
    }
}
