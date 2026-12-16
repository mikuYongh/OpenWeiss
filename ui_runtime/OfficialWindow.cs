using System.Collections.Generic;
using Godot;

namespace WsoGodot.UiRuntime;

/// <summary>
/// Official Weiss Schwarz Online baroque 9-slice popup window & chamfered buttons
/// sourced verbatim from window_base_8888.png (shapes 6..14, 17..18, 1..2 of 0706-window_base_8888.json).
/// </summary>
public static class OfficialWindow
{
    private const string AtlasPath = "res://ui_runtime/window_base_8888.png";
    private static Texture2D _atlas;

    // Exact verified UVs from 0706-window_base_8888.json shapes 6..14 & 17..18
    private static readonly Rect2 UvTl = new(1246, 458, 243, 238);
    private static readonly Rect2 UvTrOrnate = new(1, 471, 246, 238);
    private static readonly Rect2 UvTrPlain = new(998, 458, 246, 238);
    private static readonly Rect2 UvBlOrnate = new(260, 458, 243, 249);
    private static readonly Rect2 UvBlPlain = new(753, 458, 243, 249);
    private static readonly Rect2 UvBr = new(505, 458, 246, 249);
    private static readonly Rect2 UvEdgeL = new(1246, 699, 243, 1);
    private static readonly Rect2 UvEdgeR = new(998, 699, 246, 1);
    private static readonly Rect2 UvEdgeT = new(2031, 73, 1, 238);
    private static readonly Rect2 UvEdgeB = new(2026, 73, 1, 249);
    private static readonly Rect2 UvCenter = new(2041, 208, 1, 1);

    // Exact verified UVs for official dark/light button plates (shape 1 & shape 2)
    private static readonly Rect2 UvBtnCapL = new(2025, 1, 20, 70);
    private static readonly Rect2 UvBtnMid = new(2041, 73, 1, 70);
    private static readonly Rect2 UvFocusCapL = new(2007, 148, 15, 60);
    private static readonly Rect2 UvFocusMid = new(2041, 145, 1, 60);

    // Official dark chamfered button (window_base_8888 right side)
    private static readonly Rect2 UvDarkBtn = new(1498, 458, 205, 96);

    public static readonly Color InkDark = new("282a30");
    public static readonly Color InkMuted = new("525868");

    public static Texture2D Atlas()
    {
        if (_atlas != null)
            return _atlas;
        if (ResourceLoader.Exists(AtlasPath, "Texture2D"))
            _atlas = ResourceLoader.Load<Texture2D>(AtlasPath);
        if (_atlas == null && FileAccess.FileExists(AtlasPath))
        {
            var img = new Image();
            if (img.LoadPngFromBuffer(FileAccess.GetFileAsBytes(AtlasPath)) == Error.Ok)
                _atlas = ImageTexture.CreateFromImage(img);
        }
        return _atlas;
    }

    public static void DrawBackdrop(CanvasItem host, float alpha = 0.62f)
    {
        host.DrawRect(new Rect2(0, 0, 1920, 1080), new Color(0.05f, 0.06f, 0.10f, alpha));
    }

    /// <summary>
    /// Draws the official frosted silver metallic baroque 9-slice window at arbitrary rect.
    /// Automatically scales corners proportionally when rect is smaller than 520x500.
    /// </summary>
    public static void DrawWindow(CanvasItem host, Rect2 rect, bool ornate = true, float alpha = 1.0f)
    {
        var tex = Atlas();
        if (tex == null)
            return;

        var tint = new Color(1, 1, 1, alpha);
        float scaleX = rect.Size.X < 510f ? rect.Size.X / 510f : 1.0f;
        float scaleY = rect.Size.Y < 500f ? rect.Size.Y / 500f : 1.0f;
        float s = Mathf.Min(scaleX, scaleY);

        float lw = 243f * s;
        float rw = 246f * s;
        float th = 238f * s;
        float bh = 249f * s;
        float midW = Mathf.Max(0f, rect.Size.X - lw - rw);
        float midH = Mathf.Max(0f, rect.Size.Y - th - bh);
        float x0 = rect.Position.X;
        float y0 = rect.Position.Y;

        if (midW > 0f && midH > 0f)
            host.DrawTextureRectRegion(tex, new Rect2(x0 + lw, y0 + th, midW, midH), UvCenter, tint);
        if (midW > 0f)
        {
            host.DrawTextureRectRegion(tex, new Rect2(x0 + lw, y0, midW, th), UvEdgeT, tint);
            host.DrawTextureRectRegion(tex, new Rect2(x0 + lw, y0 + rect.Size.Y - bh, midW, bh), UvEdgeB, tint);
        }
        if (midH > 0f)
        {
            host.DrawTextureRectRegion(tex, new Rect2(x0, y0 + th, lw, midH), UvEdgeL, tint);
            host.DrawTextureRectRegion(tex, new Rect2(x0 + rect.Size.X - rw, y0 + th, rw, midH), UvEdgeR, tint);
        }

        host.DrawTextureRectRegion(tex, new Rect2(x0, y0, lw, th), UvTl, tint);
        host.DrawTextureRectRegion(tex, new Rect2(x0 + rect.Size.X - rw, y0, rw, th), ornate ? UvTrOrnate : UvTrPlain, tint);
        host.DrawTextureRectRegion(tex, new Rect2(x0, y0 + rect.Size.Y - bh, lw, bh), ornate ? UvBlOrnate : UvBlPlain, tint);
        host.DrawTextureRectRegion(tex, new Rect2(x0 + rect.Size.X - rw, y0 + rect.Size.Y - bh, rw, bh), UvBr, tint);
    }

    /// <summary>
    /// Draws an official WSO modal button (dark charcoal when unfocused, bright highlighted plate when focused).
    /// </summary>
    public static void DrawButton(CanvasItem host, Rect2 rect, string label, Font font, bool focused, int fontSize = 30, float alpha = 1.0f)
    {
        var tex = Atlas();
        if (tex != null)
        {
            var tint = focused ? new Color(1, 1, 1, alpha) : new Color(0.95f, 0.96f, 0.98f, alpha);
            // Base dark metallic button plate
            host.DrawTextureRectRegion(tex, rect, UvDarkBtn, tint);
            if (focused)
            {
                // Clean bright metallic focus inner plate (shape 2 without negative-width UV gap)
                var inner = rect.Grow(-4f);
                float cap = Mathf.Min(15f, inner.Size.X * 0.25f);
                float mw = Mathf.Max(1f, inner.Size.X - cap * 2f);
                var ft = new Color(1, 1, 1, alpha);
                host.DrawTextureRectRegion(tex, new Rect2(inner.Position.X, inner.Position.Y, cap, inner.Size.Y), UvFocusCapL, ft);
                host.DrawTextureRectRegion(tex, new Rect2(inner.Position.X + cap, inner.Position.Y, mw, inner.Size.Y), UvFocusMid, ft);
                host.DrawTextureRectRegion(tex, new Rect2(inner.End.X - cap, inner.Position.Y, cap, inner.Size.Y), UvFocusMid, ft);
            }
        }
        if (font != null && !string.IsNullOrEmpty(label))
        {
            var textCol = focused ? new Color(InkDark.R, InkDark.G, InkDark.B, alpha) : new Color(1, 1, 1, alpha);
            var bounds = new Rect2(rect.Position.X + 16, rect.GetCenter().Y - fontSize * 0.5f, rect.Size.X - 32, fontSize);
            OfficialFont.DrawInBox(host, font, bounds, label, textCol);
        }
    }
}
