using Godot;
using Godot.Collections;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.Options;

public partial class OptionsScreen : Node2D
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void SoundChangedEventHandler(string channel, int value);
    [Signal] public delegate void LanguageChangedEventHandler(string code);
    [Signal] public delegate void SelectionChangedEventHandler();
    [Signal] public delegate void TabChangedEventHandler();
    [Signal] public delegate void ConfirmSoundEventHandler();
    [Signal] public delegate void CancelSoundEventHandler();

    public Preferences OptionPreferences { get; set; }
    public string LanguageCode { get; set; } = "en";
    public Dictionary SoundValues { get; set; } = new() { ["bgm"] = 100, ["se"] = 100, ["voice"] = 100 };

    private const string BasePath = "res://screens/options/";
    private const string LanguagePath = "res://screens/language/";
    private const int Stride = 96;
    private static readonly string[] Groups = ["overall", "sound", "display", "fight", "license", "copyright", "exit"];
    private static readonly string[][] Rows =
    [
        ["language", "message", "auto_message", "reveal"],
        ["bgm", "se", "voice"],
        ["resolution", "window", "brightness"],
        ["fight_bgm", "fight_se", "fight_voice", "play_confirm", "counter", "trigger", "ability", "encore", "difficulty"],
        [], [], []
    ];
    private static readonly Vector2 Left = new(28, 121);
    private static readonly Vector2 ListOrigin = new(438, 121);
    private static readonly Rect2 Back = new(28, 978, 360, 76);

    private enum Modal { None, Brightness, Exit }

    private Texture2D _atlas;
    private Texture2D _background;
    private Texture2D _arrow;
    private Texture2D _license;
    private Texture2D _copyright;
    private Texture2D _fontAtlas;
    private Dictionary _labels;
    private Dictionary _currentLabels;
    private Modal _modal;
    private int _group;
    private int _item;
    private int _scrollY;
    private bool _exitConfirm;
    private bool _inList;
    private bool _dragging;
    private string _dragChannel = "";

    private string Group => Groups[_group];
    private string[] CurrentRows => Rows[_group];
    private Texture2D Document => Group == "license" ? _license : _copyright;
    private bool IsDocument => Group is "license" or "copyright";

    public override void _Ready()
    {
        if (OptionPreferences == null)
        {
            OptionPreferences = new Preferences();
            AddChild(OptionPreferences);
        }
        if (System.Array.IndexOf(LanguageScreen.Codes, LanguageCode) < 0)
            LanguageCode = "en";

        _atlas = ScreenAssets.Png(LanguagePath + "options.png");
        _background = ScreenAssets.Png(LanguagePath + "background_half.png");
        _arrow = ScreenAssets.Png(LanguagePath + "arrow.png");
        _license = ScreenAssets.Png(BasePath + "license.png");
        _copyright = ScreenAssets.Png(BasePath + "copyright.png");
        _labels = ScreenAssets.ReadTable(BasePath + "labels.json");
        RefreshLanguage();
    }

    private void RefreshLanguage()
    {
        _currentLabels = _labels[LanguageCode].AsGodotDictionary();
        _fontAtlas = ScreenAssets.Png(BasePath + LanguageCode + ".png");
    }

    public override void _Draw()
    {
        DrawTextureRect(_background, new Rect2(-64, 0, 1024, 1080), false);
        DrawSetTransform(new Vector2(1984, 0), 0, new Vector2(-1, 1));
        DrawTextureRect(_background, new Rect2(0, 0, 1024, 1080), false);
        DrawSetTransform(Vector2.Zero);

        for (int i = 0; i < Groups.Length; i++)
        {
            var origin = Left + new Vector2(0, i * Stride);
            Piece(new Rect2(origin, new Vector2(357, 63)), new Rect2(1, 805, 763, 63));
            Text(Groups[i], origin + new Vector2(26, 11), 285);
            if (_group == i)
                DrawTextureRect(_arrow, new Rect2(origin + new Vector2(308, 15), new Vector2(23, 31)), false);
        }

        if (_modal == Modal.Brightness)
        {
            Piece(new Rect2(315, 139, 1290, 802), new Rect2(1, 1, 1290, 802));
            Text("brightness_help", new Vector2(510, 109), 900);
            DrawSlider(new Vector2(-260, 835), "brightness");
        }
        else if (IsDocument)
        {
            int height = Mathf.Min(760, Document.GetHeight() - _scrollY);
            DrawTextureRectRegion(Document, new Rect2(492, 173, 1260, height), new Rect2(0, _scrollY, 1260, height));
        }
        else
        {
            for (int i = 0; i < CurrentRows.Length; i++)
                DrawRow(i);
        }

        Text("back", Back.Position + new Vector2(12, 14), 330);
        if (_modal == Modal.Exit)
            DrawExit();
    }

    private void DrawExit()
    {
        // Original options MTBL strings, Group 13/Key 1 and Group 14/Keys 0–1.
        var (prompt, accept, back) = LanguageCode switch
        {
            "ja" => ("ゲームを終了します。よろしいですか？", "決定/選択", "戻る/キャンセル"),
            "es" => ("El juego terminará. ¿Está bien?", "Confirmar/Seleccionar", "Regresar/Cancelar"),
            "zh-CN" => ("即将退出游戏。确定要退出吗？", "决定 / 选择", "返回 / 取消"),
            "ko" => ("게임을 종료합니다.", "결정/선택", "뒤로/취소"),
            _ => ("The game will end. Is that okay?", "Confirm/Select", "Return/Cancel")
        };
        ConfirmationWindow.Draw(this, LanguageCode, prompt, accept, back, _exitConfirm ? 0 : 1);
    }

    private void Piece(Rect2 dest, Rect2 source) => DrawTextureRectRegion(_atlas, dest, source);

    private void Text(string key, Vector2 point, float maxWidth, Color? tone = null)
    {
        var source = ScreenAssets.Rect(_currentLabels[key]);
        float factor = Mathf.Min(1f, maxWidth / source.Size.X);
        DrawTextureRectRegion(_fontAtlas, new Rect2(point, source.Size * factor), source, tone ?? Colors.White);
    }

    private void DrawRow(int i)
    {
        var p = ListOrigin + new Vector2(0, Stride * i);
        bool focused = _inList && i == _item;
        Piece(new Rect2(p + new Vector2(-5, -5), new Vector2(35, 95)), new Rect2(focused ? 297 : 334, 870, 35, 95));
        Piece(new Rect2(p + new Vector2(30, -5), new Vector2(560, 95)), new Rect2(focused ? 2041 : 2036, focused ? 1 : 98, 1, 95));
        int seam = focused ? 119 : 122;
        Piece(new Rect2(p + new Vector2(590, -5), new Vector2(seam, 95)), new Rect2(focused ? 125 : 1, 870, seam, 95));
        Piece(new Rect2(p + new Vector2(590 + seam, -5), new Vector2(789 - seam, 95)), new Rect2(2036, 1, 1, 95));
        Piece(new Rect2(p + new Vector2(1379, -5), new Vector2(49, 95)), new Rect2(246, 870, 49, 95));

        string key = CurrentRows[i];
        Text(key, p + new Vector2(30, 18), 540, focused ? new Color(0.15f, 0.16f, 0.19f) : Colors.White);
        if (IsSlider(key))
        {
            DrawSlider(p, key);
            return;
        }
        if (key == "language")
        {
            var texture = LanguageScreen.ValueArt(LanguageCode);
            DrawTexture(texture, p + new Vector2(1130 - texture.GetWidth() * 0.5f, 19));
        }
        else
        {
            string prefix = key switch
            {
                "message" => "message_speed",
                "auto_message" => "auto_speed",
                "resolution" => "size",
                "window" => "mode",
                "difficulty" => "difficulty_level",
                _ => "switch"
            };
            string label = prefix + OptionPreferences.Values[key].AsInt32();
            float width = Mathf.Min(360f, ScreenAssets.Rect(_currentLabels[label]).Size.X);
            Text(label, p + new Vector2(1130 - width / 2, 18), 360);
        }
        DrawSetTransform(p + new Vector2(925, 22), 0, new Vector2(-1, 1));
        DrawTextureRect(_arrow, new Rect2(0, 0, 24, 31), false);
        DrawSetTransform(Vector2.Zero);
        DrawTextureRect(_arrow, new Rect2(p + new Vector2(1360, 22), new Vector2(24, 31)), false);
    }

    private static bool IsChannel(string key) => key is "bgm" or "se" or "voice";
    private static bool IsSlider(string key) => IsChannel(key) || key is "fight_bgm" or "fight_se" or "fight_voice" or "brightness";

    private void DrawSlider(Vector2 p, string key)
    {
        Piece(new Rect2(p + new Vector2(950, 18), new Vector2(360, 38)), new Rect2(2041, 98, 1, 38));
        Piece(new Rect2(p + new Vector2(920, 18), new Vector2(30, 38)), new Rect2(936, 805, 30, 38));
        DrawSetTransform(p + new Vector2(1340, 18), 0, new Vector2(-1, 1));
        Piece(new Rect2(0, 0, 30, 38), new Rect2(936, 805, 30, 38));
        DrawSetTransform(Vector2.Zero);
        float value = SoundValues.GetValueOrDefault(key, OptionPreferences.Values.GetValueOrDefault(key, 100)).AsSingle();
        float x = 934f + 393f * value / Preferences.Limits.GetValueOrDefault(key, 100).AsSingle();
        Piece(new Rect2(p + new Vector2(x - 5, 10), new Vector2(16, 56)), new Rect2(1, 967, 16, 56));
    }

    private void CancelDrag()
    {
        _dragging = false;
        _dragChannel = "";
    }

    private void Sound(int value, string explicitChannel = null)
    {
        string channel = explicitChannel;
        if (string.IsNullOrEmpty(channel))
        {
            if (CurrentRows.Length == 0 || _item < 0 || _item >= CurrentRows.Length) return;
            channel = CurrentRows[_item];
        }
        if (!IsSlider(channel)) return;
        if (!IsChannel(channel))
        {
            int clamped = Mathf.Clamp(value, 0, 100);
            OptionPreferences.Change(channel, Mathf.RoundToInt(clamped * Preferences.Limits[channel].AsSingle() / 100f));
            return;
        }
        value = Mathf.Clamp(value, 0, 100);
        if (value != SoundValues.GetValueOrDefault(channel, 100).AsInt32())
        {
            SoundValues[channel] = value;
            EmitSignal(SignalName.SoundChanged, channel, value);
        }
    }

    private void Adjust(int direction)
    {
        if (CurrentRows.Length == 0)
            return;
        string key = CurrentRows[_item];
        if (key == "language")
        {
            int index = System.Array.IndexOf(LanguageScreen.Codes, LanguageCode);
            LanguageCode = LanguageScreen.Codes[Mathf.PosMod(index + direction, LanguageScreen.Codes.Length)];
            RefreshLanguage();
            EmitSignal(SignalName.LanguageChanged, LanguageCode);
            EmitSignal(SignalName.SelectionChanged);
        }
        else if (IsChannel(key))
            Sound(SoundValues.GetValueOrDefault(key, 100).AsInt32() + 5 * direction);
        else
        {
            int step = key.StartsWith("fight_", System.StringComparison.Ordinal) ? 5 : 1;
            int value = OptionPreferences.Values[key].AsInt32() + step * direction;
            if (!IsSlider(key))
                value = Mathf.PosMod(value, Preferences.Limits[key].AsInt32() + 1);
            OptionPreferences.Change(key, value);
            EmitSignal(SignalName.SelectionChanged);
        }
    }

    private void Enter()
    {
        CancelDrag();
        if (_modal == Modal.Exit)
        {
            if (_exitConfirm)
            {
                EmitSignal(SignalName.ConfirmSound);
                GetTree().Quit();
            }
            else
                Return();
        }
        else if (Group == "exit")
        {
            _modal = Modal.Exit;
            _exitConfirm = false;
            EmitSignal(SignalName.ConfirmSound);
        }
        else if (_inList && CurrentRows.Length > 0 && CurrentRows[_item] == "brightness")
        {
            _modal = _modal == Modal.None ? Modal.Brightness : Modal.None;
            EmitSignal(SignalName.ConfirmSound);
        }
        else
        {
            if (!_inList)
                EmitSignal(SignalName.ConfirmSound);
            _inList = true;
        }
    }

    private void Return()
    {
        CancelDrag();
        if (_modal != Modal.None)
        {
            _modal = Modal.None;
            EmitSignal(SignalName.CancelSound);
        }
        else if (_inList)
        {
            _inList = false;
            EmitSignal(SignalName.CancelSound);
        }
        else
            EmitSignal(SignalName.BackRequested);
    }

    private void Scroll(int step) =>
        _scrollY = Mathf.Clamp(_scrollY + step * 64, 0, Mathf.Max(0, Document.GetHeight() - 760));

    private void SetExitFocus(bool confirm)
    {
        if (_exitConfirm == confirm)
            return;
        _exitConfirm = confirm;
        EmitSignal(SignalName.SelectionChanged);
    }

    private void Pointer(Vector2 point, bool click)
    {
        if (_modal == Modal.Exit)
        {
            int hit = ConfirmationWindow.Hit(point);
            if (hit >= 0)
            {
                SetExitFocus(hit == 0);
                if (click)
                    Enter();
            }
            return;
        }
        if (!click)
            return;
        if (Back.HasPoint(point))
        {
            Return();
            return;
        }
        if (_modal == Modal.Brightness)
        {
            if (new Rect2(640, 826, 490, 88).HasPoint(point))
                Sound(Mathf.RoundToInt((point.X - 674f) * 100f / 393f));
            return;
        }
        for (int i = 0; i < Groups.Length; i++)
        {
            if (!new Rect2(Left + new Vector2(0, i * Stride), new Vector2(357, 85)).HasPoint(point))
                continue;
            _group = i;
            _item = 0;
            _scrollY = 0;
            _inList = false;
            Enter();
            return;
        }
        for (int i = 0; i < CurrentRows.Length; i++)
        {
            var local = point - ListOrigin - new Vector2(0, i * Stride);
            if (!new Rect2(-5, -5, 1433, 95).HasPoint(local))
                continue;
            _inList = true;
            _item = i;
            string key = CurrentRows[i];
            if (key == "brightness" && local.X < 900)
                Enter();
            else if (IsSlider(key) && local.X is >= 915 and <= 1345)
            {
                _dragging = true;
                _dragChannel = key;
                Sound(Mathf.RoundToInt((local.X - 934f) * 100f / 393f), key);
            }
            else if (!IsSlider(key) && local.X > 865)
                Adjust(local.X < 1130 ? -1 : 1);
            return;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;

        if (@event.IsActionPressed("ui_cancel"))
            Return();
        else if (@event.IsActionPressed("ui_up") || @event.IsActionPressed("ui_down"))
        {
            CancelDrag();
            int step = @event.IsActionPressed("ui_down") ? 1 : -1;
            if (_modal == Modal.Exit)
                SetExitFocus(!_exitConfirm);
            else if (_modal == Modal.Brightness)
                Adjust(-step);
            else if (_inList && IsDocument)
                Scroll(step);
            else if (_inList && CurrentRows.Length > 0)
            {
                _item = Mathf.PosMod(_item + step, CurrentRows.Length);
                EmitSignal(SignalName.SelectionChanged);
            }
            else
            {
                _group = Mathf.PosMod(_group + step, Groups.Length);
                _item = 0;
                _scrollY = 0;
                EmitSignal(SignalName.TabChanged);
            }
        }
        else if (@event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right"))
        {
            CancelDrag();
            if (_modal == Modal.Exit)
                SetExitFocus(!_exitConfirm);
            else if (_inList)
                Adjust(@event.IsActionPressed("ui_right") ? 1 : -1);
            else
                Enter();
        }
        else if (@event.IsActionPressed("ui_accept"))
            Enter();
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel && IsDocument)
            Scroll(wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            CancelDrag();
            if (button.Pressed)
                Pointer(((InputEventMouse)MakeInputLocal(button)).Position, true);
        }
        else if (@event is InputEventMouseMotion motion)
        {
            var point = ((InputEventMouse)MakeInputLocal(motion)).Position;
            if (_modal == Modal.Exit)
                Pointer(point, false);
            else if (_dragging)
            {
                if (_modal != Modal.None || !_inList || string.IsNullOrEmpty(_dragChannel) || System.Array.IndexOf(CurrentRows, _dragChannel) < 0)
                    CancelDrag();
                else
                    Sound(Mathf.RoundToInt((point.X - ListOrigin.X - 934f) * 100f / 393f), _dragChannel);
            }
            else
                return;
        }
        else
            return;
        QueueRedraw();
        GetViewport().SetInputAsHandled();
    }
}

internal static class ConfirmationWindow
{
    private static readonly Rect2 Window = new(493, 280, 934, 534);
    private static readonly Rect2 Yes = new(681, 648, 258, 68);
    private static readonly Rect2 No = new(982, 648, 258, 68);

    internal static int Hit(Vector2 point) => Yes.HasPoint(point) ? 0 : No.HasPoint(point) ? 1 : -1;

    internal static void Draw(CanvasItem canvas, string languageCode, string prompt, string yes, string no, int focus)
    {
        OfficialWindow.DrawBackdrop(canvas);
        OfficialWindow.DrawWindow(canvas, Window, true);
        var font = OfficialFont.GetGothic(languageCode);
        const float promptWidth = 788f;
        int size = Fit(font, prompt, 36, promptWidth);
        float baseline = Window.GetCenter().Y + (font.GetAscent(size) - font.GetDescent(size)) * 0.5f;
        canvas.DrawString(font, new Vector2(Window.GetCenter().X - promptWidth / 2f, baseline), prompt,
            HorizontalAlignment.Center, promptWidth, size, OfficialWindow.InkDark);
        OfficialWindow.DrawButton(canvas, Yes, yes, font, focus == 0, Fit(font, yes, 30, Yes.Size.X - 16f));
        OfficialWindow.DrawButton(canvas, No, no, font, focus == 1, Fit(font, no, 30, No.Size.X - 16f));
    }

    private static int Fit(Font font, string text, int size, float width)
    {
        float measured = font.GetStringSize(text, fontSize: size).X;
        return measured > width ? Mathf.Max(1, Mathf.FloorToInt(size * width / measured)) : size;
    }
}
