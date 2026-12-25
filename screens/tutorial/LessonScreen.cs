using System.Collections.Generic;
using Godot;
using WsoGodot.Screens.Fight;
using WsoGodot.UiRuntime;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Screens.Tutorial;

public partial class LessonScreen : ArtNode
{
    [Signal] public delegate void CompletedEventHandler();
    [Signal] public delegate void ChoiceHoveredEventHandler();

    private static readonly PackedScene LessonTableScene = GD.Load<PackedScene>("res://screens/tutorial/lesson_table.tscn");
    private static readonly PackedScene GtsfScenePacked = GD.Load<PackedScene>("res://ui_runtime/gtsf_scene.tscn");
    private static readonly Rect2 Illustration = new(506, 106, 912, 591);
    private static readonly Rect2 EffectWindow = new(350, 286, 1220, 530);
    public LessonTable Table { get; private set; }
    private GArray _steps;
    private int _index, _courseNumber;
    private string _abilityName;
    private readonly List<Rect2> _choices = new();
    private readonly List<int> _choiceUids = new();
    private readonly List<string> _choiceLabels = new();
    private readonly Dictionary<int, string> _lines = new();
    private int _correct = -1, _cursor;
    private int _searchColumns;
    private readonly List<int> _searchPicks = new(2);
    private bool IsSearch => Table.Prompt.Action == LessonAction.ComboSearch;
    private bool AnyCandidate => Table.Prompt.Action is LessonAction.ComboCost or LessonAction.Comeback;
    private bool _isPrompt, _completed;
    private float _bobTime;
    private Node2D _hand;
    private bool IsModal => Table.Prompt.Action == LessonAction.ChooseEffect;
    private bool IsStage => Table.Prompt.Action is LessonAction.Move or LessonAction.Destination or LessonAction.Attack or LessonAction.Ability or LessonAction.PowerTarget;
    private bool IsDeck => Table.Prompt.Action is LessonAction.Draw or LessonAction.Inspect;

    public void Start(GDictionary data, int courseNumber = 1)
    {
        _courseNumber = courseNumber;
        _steps = data["steps"].AsGodotArray();
        ReadLines();
        SetUpTable(data, courseNumber);
    }

    internal void RefreshLanguage(string code)
    {
        ReadLines();
        Table.ChangeLanguage(code);
        UseLanguage(code);
        // Redraw the active prompt without reapplying draws, damage or any other command.
        int selected = _cursor;
        RenderStep(false);
        if (_isPrompt && selected >= 0 && selected < _choices.Count) FocusChoice(selected);
    }

    private void ReadLines()
    {
        if (_courseNumber == 8)
        {
            var step = _steps[4].AsGodotDictionary();
            string title = step.GetValueOrDefault("display", step["text"]).AsString();
            int start = title.IndexOf("\ue004\u0003", System.StringComparison.Ordinal);
            int end = title.IndexOf('\ue005');
            if (start >= 0 && end > start + 2) _abilityName = title[(start + 2)..end];
        }
        foreach (var value in _steps)
        {
            var step = value.AsGodotDictionary();
            _lines[step["key"].AsInt32()] = Clean(step.GetValueOrDefault("display", step["text"]).AsString());
        }
    }

    private void SetUpTable(GDictionary data, int courseNumber)
    {
        Table = LessonTableScene.Instantiate<LessonTable>();
        Table.LanguageCode = data.GetValueOrDefault("language", "en").AsString();
        Table.OptionPreferences = GetParentOrNull<TutorialScreen>()?.OptionPreferences;
        UseLanguage(Table.LanguageCode);
        AddChild(Table);
        Table.Prepare(courseNumber, data);
        // The small hand peeks out under the guide bar, not over its buttons.
        _hand = new Node2D { Name = "LessonHand", ZIndex = -1 };
        Table.GetNode<CanvasLayer>("Interface").AddChild(_hand);
        RenderStep();
    }

    private static string Clean(string text) => text.Replace("\ue001", "\n").Replace("\ue004\u0003", "").Replace("\ue005", "");

    public override void _Process(double delta)
    {
        if (_completed || Table == null) return;
        _bobTime += (float)delta * 5.2f;
        // Hit areas follow the camera even when a zoom is still running.
        ProjectChoices();
        if (!IsModal) QueueRedraw();
    }

    private void AttachTutShape(int shapeId, Color? tint = null)
    {
        var layer = GtsfScenePacked.Instantiate<GtsfScene>();
        layer.ShowBehindParent = true;
        layer.Modulate = tint ?? Colors.White;
        AddChild(layer);
        if (layer.LoadInterface(Dir + "fighttut_base.json", Dir) == Error.Ok) layer.ShowShape(shapeId);
        else layer.QueueFree();
    }

    private Sprite2D Place(string path, Rect2 rect)
    {
        var item = AddSprite(path, rect);
        item.ShowBehindParent = true;
        return item;
    }

    private Sprite2D PlaceCard(int id, Rect2 rect) => Place($"{Dir}card{id}.webp", rect);

    public override void _Draw()
    {
        if (Table == null || UiFont == null) return;
        foreach (var (text, pos, size, width, align) in Captions)
        {
            // The bundled FontM is wider than the lesson's narrow Latin type.
            // Fit each authored line horizontally without shrinking its cap height.
            bool body = align == HorizontalAlignment.Left;
            bool latin = body && Table.LanguageCode is "en" or "es";
            float sy = latin ? Mathf.Clamp(51f / size, 1, 1.28f) : 1;
            float sx = latin ? Mathf.Min(1.018f, width / Mathf.Max(1, UiFont.GetStringSize(text, fontSize: size).X)) : 1;
            DrawSetTransform(pos, 0, new Vector2(sx, sy));
            OfficialFont.DrawOutlinedText(this, UiFont, Vector2.Zero, text, align, width, size,
                body ? new Color("eeeef2") : Colors.White, body ? 0 : 3);
        }
        DrawSetTransform(Vector2.Zero);
        if (!_isPrompt)
        {
            // Continue indicator in the bottom corner, separate from the menu's back button.
            var tip = new Vector2(1479, 970 + Mathf.Sin(_bobTime) * 4.5f);
            DrawColoredPolygon([tip + new Vector2(-11, -16), tip + new Vector2(0, -13), tip + new Vector2(11, -16), tip], Colors.White);
            DrawColoredPolygon([tip + new Vector2(-6, -12), tip + new Vector2(0, -10), tip + new Vector2(0, -3)], OfficialWindow.InkDark);
        }
        else if (IsSearch) DrawSearch();
        else if (IsModal)
        {
            OfficialWindow.DrawBackdrop(this, 0.42f);
            OfficialWindow.DrawWindow(this, EffectWindow, true);
            for (int i = 0; i < _choices.Count; i++)
            {
                var box = _choices[i];
                bool focused = i == _cursor;
                OfficialWindow.DrawButton(this, box, "", UiFont, focused);
                string text = _choiceLabels[i];
                float width = box.Size.X - 60;
                int size = 28;
                while (size > 14 && UiFont.GetMultilineStringSize(text, HorizontalAlignment.Center, width, size).Y > box.Size.Y - 16) size--;
                float h = UiFont.GetMultilineStringSize(text, HorizontalAlignment.Center, width, size).Y;
                DrawMultilineString(UiFont, box.Position + new Vector2(30, (box.Size.Y - h) / 2 + UiFont.GetAscent(size)), text,
                    HorizontalAlignment.Center, width, size, -1, focused ? OfficialWindow.InkDark : Colors.White);
            }
        }
        else if (_correct >= 0)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(_bobTime * 1.4f);
            var target = _choices[AnyCandidate ? _cursor : _correct];
            DrawRect(target.Grow(5), new Color(1, 0.88f, 0.4f, pulse), false, 4);
            var choice = _choices[_cursor];
            DrawRect(choice, new Color(0.32f, 0.88f, 1, 0.22f * pulse));
            DrawRect(choice, new Color("84ebff"), false, 3);
            var tip = new Vector2(target.GetCenter().X, target.Position.Y - 8);
            DrawColoredPolygon([tip + new Vector2(-15, -17), tip + new Vector2(15, -17), tip], new Color("ffe175"));
        }
    }

    private void MakeSearch()
    {
        var board = Table.Board;
        foreach (var card in board.Pile(0, "deck"))
            if (board.Id(card.AsInt32()) is >= 1 and <= 12) _choiceUids.Add(card.AsInt32());
        // Expose every eligible copy while keeping the unrevealed deck order private.
        _choiceUids.Sort((a, b) => board.Id(a) == board.Id(b) ? a.CompareTo(b) : board.Id(a).CompareTo(board.Id(b)));
        _searchColumns = Mathf.Max(1, (_choiceUids.Count + 3) / 4);
        float stride = Mathf.Min(124, 1220f / _searchColumns);
        float width = Mathf.Min(99f, stride - 12);
        for (int i = 0; i < _choiceUids.Count; ++i)
        {
            float x = 1132 + (i % _searchColumns - (_searchColumns - 1) / 2f) * stride;
            _choices.Add(new Rect2(x - width / 2, 308 + i / _searchColumns * 148, width, width * 512 / 368));
        }
        _choiceUids.Add(0);
        _choices.Add(new Rect2(903, 908, 458, 66));
        _cursor = 0;
    }

    private void DrawSearch()
    {
        OfficialWindow.DrawWindow(this, new Rect2(104, 256, 1712, 752));
        int submit = _choices.Count - 1;
        for (int i = 0; i < submit; ++i)
        {
            int uid = _choiceUids[i];
            var face = Table.TextureNamed(Table.Board.Id(uid).ToString());
            var rect = _choices[i];
            DrawTextureRect(face, rect, false);
            if (_searchPicks.Contains(uid))
            {
                DrawRect(rect, new Color(1, 0.81f, 0.27f, 0.24f));
                DrawRect(rect, new Color("ffbc28"), false, 5);
            }
            if (i == _cursor) DrawRect(rect.Grow(3), new Color("14a5ea"), false, 4);
        }
        int preview = _cursor < submit ? _choiceUids[_cursor] : _searchPicks.Count > 0 ? _searchPicks[^1] : _choiceUids[0];
        if (preview > 0)
            DrawTextureRect(Table.TextureNamed(Table.Board.Id(preview).ToString()), new Rect2(158, 365, 331, 461), false);
        OfficialWindow.DrawButton(this, _choices[submit], $"{Table.Hud.Loc("confirm")}   {_searchPicks.Count} / 2", UiFont, _cursor == submit);
    }

    private void DrawHand()
    {
        foreach (var old in _hand.GetChildren()) old.Free();
        var cards = Table.PlayerHandCards();
        if (cards.Count == 0) return;
        if (Table.ShowHand && !_isPrompt)
        {
            float dx = Mathf.Min(182f, 720f / Mathf.Max(1, cards.Count - 1));
            for (int i = 0; i < cards.Count; i++)
                PlaceCard(cards[i].AsInt32(), new Rect2(855 + (i - (cards.Count - 1) / 2f) * dx, 389, 210, 292));
            return;
        }
        for (int i = cards.Count - 1; i >= 0; i--)
        {
            var tex = LoadArt($"{Dir}card{cards[i].AsInt32()}.webp");
            if (tex == null) continue;
            var pos = new Vector2(1722 - 231 - 35 * (cards.Count - 1 - i), 962);
            _hand.AddChild(new Sprite2D { Texture = tex, Position = pos, Scale = Vector2.One * (231f / tex.GetWidth()), Centered = false });
        }
    }

    // C8's language branches address the ability text, not the center of
    // the card art. Reuse the course's localized words and ability symbols.
    private void ShowAbilityDetail()
    {
        int ability = _index >= 38 ? 2 : _index >= 35 ? 1 : 3;
        var iconBox = Table.FocusForStep(ability == 3 ? 28 : ability == 1 ? 35 : 38);
        Place(Dir + "dialog.png", new Rect2(422, 146, 1160, 556));
        PlaceCard(Table.InspectedCardId, new Rect2(1184, 177, 350, 487));
        var icon = LoadArt($"{Dir}{Table.LanguageCode}_ability{ability}.png");
        if (icon != null)
        {
            var size = icon.GetSize();
            Place($"{Dir}{Table.LanguageCode}_ability{ability}.png", new Rect2(iconBox.GetCenter() - size / 2, size));
        }
        if (ability == 3)
        {
            var nameBox = Table.FocusForStep(4);
            var costBox = Table.FocusForStep(12);
            var restBox = Table.FocusForStep(14);
            if (!string.IsNullOrEmpty(_abilityName))
            {
                int size = 28;
                float width = UiFont.GetStringSize(_abilityName, fontSize: size).X;
                if (width > nameBox.Size.X - 8) size = Mathf.FloorToInt(size * (nameBox.Size.X - 8) / width);
                TextAt(_abilityName, nameBox.Position + new Vector2(0, 29), size, nameBox.Size.X, HorizontalAlignment.Center);
            }
            TextAt("(1)", costBox.Position + new Vector2(0, 29), 26, costBox.Size.X, HorizontalAlignment.Center);
            var rest = PlaceCard(2, new Rect2(restBox.GetCenter(), new Vector2(27, 38)));
            rest.Centered = true;
            rest.Rotation = Mathf.Pi / 2;
        }
        string body = ability switch { 1 => _lines[35], 2 => _lines[38], _ => _lines[8] + "\n" + _lines[9] };
        var lines = body.Split('\n');
        float spacing = Mathf.Min(42, 230f / lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            float width = UiFont.GetStringSize(lines[i], fontSize: 30).X;
            int size = width > 650 ? Mathf.FloorToInt(30 * 650 / width) : 30;
            TextAt(lines[i], new Vector2(494, 248 + spacing * i), size, 650, HorizontalAlignment.Center);
        }
    }

    private void ShowEventDetail()
    {
        Place(Dir + "dialog.png", new Rect2(422, 146, 1160, 556));
        PlaceCard(Table.InspectedCardId, new Rect2(1184, 177, 350, 487));
        string body;
        if (Table.InspectedCardId == 36)
        {
            var cards = WsoGodot.Screens.Language.ScreenAssets.ReadTable($"res://screens/fight/presentation/card_details_{Table.LanguageCode}.json");
            if (!cards.TryGetValue("36", out var info)) return;
            var details = info.AsGodotDictionary();
            TextAt(details["name"].AsString(), new Vector2(494, 285), 36, 650, HorizontalAlignment.Center);
            body = Clean(details["abilities"].AsGodotArray()[0].AsString()).Replace("\ue06e\t", "").TrimStart();
        }
        else body = _lines[41] + "\n\n" + _lines[42];
        var lines = body.Split('\n');
        float spacing = Mathf.Min(36, 180f / lines.Length);
        float top = Table.InspectedCardId == 36 ? (_index == 21 ? 498 : 465) : 288;
        for (int i = 0; i < lines.Length; i++)
        {
            float width = UiFont.GetStringSize(lines[i], fontSize: 28).X;
            int size = width > 644 ? Mathf.FloorToInt(28 * 644 / width) : 28;
            TextAt(lines[i], new Vector2(501, top + spacing * i + 24), size, 644, HorizontalAlignment.Center);
        }
    }

    private void ShowCards()
    {
        string picture = Table.ActivePicturePath();
        if (picture.Length != 0)
        {
            // The BC7 picture already includes a translucent interior. A second
            // fill hides the board and darkens the two bevels.
            Place(picture, Illustration);
            AttachTutShape(37);
        }
        else if (_courseNumber == 8 && Table.InspectedCardId > 0)
        {
            ShowAbilityDetail();
        }
        else if (_courseNumber == 9 && Table.InspectedCardId is 36 or 5032)
        {
            ShowEventDetail();
        }
        else if (Table.Showcase.Count > 0 || Table.InspectedCardId > 0)
        {
            AttachTutShape(38, new Color("1a202cd6"));
            AttachTutShape(37);
            var cards = Table.InspectedCardId > 0 ? new List<int> { Table.InspectedCardId } : Table.Showcase;
            for (int i = 0; i < cards.Count; i++)
            {
                bool horizontal = cards.Count == 1 && cards[i] is 13 or 14;
                float height = cards.Count == 1 ? (horizontal ? 536 : 524) : 360;
                if (cards.Count > 1 && cards[i] == Table.ActiveShowcaseCardId) height += 42;
                var size = new Vector2(height * 368f / 512, height);
                var center = new Vector2(960 + (i - (cards.Count - 1) / 2f) * 298, 420);
                var card = PlaceCard(cards[i], new Rect2(center, size));
                card.Centered = true;
                if (horizontal) card.Rotation = -Mathf.Pi * 0.5f;
                if (cards.Count > 1 && Table.ActiveShowcaseCardId != 0 && cards[i] != Table.ActiveShowcaseCardId)
                    card.Modulate = new Color("979797");
            }
        }
        var b = Table.Board;
        if (b.Looked.Count > 0)
            for (int i = 0; i < b.Looked.Count; i++)
                PlaceCard(b.Id(b.Looked[i].AsInt32()), new Rect2(310 + 338 * i, 315, 305, 424));
        if (b.Revealed.Count > 0)
            for (int i = 0; i < b.Revealed.Count; i++)
                PlaceCard(b.Id(b.Revealed[i].AsInt32()), new Rect2(960 + (i - b.Revealed.Count / 2f) * 196, 200, 196, 273));
        if (Table.Hud.TutorialTriggerVisible)
        {
            int id = b.Id(LessonBoard.Top(b.Pile(b.Active, "resolution")));
            if (id is 13 or 14)
            {
                // The printed trigger ends up at (910, 240), inside the C7 mark callout.
                var card = PlaceCard(id, new Rect2(1230, 470, 536, 746));
                card.Centered = true;
                card.Rotation = -Mathf.Pi * 0.5f;
            }
            else PlaceCard(id, new Rect2(1030, 120, 505, 703));
        }
    }

    public void RenderStep() => RenderStep(true);

    private void RenderStep(bool execute)
    {
        foreach (Node child in GetChildren())
        {
            if (child == Table) continue;
            RemoveChild(child);
            child.QueueFree();
        }
        Captions.Clear();
        _choices.Clear();
        _choiceLabels.Clear();
        _choiceUids.Clear();
        _correct = -1;
        var step = _steps[_index].AsGodotDictionary();
        if (execute)
        {
            _searchPicks.Clear();
            Table.ShowStep(_index, step);
        }
        _isPrompt = step["op"].AsInt32() == 3 || IsSearch || AnyCandidate;
        DrawHand();
        if (!_isPrompt || IsDeck) ShowCards();
        foreach (var area in Table.ActiveFocusRects) DrawFocusArea(area);
        foreach (var (pos, key) in Table.ActiveCallouts)
        {
            if (!_lines.TryGetValue(key, out var caption)) continue;
            TextAt(caption, pos - new Vector2(220, 0), 34, 440, HorizontalAlignment.Center);
        }
        if (_isPrompt) MakeChoices();
        string line = _lines[step["key"].AsInt32()];
        // C2's localized English and Spanish prompts say direct while selector
        // 58 and the preceding line both specify side. Reuse that localized line.
        if (Table.Prompt.Mode == "side" && Table.LanguageCode is "en" or "es" && _index > 0)
            line = _lines[_steps[_index - 1].AsGodotDictionary()["key"].AsInt32()];
        AddDialog(line, _isPrompt ? 28 : 753);
        QueueRedraw();
    }

    private void AddDialog(string line, int top)
    {
        Place(Dir + "dialog.png", new Rect2(389, top, 1142, 236));
        var lines = line.Split('\n');
        float spacing = Mathf.Min(58, 116f / Mathf.Max(1, lines.Length - 1));
        int size = Mathf.Min(40, Mathf.FloorToInt(spacing));
        foreach (string row in lines)
        {
            float w = UiFont.GetStringSize(row, fontSize: size).X;
            if (w > 1000) size = Mathf.Max(1, Mathf.FloorToInt(size * 1000 / w));
        }
        for (int i = 0; i < lines.Length; i++)
        {
            float baseline = top + 77 + spacing * i;
            string row = lines[i];
            int mark = row.IndexOf('\ue06e');
            if (mark < 0 || mark + 1 >= row.Length)
            {
                TextAt(row, new Vector2(460, baseline), size, 1000);
                continue;
            }
            string prefix = row[..mark];
            float offset = UiFont.GetStringSize(prefix, fontSize: size).X;
            string language = Table.LanguageCode;
            float width = language is "en" or "es" ? 48 : 30;
            Place($"{Dir}{language}_ability{(int)row[mark + 1]}.png", new Rect2(460 + offset, baseline - 26, width, 28));
            TextAt(prefix, new Vector2(460, baseline), size, 1000);
            TextAt(row[(mark + 2)..], new Vector2(460 + offset + width, baseline), size, 1000 - offset - width);
        }
    }

    private void MakeChoices()
    {
        var prompt = Table.Prompt;
        var b = Table.Board;
        if (IsSearch)
        {
            MakeSearch();
            return;
        }
        if (IsStage)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                _choices.Add(Table.SlotRect(slot));
                _choiceUids.Add(prompt.Action == LessonAction.Destination ? b.SelectedUid : b.OnStage(0, slot));
            }
            _correct = prompt.Slot;
        }
        else if (IsDeck)
        {
            _choices.Add(Table.ProjectedRect(FightScreen.Zones["deck"]));
            _choiceUids.Add(0);
            _correct = 0;
        }
        else if (IsModal)
        {
            // C9 keys 41 and 42 contain the two authored effects in every locale.
            for (int i = 0; i < 2; i++)
            {
                _choices.Add(new Rect2(456, 410 + i * 146, 1008, 118));
                _choiceLabels.Add(_lines[41 + i]);
                _choiceUids.Add(0);
            }
            _correct = 0;
        }
        else if (prompt.Action != LessonAction.None)
        {
            var source = prompt.Action switch
            {
                LessonAction.TakeInspected => b.Looked,
                LessonAction.Search => b.Pile(0, "deck"),
                LessonAction.Comeback => b.Pile(0, "waiting"),
                _ => b.Pile(0, "hand")
            };
            var distinct = new HashSet<int>();
            foreach (var value in source)
            {
                int uid = value.AsInt32(), id = b.Id(uid);
                if (prompt.Action == LessonAction.Search && (id is < 1 or > 12 || !distinct.Add(id))) continue;
                if (prompt.Action == LessonAction.Comeback && id is < 1 or > 12) continue;
                if ((AnyCandidate || id == prompt.Card) && _correct == -1) _correct = _choiceUids.Count;
                _choiceUids.Add(uid);
            }
            int count = _choiceUids.Count;
            int columns = count > 7 ? (count + 1) / 2 : count;
            float stride = Mathf.Min(226, 1510f / Mathf.Max(columns, 1));
            float width = Mathf.Min(208, stride - 12);
            for (int i = 0; i < count; i++)
            {
                float x = 960 + (i % columns - (columns - 1) / 2f) * stride - width / 2;
                float y = count > 7 ? 305 + 328 * (i / columns) : prompt.Action == LessonAction.ComboCost ? 390 : 416;
                var rect = new Rect2(x, y, width, width * 512 / 368);
                _choices.Add(rect);
                PlaceCard(b.Id(_choiceUids[i]), rect);
            }
        }
        _cursor = _correct;
        if (_correct < 0 || _correct >= _choices.Count)
            GD.PushError($"Missing lesson candidate at step {_index}: {prompt}");
    }

    private void ProjectChoices()
    {
        if (_choices.Count == 0) return;
        if (IsStage)
            for (int i = 0; i < _choices.Count; i++) _choices[i] = Table.SlotRect(i);
        else if (IsDeck) _choices[0] = Table.ProjectedRect(FightScreen.Zones["deck"]);
    }

    private void DrawFocusArea(Rect2 area)
    {
        float edge = Mathf.Min(71.0f, Mathf.Min(area.Size.X, area.Size.Y) * 0.5f);
        if (edge <= 0f) return;
        for (int col = 0; col < 2; col++)
        for (int row = 0; row < 2; row++)
        {
            var corner = Place(Dir + "focus_corner.png", new Rect2(area.Position + new Vector2(col * (area.Size.X - edge), row * (area.Size.Y - edge)), new Vector2(edge, edge)));
            corner.FlipH = col == 1;
            corner.FlipV = row == 1;
        }
        for (int side = 0; side < 2; side++)
        {
            if (area.Size.Y > edge * 2) Place(Dir + "focus_vertical.png", new Rect2(area.Position.X + side * (area.Size.X - 8), area.Position.Y + edge, 8, area.Size.Y - edge * 2)).FlipH = side == 1;
            if (area.Size.X > edge * 2) Place(Dir + "focus_horizontal.png", new Rect2(area.Position.X + edge, area.Position.Y + side * (area.Size.Y - 8), area.Size.X - edge * 2, 8)).FlipV = side == 1;
        }
    }

    private int Hit(Vector2 at)
    {
        ProjectChoices();
        int best = -1;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < _choices.Count; i++)
        {
            if (!_choices[i].HasPoint(at)) continue;
            float d = at.DistanceSquaredTo(_choices[i].GetCenter());
            if (d < distance) { best = i; distance = d; }
        }
        return best;
    }

    private bool FocusChoice(int index)
    {
        if (_completed || index < 0 || index == _cursor) return false;
        _cursor = index;
        EmitSignal(SignalName.ChoiceHovered);
        QueueRedraw();
        return true;
    }

    public bool HandleHover(Vector2 at) => FocusChoice(Hit(at));

    public void MoveChoice(int delta)
    {
        if (_choices.Count == 0) return;
        if (IsSearch && Mathf.Abs(delta) > 1)
        {
            int submit = _choices.Count - 1;
            int next = _cursor + Mathf.Sign(delta) * _searchColumns;
            if (_cursor == submit) next = delta > 0 ? 0 : Mathf.Max(0, submit - 1);
            FocusChoice(next < 0 || next >= submit ? submit : next);
        }
        else FocusChoice(Mathf.PosMod(_cursor + Mathf.Sign(delta), _choices.Count));
    }

    public bool Advance(Vector2? at = null)
    {
        if (_completed) return false;
        if (_isPrompt)
        {
            int selected = at.HasValue ? Hit(at.Value) : _cursor;
            bool Reject() { Table.PlayUiCue("ui_error"); return false; }
            if (selected < 0 || selected >= _choiceUids.Count) return Reject();
            int uid = _choiceUids[selected];
            if (IsSearch)
            {
                if (uid != 0)
                {
                    if (!_searchPicks.Remove(uid))
                    {
                        if (_searchPicks.Count == 2) return Reject();
                        _searchPicks.Add(uid);
                    }
                    _cursor = selected;
                    QueueRedraw();
                    return true;
                }
                if (!Table.CommitSearch(_searchPicks)) return Reject();
            }
            else if ((!AnyCandidate && selected != _correct) || !Table.CommitPrompt(uid)) return Reject();
        }
        if (_index + 1 < _steps.Count)
        {
            _index++;
            RenderStep();
        }
        else
        {
            if (!Table.ReachedEnd()) return false;
            _completed = true;
            EmitSignal(SignalName.Completed);
        }
        return true;
    }
}
