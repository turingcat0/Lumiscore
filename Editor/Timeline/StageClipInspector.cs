using System;
using Lumiscore.Core;
using Lumiscore.Timeline;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace Lumiscore.Editor.Timeline
{
    [CustomEditor(typeof(StageClipAsset))]
    public class StageClipInspector : UnityEditor.Editor
    {
        private static readonly GUIContent s_EaseInLabel = new GUIContent(
            "Ease In (s)",
            "Transition duration at clip start. Automatically blends from an adjacent previous clip when butt-joined.");
        private static readonly GUIContent s_EaseOutLabel = new GUIContent(
            "Ease Out (s)",
            "Fade-out duration at clip end.");

        private StageShowAsset _cachedShowAsset;
        private SerializedObject _showSerializedObject;

        private void OnDisable()
        {
            DisposeShowSerializedObject();
        }

        public override void OnInspectorGUI()
        {
            StageClipAsset clipAsset = target as StageClipAsset;
            if (clipAsset == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(clipAsset.ClipId))
            {
                EditorGUILayout.HelpBox("This clip is not bound to a StageShow clip yet.", MessageType.Info);
                return;
            }

            if (!TryResolveOwnerTrack(clipAsset, out StageTrackAsset ownerTrack, out TimelineClip ownerClip))
            {
                EditorGUILayout.HelpBox(
                    "Could not find the owning StageTrackAsset in the active Timeline.",
                    MessageType.Warning);
                return;
            }

            StageShowAsset showAsset = ownerTrack.ShowAsset;
            if (showAsset == null || showAsset.Show == null)
            {
                EditorGUILayout.HelpBox("The owning StageTrackAsset has no StageShowAsset assigned.", MessageType.Warning);
                return;
            }

            if (!showAsset.Show.TryGetClipPropertyPath(ownerTrack.TrackId, clipAsset.ClipId, out string clipRelativePath))
            {
                EditorGUILayout.HelpBox(
                    $"Clip '{clipAsset.ClipId}' was not found on track '{ownerTrack.TrackId}' in StageShowAsset '{showAsset.name}'.",
                    MessageType.Warning);
                return;
            }

            EnsureShowSerializedObject(showAsset);
            _showSerializedObject.Update();

            SerializedProperty clipProperty = _showSerializedObject.FindProperty($"_show.{clipRelativePath}");
            if (clipProperty == null)
            {
                EditorGUILayout.HelpBox("Failed to locate serialized clip data in StageShowAsset.", MessageType.Warning);
                return;
            }

            SerializedProperty blendModeProp = clipProperty.FindPropertyRelative("BlendMode");
            SerializedProperty weightProp = clipProperty.FindPropertyRelative("Weight");
            SerializedProperty easeInProp = clipProperty.FindPropertyRelative("EaseInDuration");
            SerializedProperty easeOutProp = clipProperty.FindPropertyRelative("EaseOutDuration");
            SerializedProperty effectProp = clipProperty.FindPropertyRelative("Effect");

            if (blendModeProp != null)
            {
                EditorGUILayout.PropertyField(blendModeProp);
            }

            if (weightProp != null)
            {
                EditorGUILayout.Slider(weightProp, 0f, 1f);
            }

            if (easeInProp != null)
            {
                EditorGUILayout.PropertyField(easeInProp, s_EaseInLabel);
                if (easeInProp.floatValue < 0f)
                {
                    easeInProp.floatValue = 0f;
                }
            }

            if (easeOutProp != null)
            {
                EditorGUILayout.PropertyField(easeOutProp, s_EaseOutLabel);
                if (easeOutProp.floatValue < 0f)
                {
                    easeOutProp.floatValue = 0f;
                }
            }

            EditorGUILayout.Space(6f);
            DrawEffectSection(effectProp);

            if (_showSerializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(showAsset);
                SyncClipViewFromModel(showAsset, ownerTrack, ownerClip, clipAsset.ClipId);
                if (TimelineEditor.GetWindow() != null)
                {
                    TimelineEditor.Refresh(RefreshReason.WindowNeedsRedraw);
                }

                EvaluateActiveDirector();
            }
        }

        private static void DrawEffectSection(SerializedProperty effectProp)
        {
            if (effectProp == null)
            {
                return;
            }

            object effectInstance = effectProp.managedReferenceValue;
            if (effectInstance == null)
            {
                EditorGUILayout.LabelField("Effect", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("No effect is assigned to this clip.", MessageType.Info);
                return;
            }

            string effectName = effectInstance is StageEffectBase effect
                ? effect.GetName()
                : effectInstance.GetType().Name;
            EditorGUILayout.LabelField($"Effect ({effectName})", EditorStyles.boldLabel);

            SerializedProperty iterator = effectProp.Copy();
            SerializedProperty endProperty = effectProp.GetEndProperty();
            bool enterChildren = true;
            bool drewAnyField = false;

            while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, endProperty))
            {
                enterChildren = false;
                drewAnyField = true;
                EditorGUILayout.PropertyField(iterator, includeChildren: true);
            }

            if (!drewAnyField)
            {
                EditorGUILayout.HelpBox("This effect has no configurable parameters.", MessageType.None);
            }
        }

        private void EnsureShowSerializedObject(StageShowAsset showAsset)
        {
            if (_showSerializedObject != null && _cachedShowAsset == showAsset && _showSerializedObject.targetObject == showAsset)
            {
                return;
            }

            DisposeShowSerializedObject();
            _cachedShowAsset = showAsset;
            _showSerializedObject = new SerializedObject(showAsset);
        }

        private void DisposeShowSerializedObject()
        {
            _showSerializedObject?.Dispose();
            _showSerializedObject = null;
            _cachedShowAsset = null;
        }

        private static bool TryResolveOwnerTrack(
            StageClipAsset clipAsset,
            out StageTrackAsset ownerTrack,
            out TimelineClip ownerClip)
        {
            ownerTrack = null;
            ownerClip = null;

            TimelineAsset inspectedTimeline = TimelineEditor.inspectedAsset;
            if (TryFindOwnerTrackInTimeline(inspectedTimeline, clipAsset, out ownerTrack, out ownerClip))
            {
                return true;
            }

            string assetPath = AssetDatabase.GetAssetPath(clipAsset);
            if (!string.IsNullOrEmpty(assetPath))
            {
                TimelineAsset mainTimeline = AssetDatabase.LoadMainAssetAtPath(assetPath) as TimelineAsset;
                if (mainTimeline != null && mainTimeline != inspectedTimeline &&
                    TryFindOwnerTrackInTimeline(mainTimeline, clipAsset, out ownerTrack, out ownerClip))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindOwnerTrackInTimeline(
            TimelineAsset timelineAsset,
            StageClipAsset clipAsset,
            out StageTrackAsset ownerTrack,
            out TimelineClip ownerClip)
        {
            ownerTrack = null;
            ownerClip = null;
            if (timelineAsset == null || clipAsset == null)
            {
                return false;
            }

            foreach (TrackAsset track in timelineAsset.GetOutputTracks())
            {
                if (!(track is StageTrackAsset stageTrack))
                {
                    continue;
                }

                foreach (TimelineClip clip in stageTrack.GetClips())
                {
                    if (clip != null && clip.asset == clipAsset)
                    {
                        ownerTrack = stageTrack;
                        ownerClip = clip;
                        return true;
                    }
                }
            }

            return false;
        }

        private static void SyncClipViewFromModel(
            StageShowAsset showAsset,
            StageTrackAsset ownerTrack,
            TimelineClip ownerClip,
            string clipId)
        {
            if (showAsset?.Show == null || ownerTrack == null || ownerClip == null || string.IsNullOrEmpty(clipId))
            {
                return;
            }

            IStageClip modelClip = showAsset.Show.FindTrack(ownerTrack.TrackId)?.FindClip(clipId);
            if (modelClip == null)
            {
                return;
            }

            bool changed = false;
            string expectedName = modelClip.GetDisplayName();
            if (ownerClip.displayName != expectedName)
            {
                ownerClip.displayName = expectedName;
                changed = true;
            }

            float targetEaseIn = Mathf.Max(0f, modelClip.EaseInDuration);
            float targetEaseOut = Mathf.Max(0f, modelClip.EaseOutDuration);
            if (Mathf.Abs((float)ownerClip.easeInDuration - targetEaseIn) > 1e-4f)
            {
                ownerClip.easeInDuration = targetEaseIn;
                changed = true;
            }

            if (Mathf.Abs((float)ownerClip.easeOutDuration - targetEaseOut) > 1e-4f)
            {
                ownerClip.easeOutDuration = targetEaseOut;
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(ownerTrack);
                if (TimelineEditor.GetWindow() != null)
                {
                    TimelineEditor.Refresh(RefreshReason.ContentsModified | RefreshReason.WindowNeedsRedraw);
                }
            }
        }

        private static void EvaluateActiveDirector()
        {
            if (TimelineEditor.inspectedDirector != null)
            {
                TimelineEditor.inspectedDirector.Evaluate();
                SceneView.RepaintAll();
            }
        }
    }
}
