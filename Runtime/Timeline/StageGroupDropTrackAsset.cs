using System.ComponentModel;
using Lumiscore.Lighting;
using UnityEngine.Timeline;

namespace Lumiscore.Timeline
{
    /// <summary>
    /// Lightweight drop-target proxy track bound to <see cref="LightGroup"/> so dragging a
    /// <see cref="LightGroup"/> from Stage Hierarchy into Unity Timeline automatically expands
    /// into its <see cref="GroupTrack"/> and typed <see cref="StageTrackAsset"/> tracks.
    /// </summary>
    [DisplayName("Lumiscore/Light Group")]
    [TrackBindingType(typeof(LightGroup))]
    [TrackColor(0.25f, 0.65f, 0.95f)]
    public sealed class StageGroupDropTrackAsset : TrackAsset
    {
    }
}
