using System.Collections.Generic;
using Godot;
using Godot.Collections;
using WsoGodot.Audio;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Tutorial;

public partial class TutorialScreen : ArtNode
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void StoryTutorialFinishedEventHandler();
    [Signal] public delegate void CourseStartedEventHandler(int index);
    public GDictionary StoryPrompt { get; set; }

    private static readonly PackedScene TileScene = GD.Load<PackedScene>("res://screens/tutorial/course_tile.tscn");
    private static readonly PackedScene LessonScene = GD.Load<PackedScene>("res://screens/tutorial/lesson.tscn");

    [Export] public string LanguageCode { get; set; } = "en";
    /// <summary>When >= 0, immediately launches that course (e.g. 0 from Story's official "要开始教学对战吗？" prompt) and returns to Story on completion.</summary>
    public int StoryDirectCourse { get; set; } = -1;
    public Node OptionPreferences { get; set; }

    private GDictionary _localized = new();
    private GArray _courses = new();
    private int _selected;
    public LessonScreen Lesson { get; private set; }
    private readonly List<CourseTile> _tiles = new();
    private readonly List<Sprite2D> _arrows = new();
    private Sprite2D _background;
    private FrontEndAudio _audio;
    // Keep the current lesson underneath the confirmation until the player decides.
    private bool _nextCoursePrompt;
    private int _nextCourseFocus;
    private Node2D _nextPromptCanvas;

    internal void ChangeLanguage(string code)
    {
        LanguageCode = code;
        var languages = Json.ParseString(FileAccess.GetFileAsString("res://screens/tutorial/languages.json")).AsGodotDictionary();
        _localized = languages.TryGetValue(LanguageCode, out var lv) ? lv.AsGodotDictionary() : languages["en"].AsGodotDictionary();
        UseLanguage(LanguageCode);

        var locCourses = _localized["courses"].AsGodotArray();
        for (int i = 0; i < _courses.Count; i++)
        {
            var crs = _courses[i].AsGodotDictionary();
            var src = locCourses[i].AsGodotDictionary();
            crs["title"] = src["title"];
            crs["language"] = LanguageCode;
            var lines = src["lines"].AsGodotDictionary();
            foreach (var stV in crs["steps"].AsGodotArray())
            {
                var st = stV.AsGodotDictionary();
                string key = st["key"].AsInt32().ToString();
                st["display"] = lines.GetValueOrDefault(key, st.GetValueOrDefault("text", ""));
            }
        }

        Lesson?.RefreshLanguage(code);
    }

    public override void _Ready()
    {
        _audio = GetNodeOrNull<FrontEndAudio>("Audio");
        _courses = Json.ParseString(FileAccess.GetFileAsString("res://screens/tutorial/courses.json")).AsGodotArray();
        ChangeLanguage(LanguageCode);
        _background = AddSprite(Dir + "menu_bg.webp", new Rect2(0, 0, 1920, 1080));
        _background.ShowBehindParent = true;
        _nextPromptCanvas = new Node2D { Name = "NextCoursePrompt", ZIndex = 60, Visible = false };
        _nextPromptCanvas.Draw += DrawNextCoursePrompt;
        AddChild(_nextPromptCanvas);

        if (StoryDirectCourse >= 0 && StoryDirectCourse < _courses.Count)
        {
            _selected = StoryDirectCourse;
            OpenLesson();
        }
        else
        {
            ShowList();
        }
    }

    public static Vector2 TilePos(int i) => new(152 + (i % 3) * 552, 161 + ((i % 6) / 3) * 406);

    public void ShowList()
    {
        _nextCoursePrompt = false;
        if (_nextPromptCanvas != null) _nextPromptCanvas.Visible = false;
        if (Lesson != null && IsInstanceValid(Lesson))
        {
            RemoveChild(Lesson);
            Lesson.QueueFree();
        }
        Lesson = null;
        _background.Show();
        foreach (var tile in _tiles) { RemoveChild(tile); tile.QueueFree(); }
        _tiles.Clear();
        Captions.Clear();
        foreach (var icon in _arrows) { RemoveChild(icon); icon.QueueFree(); }
        _arrows.Clear();

        _arrows.Add(AddArrow(new Vector2(64, 68), 0));
        TextAt(_localized.GetValueOrDefault("title", "Tutorial").AsString(), new Vector2(103, 88), 47, 500);
        int first = (_selected / 6) * 6;
        for (int i = first; i < Mathf.Min(first + 6, _courses.Count); i++)
        {
            var tile = TileScene.Instantiate<CourseTile>();
            AddChild(tile);
            tile.Position = TilePos(i);
            tile.Setup(i, _courses[i].AsGodotDictionary()["title"].AsString(), i == _selected);
            _tiles.Add(tile);
        }
        if (first > 0) _arrows.Add(AddArrow(new Vector2(77, 558), 0, new Vector2(34, 62)));
        if (first + 6 < _courses.Count) _arrows.Add(AddArrow(new Vector2(1852, 558), Mathf.Pi, new Vector2(34, 62)));
        QueueRedraw();
    }

    public void SelectCourse(int i)
    {
        int next = Mathf.Clamp(i, 0, _courses.Count - 1);
        if (next == _selected) return;
        _selected = next;
        _audio?.PlaySelect();
        ShowList();
    }

    public void OpenLesson()
    {
        _nextCoursePrompt = false;
        if (_nextPromptCanvas != null) _nextPromptCanvas.Visible = false;
        if (Lesson != null && IsInstanceValid(Lesson))
        {
            RemoveChild(Lesson);
            Lesson.QueueFree();
            Lesson = null;
        }
        _audio?.PlayConfirm();
        foreach (var tile in _tiles) tile.Hide();
        foreach (var icon in _arrows) icon.Hide();
        _background.Hide();
        Captions.Clear();
        QueueRedraw();
        Lesson = LessonScene.Instantiate<LessonScreen>();
        AddChild(Lesson);
        Lesson.Completed += OnLessonCompleted;
        Lesson.ChoiceHovered += () => _audio?.PlaySelect();
        Lesson.Start(_courses[_selected].AsGodotDictionary(), _selected + 1);
    }

    private void OnLessonCompleted()
    {
        if (_selected + 1 < _courses.Count)
        {
            _nextCoursePrompt = true;
            _nextCourseFocus = 0;
            _nextPromptCanvas.Visible = true;
            _nextPromptCanvas.Modulate = new Color(1, 1, 1, 0f);
            CreateTween().TweenProperty(_nextPromptCanvas, "modulate:a", 1f, 0.14);
            _audio?.PlayWindowOpen();
            _nextPromptCanvas.QueueRedraw();
            return;
        }
        if (StoryDirectCourse >= 0)
            EmitSignal(SignalName.StoryTutorialFinished);
        else
            ShowList();
    }

    private void DrawNextCoursePrompt()
    {
        if (!_nextCoursePrompt || _selected + 1 >= _courses.Count) return;
        int nextNum = _selected + 2;
        string nextTitle = _courses[_selected + 1].AsGodotDictionary().GetValueOrDefault("title", "").AsString();
        if (StoryDirectCourse >= 0 && StoryPrompt != null)
        {
            WsoGodot.Screens.Options.ConfirmationWindow.Draw(_nextPromptCanvas, LanguageCode,
                StoryPrompt["prompt"].AsString(), StoryPrompt["yes"].AsString(), StoryPrompt["no"].AsString(), _nextCourseFocus);
            WsoGodot.UiRuntime.HeadingFont.For(LanguageCode).Draw(_nextPromptCanvas,
                new Rect2(566, 432, 788, 32), nextTitle, WsoGodot.UiRuntime.OfficialWindow.InkDark, true);
            return;
        }
        string prompt = LanguageCode switch
        {
            "zh-CN" => $"第 {nextNum}/11 课：{nextTitle} — 继续下一节教学吗？",
            "ja" => $"レッスン {nextNum}/11：{nextTitle} — 次へ進みますか？",
            "ko" => $"레슨 {nextNum}/11: {nextTitle} — 다음 강의를 진행할까요?",
            "es" => $"Lección {nextNum}/11: {nextTitle} — ¿Continuar?",
            _ => $"Lesson {nextNum}/11: {nextTitle} — Continue to next lesson?"
        };
        string yes = LanguageCode switch { "zh-CN" => "继续下一课", "ja" => "次のレッスンへ", "ko" => "다음 강의", "es" => "Continuar", _ => "Next Lesson" };
        string no = StoryDirectCourse >= 0
            ? (LanguageCode switch { "zh-CN" => "返回剧情", "ja" => "ストーリーへ戻る", "ko" => "스토리로", "es" => "Volver a Historia", _ => "Return to Story" })
            : (LanguageCode switch { "zh-CN" => "返回目录", "ja" => "一覧へ戻る", "ko" => "목록으로", "es" => "Lista", _ => "Course List" });
        WsoGodot.Screens.Options.ConfirmationWindow.Draw(_nextPromptCanvas, LanguageCode, prompt, yes, no, _nextCourseFocus);
    }

    private void ResolveNextCoursePrompt(bool accept)
    {
        _nextCoursePrompt = false;
        _nextPromptCanvas.Visible = false;
        if (accept && _selected + 1 < _courses.Count)
        {
            _selected++;
            if (StoryDirectCourse >= 0)
            {
                StoryDirectCourse = _selected;
                EmitSignal(SignalName.CourseStarted, _selected);
            }
            if (Lesson != null && IsInstanceValid(Lesson))
            {
                RemoveChild(Lesson);
                Lesson.QueueFree();
                Lesson = null;
            }
            OpenLesson();
        }
        else
        {
            _audio?.PlayCancel();
            if (StoryDirectCourse >= 0) EmitSignal(SignalName.StoryTutorialFinished);
            else ShowList();
        }
    }

    public void GoBack()
    {
        _audio?.PlayCancel();
        if (StoryDirectCourse >= 0)
            EmitSignal(SignalName.StoryTutorialFinished);
        else if (Lesson != null && IsInstanceValid(Lesson))
            ShowList();
        else
            EmitSignal(SignalName.BackRequested);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree()) return;
        var at = @event is InputEventMouse pointer ? ((InputEventMouse)MakeInputLocal(pointer)).Position : GetLocalMousePosition();
        if (_nextCoursePrompt)
        {
            int prev = _nextCourseFocus;
            int pick = -1;
            if (@event.IsActionPressed("ui_cancel")) pick = 1;
            else if (@event.IsActionPressed("ui_left")) _nextCourseFocus = 0;
            else if (@event.IsActionPressed("ui_right")) _nextCourseFocus = 1;
            else if (@event.IsActionPressed("ui_accept")) pick = _nextCourseFocus;
            else if (@event is InputEventMouse mouse)
            {
                int hit = WsoGodot.Screens.Options.ConfirmationWindow.Hit(at);
                if (hit >= 0)
                {
                    _nextCourseFocus = hit;
                    if (mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) pick = hit;
                }
            }
            else return;
            GetViewport().SetInputAsHandled();
            if (_nextCourseFocus != prev) { _audio?.PlaySelect(); _nextPromptCanvas.QueueRedraw(); }
            if (pick >= 0) ResolveNextCoursePrompt(pick == 0);
            return;
        }
        if (Lesson != null)
        {
            bool toggle = @event is InputEventKey { Keycode: Key.O, Pressed: true, Echo: false }
                or InputEventJoypadButton { ButtonIndex: JoyButton.Start, Pressed: true };
            if (toggle)
            {
                Lesson.Table.OpenInFightOptions();
                GetViewport().SetInputAsHandled();
                return;
            }
            // Options handles its own navigation. Do not let unhandled pointer
            // events outside the options list select a lesson target underneath.
            foreach (var child in Lesson.Table.GetChildren())
                if (child is CanvasLayer { Layer: > 0 }) return;
        }
        if (@event is InputEventMouseMotion)
        {
            if (Lesson != null)
            {
                Lesson.HandleHover(at);
            }
            else
            {
                int first = (_selected / 6) * 6;
                for (int i = first; i < Mathf.Min(first + 6, _courses.Count); i++)
                {
                    if (new Rect2(TilePos(i), new Vector2(514, 353)).HasPoint(at))
                    {
                        SelectCourse(i);
                        break;
                    }
                }
            }
            return;
        }
        if (@event.IsActionPressed("ui_cancel")) GoBack();
        else if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.Right) GoBack();
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                if (Lesson != null)
                {
                    if (at.Y >= 1015 && at.X >= 1680) Lesson.Table.OpenInFightOptions();
                    else if (Lesson.Advance(at.Y >= 1015 && at.X >= 1495 ? null : at)) _audio?.PlayConfirm();
                }
                else if (at.X < 305 && at.Y < 110) GoBack();
                else if (at.X < 130 && at.Y > 425 && at.Y < 680) SelectCourse(_selected - 6);
                else if (at.X > 1785 && at.Y > 425 && at.Y < 680) SelectCourse(_selected + 6);
                else
                {
                    int first = (_selected / 6) * 6;
                    for (int i = first; i < Mathf.Min(first + 6, _courses.Count); i++)
                    {
                        if (new Rect2(TilePos(i), new Vector2(514, 353)).HasPoint(at))
                        {
                            _selected = i;
                            OpenLesson();
                            break;
                        }
                    }
                }
            }
            else if (Lesson == null && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
                SelectCourse(_selected + (mb.ButtonIndex == MouseButton.WheelUp ? -6 : 6));
        }
        else if (@event.IsActionPressed("ui_accept"))
        {
            if (Lesson != null) { if (Lesson.Advance()) _audio?.PlayConfirm(); }
            else OpenLesson();
        }
        else
        {
            int delta = 0;
            if (@event.IsActionPressed("ui_left")) delta = -1;
            else if (@event.IsActionPressed("ui_right")) delta = 1;
            else if (@event.IsActionPressed("ui_up")) delta = -3;
            else if (@event.IsActionPressed("ui_down")) delta = 3;
            else if (@event.IsActionPressed("ui_page_up")) delta = -6;
            else if (@event.IsActionPressed("ui_page_down")) delta = 6;
            if (delta == 0) return;
            if (Lesson != null) Lesson.MoveChoice(delta);
            else SelectCourse(_selected + delta);
        }
        GetViewport().SetInputAsHandled();
    }
}
