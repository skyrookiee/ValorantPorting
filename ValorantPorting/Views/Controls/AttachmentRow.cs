namespace ValorantPorting.Views.Controls;

// One row in the weapon panel's attachment browser: the 15 normalized attachment data assets, not the 11,929
// packages beneath them.
public sealed class AttachmentRow
{
    public string Label { get; init; } = "";
    public string Details { get; init; } = "";
}
