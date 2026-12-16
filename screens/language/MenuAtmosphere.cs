using Godot;
using Godot.Collections;

namespace WsoGodot.Screens.Language;

public partial class MenuAtmosphere : Sprite2D
{
    [Export] public Resource FrameData { get; set; }

    private const double FramesPerSecond = 30.0;
    private static readonly Vector2 CanvasSize = new(1920, 1080);
    private Array _frames;
    private ImageTexture _texture;
    private double _elapsed;
    private int _frame = -1;

    public override void _Ready()
    {
        _frames = FrameData.GetMeta("frames").AsGodotArray();
        if (_frames.Count == 0)
        {
            SetProcess(false);
            return;
        }
        ShowFrame(0);
    }

    public override void _Process(double delta)
    {
        _elapsed = Mathf.PosMod(_elapsed + delta, _frames.Count / FramesPerSecond);
        ShowFrame((int)(_elapsed * FramesPerSecond));
    }

    private void ShowFrame(int frame)
    {
        if (frame == _frame)
            return;
        _frame = frame;

        using var image = new Image();
        if (image.LoadWebpFromBuffer(_frames[frame].AsByteArray()) != Error.Ok)
            return;
        if (_texture == null)
        {
            _texture = ImageTexture.CreateFromImage(image);
            Texture = _texture;
            Scale = CanvasSize / image.GetSize();
        }
        else
            _texture.Update(image);
    }
}
