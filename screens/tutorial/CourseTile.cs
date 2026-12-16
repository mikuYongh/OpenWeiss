using Godot;

namespace WsoGodot.Screens.Tutorial;

public partial class CourseTile : ArtNode
{
    public void Setup(int id, string title, bool selected)
    {
        var frame = AddSprite(Dir + "course_frame.png", new Rect2(-9, -3, 532, 371));
        frame.ShowBehindParent = true;
        AddSprite($"{Dir}course{id + 1:D2}.png", new Rect2(9, 9, 496, 278));
        Ink = new Color("262738");
        TextAt(title, new Vector2(17, 340), 29, 490);
        if (selected)
        {
            ZIndex = 1;
            Scale = new Vector2(1.025f, 1.025f);
        }
        else
        {
            Modulate = new Color(0.78f, 0.78f, 0.82f);
        }
    }
}
