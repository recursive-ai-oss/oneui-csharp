using OneUI.Components;

namespace OneUI.TestLibrary;

/// <summary>A check-mark icon drawn as inline SVG.</summary>
public partial class LibIcon
{
    /// <summary>The icon's width and height in CSS pixels.</summary>
    [Param]
    public partial int Size { get; set; }

    /// <summary>The stroke colour, any CSS colour.</summary>
    [Param]
    public partial string Color { get; set; }

    /// <summary>Creates the icon at 16 px in the current text colour.</summary>
    public LibIcon()
    {
        Size = 16;
        Color = "currentColor";
    }
}
