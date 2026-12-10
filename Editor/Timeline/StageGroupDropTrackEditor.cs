using Lumiscore.Lighting;
using Lumiscore.Timeline;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Lumiscore.Editor.Timeline
{
    [CustomTimelineEditor(typeof(StageGroupDropTrackAsset))]
    public sealed class StageGroupDropTrackEditor : TrackEditor
    {
        public override void OnCreate(TrackAsset track, TrackAsset copiedFrom)
        {
            base.OnCreate(track, copiedFrom);

            if (copiedFrom != null || !(track is StageGroupDropTrackAsset dropTrack))
            {
                return;
            }

            // Defer one tick so Unity finishes assigning the dragged LightGroup binding to PlayableDirector
            EditorApplication.delayCall += () => ExpandDroppedLightGroup(dropTrack);
        }

        private static void ExpandDroppedLightGroup(StageGroupDropTrackAsset dropTrack)
        {
            if (dropTrack == null)
            {
                return;
            }

            TimelineAsset timelineAsset = dropTrack.timelineAsset;
            PlayableDirector director = TimelineEditor.inspectedDirector;
            LightGroup droppedGroup = director != null
                ? director.GetGenericBinding(dropTrack) as LightGroup
                : null;

            if (droppedGroup != null && timelineAsset != null)
            {
                StageController controller = director.GetComponent<StageController>();
                if (controller == null)
                {
                    controller = droppedGroup.GetComponentInParent<StageController>();
                }

                if (controller != null)
                {
                    StageSceneSync.AddGroupToTimeline(controller, droppedGroup, timelineAsset);
                }
            }

            if (timelineAsset != null)
            {
                timelineAsset.DeleteTrack(dropTrack);
                TimelineEditor.Refresh(RefreshReason.ContentsAddedOrRemoved);
            }
        }
    }
}
