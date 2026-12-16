using System;
using System.Collections.Generic;
using Godot;
using WsoGodot.Screens.Language;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.DeckSelect;

public partial class DeckSelect : Node2D
{
    [Signal] public delegate void DeckSelectedEventHandler(string deckName);
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void SelectionChangedEventHandler();
    [Signal] public delegate void ConfirmSoundEventHandler();
    [Signal] public delegate void CancelSoundEventHandler();

    public string LanguageCode
    {
        get => _languageCode;
        set
        {
            _languageCode = Array.IndexOf(LanguageScreen.Codes, value) >= 0 ? value : "en";
            if (IsNodeReady())
                RefreshLanguage();
        }
    }

    private const string BasePath = "res://screens/deck_select/";
    private const int Columns = 5;
    private static readonly int[] TitleGroups = [1, 2, 3, 4, 4, 4, 4, 4, 1, 5, 6, 7];
    private DeckBars _bars;

    private readonly List<int> _visibleIndices = new();
    private DeckTile[] _tiles;
    private Node2D _filterPanel;
    private Node2D _rows;
    private string _languageCode = "en";
    private int _selectedIndex;
    private int _activeFilter;
    private int _filterCursor;

    public override void _Ready()
    {
        _bars = GetNode<DeckBars>("Bars");
        _filterPanel = GetNode<Node2D>("FilterPanel");
        _rows = _filterPanel.GetNode<Node2D>("Rows");
        var decks = GetNode<Node2D>("Decks");
        _tiles = new DeckTile[decks.GetChildCount()];
        for (int i = 0; i < _tiles.Length; i++)
            _tiles[i] = decks.GetChild<DeckTile>(i);
        for (int group = 0; group < _rows.GetChildCount(); group++)
        {
            int count = 0;
            for (int i = 0; i < _tiles.Length; i++)
                if (MatchesGroup(i, group)) count++;
            var number = new Node2D { Name = "Count" };
            _rows.GetChild<Node2D>(group).AddChild(number);
            number.Draw += () => OfficialFont.DrawInBox(number, OfficialFont.GetGothic("en"),
                new Rect2(773, 12, 84, 32), count.ToString(), OfficialWindow.InkDark, HorizontalAlignment.Right);
        }
        RefreshLanguage();
        ApplyFilter(0);
    }

    private void RefreshLanguage()
    {
        var regions = ScreenAssets.ReadTable(BasePath + "locale/regions.json")[LanguageCode].AsGodotDictionary();
        var labels = ScreenAssets.ReadTable(BasePath + "locale/labels.json")[LanguageCode].AsGodotDictionary();
        var decks = labels["decks"].AsGodotDictionary();
        var atlas = ScreenAssets.Png(BasePath + $"locale/{LanguageCode}.png");

        AtlasTexture Art(string key) => new()
        {
            Atlas = atlas,
            Region = ScreenAssets.Rect(regions[key]),
            FilterClip = true
        };

        _bars.SetLanguage(LanguageCode, labels);
        var heading = _filterPanel.GetNode<Sprite2D>("Heading");
        heading.Texture = Art("filter_heading");
        heading.Modulate = OfficialWindow.InkDark;
        heading.Position = new Vector2(960f - heading.Texture.GetWidth() * heading.Scale.X / 2f, heading.Position.Y);
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i].DisplayName = decks[_tiles[i].DeckName].AsString();
            _tiles[i].GetNode<Sprite2D>("Name").Texture = Art($"deck{i}");
        }
        for (int i = 0; i < _rows.GetChildCount(); i++)
        {
            var title = _rows.GetChild<Node2D>(i).GetNode<Sprite2D>("Title");
            title.Texture = Art($"filter{i}");
            title.Modulate = OfficialWindow.InkDark;
        }
    }

    private static bool MatchesGroup(int index, int group) => group == 0 || group == TitleGroups[index];

    public void ApplyFilter(int group)
    {
        if (group < 0 || group >= _rows.GetChildCount())
            return;
        _activeFilter = group;
        _visibleIndices.Clear();
        for (int i = 0; i < _tiles.Length; i++)
        {
            var tile = _tiles[i];
            tile.Visible = MatchesGroup(i, group);
            tile.SetFocused(false);
            if (!tile.Visible)
                continue;
            int slot = _visibleIndices.Count;
            tile.Position = new Vector2(61 + 364 * (slot % Columns), 173 + 265 * (slot / Columns));
            _visibleIndices.Add(i);
        }
        _bars.SetCount(_visibleIndices.Count);
        if (_visibleIndices.Count > 0) SelectIndex(_visibleIndices[0]);
        _filterPanel.Hide();
    }

    public void SelectIndex(int index)
    {
        if (!_visibleIndices.Contains(index))
            return;
        bool changed = _selectedIndex != index;
        _tiles[_selectedIndex].SetFocused(false);
        _selectedIndex = index;
        _tiles[_selectedIndex].SetFocused(true);
        if (changed)
            EmitSignal(SignalName.SelectionChanged);
    }

    public void ConfirmSelection()
    {
        if (_visibleIndices.Contains(_selectedIndex))
            EmitSignal(SignalName.DeckSelected, _tiles[_selectedIndex].DeckName);
    }

    private void CloseFilter(bool apply)
    {
        if (apply) ApplyFilter(_filterCursor);
        else _filterPanel.Hide();
        EmitSignal(apply ? SignalName.ConfirmSound : SignalName.CancelSound);
    }

    public void ShowFilter()
    {
        _filterPanel.Show();
        _filterPanel.Modulate = new Color(1, 1, 1, 0f);
        CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out)
            .TweenProperty(_filterPanel, "modulate:a", 1f, 0.14);
        SetFilterCursor(_activeFilter, false);
        EmitSignal(SignalName.ConfirmSound);
    }

    public void SetFilterCursor(int index, bool notify = true)
    {
        int next = Mathf.Clamp(index, 0, _rows.GetChildCount() - 1);
        bool changed = notify && _filterCursor != next;
        _filterCursor = next;
        for (int i = 0; i < _rows.GetChildCount(); i++)
        {
            var row = _rows.GetChild<Node2D>(i);
            bool focused = i == _filterCursor;
            row.GetNode<Sprite2D>("FocusedPlate").Visible = focused;
            row.GetNode<Sprite2D>("Plate").Visible = !focused;
        }
        if (changed)
            EmitSignal(SignalName.SelectionChanged);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree())
            return;

        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.L } or
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder })
        {
            if (_filterPanel.Visible)
                CloseFilter(false);
            else
                ShowFilter();
        }
        else if (@event is InputEventMouse mouse)
        {
            if (!PointerEvent(mouse))
                return;
        }
        else if (_filterPanel.Visible)
        {
            if (@event.IsActionPressed("ui_up", true))
                SetFilterCursor(_filterCursor - 1);
            else if (@event.IsActionPressed("ui_down", true))
                SetFilterCursor(_filterCursor + 1);
            else if (@event.IsActionPressed("ui_accept"))
                CloseFilter(true);
            else if (@event.IsActionPressed("ui_cancel"))
                CloseFilter(false);
        }
        else
        {
            int slot = _visibleIndices.IndexOf(_selectedIndex);
            int next = slot;
            int last = _visibleIndices.Count - 1;
            if (@event.IsActionPressed("ui_left", true) && slot % Columns > 0)
                next--;
            else if (@event.IsActionPressed("ui_right", true) && slot % Columns < Columns - 1)
                next++;
            else if (@event.IsActionPressed("ui_up", true))
                next -= Columns;
            else if (@event.IsActionPressed("ui_down", true) && slot - slot % Columns + Columns <= last)
                next = Mathf.Min(last, slot + Columns);
            else if (@event.IsActionPressed("ui_accept"))
                ConfirmSelection();
            else if (@event.IsActionPressed("ui_cancel"))
                EmitSignal(SignalName.BackRequested);
            else
                return;

            if (next != slot && next >= 0 && next <= last)
                SelectIndex(_visibleIndices[next]);
        }
        GetViewport().SetInputAsHandled();
    }

    private bool PointerEvent(InputEventMouse mouse)
    {
        bool click = ScreenAssets.IsLeftClick(mouse);
        var point = ((InputEventMouse)MakeInputLocal(mouse)).Position;
        if (_filterPanel.Visible)
        {
            for (int i = 0; i < _rows.GetChildCount(); i++)
            {
                var row = _rows.GetChild<Node2D>(i);
                if (!new Rect2(row.Position, new Vector2(900, 56)).HasPoint(point))
                    continue;
                SetFilterCursor(i);
                if (click)
                    CloseFilter(true);
                return true;
            }
            if (click && (DeckBars.BackButton.HasPoint(point) || DeckBars.FilterButton.HasPoint(point)))
                CloseFilter(false);
            return true;
        }
        if (click && DeckBars.FilterButton.HasPoint(point))
        {
            ShowFilter();
            return true;
        }
        if (click && DeckBars.BackButton.HasPoint(point))
        {
            EmitSignal(SignalName.BackRequested);
            return true;
        }
        for (int i = 0; i < _tiles.Length; i++)
        {
            if (!_tiles[i].Visible || !_tiles[i].ContainsPoint(mouse.Position))
                continue;
            SelectIndex(i);
            if (click)
                ConfirmSelection();
            return true;
        }
        return false;
    }
}
