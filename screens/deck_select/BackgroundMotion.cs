using Godot;

namespace WsoGodot.Screens.DeckSelect;

public partial class BackgroundMotion : Node2D
{
    private Node2D _upper;
    private Node2D _lower;
    private float _frame;

    public override void _Ready()
    {
        _upper = GetNode<Node2D>("Upper");
        _lower = GetNode<Node2D>("Lower");
    }

    public override void _Process(double delta)
    {
        // Common GTX 3355 WAIT V2, clips 42/43. Interpolate the three observed keys.
        _frame = Mathf.PosMod(_frame + (float)delta * 60f, 400f);
        float t = _frame / 200f;
        if (t <= 1f)
        {
            _upper.Position = new Vector2(1412, 2) + new Vector2(-260, -200).Lerp(Vector2.Zero, t);
            _lower.Position = new Vector2(512, 1078) + new Vector2(250, 200).Lerp(Vector2.Zero, t);
        }
        else
        {
            _upper.Position = new Vector2(1412, 2) + new Vector2(800, 600) * (t - 1f);
            _lower.Position = new Vector2(512, 1078) + new Vector2(-810, -600) * (t - 1f);
        }
        Modulate = new Color(Modulate, (1f - Mathf.Abs(t - 1f)) * (1638f / 4096f));
    }
}
