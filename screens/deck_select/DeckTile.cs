using Godot;
using WsoGodot.UiRuntime;

namespace WsoGodot.Screens.DeckSelect;

[Tool]
public partial class DeckTile : Node2D
{
    [Export] public string DeckName { get; set; } = "";
    [Export] public Texture2D Portrait { get; set; }
    [Export] public Texture2D Landscape { get; set; }
    [Export] public Texture2D NameArt { get; set; }

    public string DisplayName { get; set; } = "";

    public override void _Ready()
    {
        GetNode<Sprite2D>("Portrait").Texture = Portrait;
        GetNode<Sprite2D>("Landscape").Texture = Landscape;
        GetNode<Sprite2D>("Name").Texture = NameArt;
    }

    public void SetFocused(bool active)
    {
        GetNode<Sprite2D>("Plate").Visible = !active;
        GetNode<Sprite2D>("FocusedPlate").Visible = active;
        GetNode<Sprite2D>("Focus").Visible = active;
        GetNode<Sprite2D>("Name").Modulate = active ? OfficialWindow.InkDark : new Color("e9ebef");
    }

    public bool ContainsPoint(Vector2 viewportPoint) =>
        new Rect2(0, 0, 343, 238).HasPoint(GetGlobalTransformWithCanvas().AffineInverse() * viewportPoint);
}
