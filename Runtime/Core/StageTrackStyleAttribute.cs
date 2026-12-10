using System;

namespace Lumiscore.Core
{
    /// <summary>
    /// Optional Editor styling metadata for a stage state module's Timeline track.
    /// <see cref="Icon"/> accepts a Unity built-in icon name (e.g. <c>"d_Light Icon"</c>, <c>"d_MoveTool"</c>),
    /// an asset path (<c>"Assets/..."</c> or <c>"Packages/..."</c>), or a <c>Resources</c> texture path.
    /// <see cref="ColorHex"/> accepts an optional HTML color string (e.g. <c>"#FFB84D"</c>) for the track's left accent bar.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class StageTrackStyleAttribute : Attribute
    {
        public string Icon { get; }
        public string ColorHex { get; }

        public StageTrackStyleAttribute(string icon = null, string colorHex = null)
        {
            Icon = icon;
            ColorHex = colorHex;
        }
    }
}
