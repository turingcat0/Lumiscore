using System;
using System.Collections.Generic;
using System.Reflection;
using Lumiscore.Core;
using Lumiscore.Timeline;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace Lumiscore.Editor.Timeline
{
    [CustomTimelineEditor(typeof(StageClipAsset))]
    public class StageClipEditor : ClipEditor
    {
        private const float MultiColorStripeHeight = 4f;
        private const int GradientSampleCount = 12;
        private const int MaxDrawnColors = 16;

        private static readonly Dictionary<Type, FieldInfo> s_ColorFieldCache = new Dictionary<Type, FieldInfo>();
        private static readonly List<Color> s_ColorBuffer = new List<Color>(MaxDrawnColors);

        public override ClipDrawOptions GetClipOptions(TimelineClip clip)
        {
            ClipDrawOptions options = base.GetClipOptions(clip);
            string validationError = StageTimelineSync.GetClipValidationError(clip);
            if (!string.IsNullOrEmpty(validationError))
            {
                options.errorText = validationError;
            }

            if (TryResolveClipColors(clip, s_ColorBuffer) && s_ColorBuffer.Count > 0)
            {
                if (s_ColorBuffer.Count == 1)
                {
                    Color first = s_ColorBuffer[0];
                    options.highlightColor = new Color(first.r, first.g, first.b, 1f);
                }
                else
                {
                    options.highlightColor = Color.clear;
                }
            }

            return options;
        }

        public override void DrawBackground(TimelineClip clip, ClipBackgroundRegion region)
        {
            base.DrawBackground(clip, region);

            if (Event.current.type != EventType.Repaint ||
                !TryResolveClipColors(clip, s_ColorBuffer) ||
                s_ColorBuffer.Count <= 1)
            {
                return;
            }

            Rect rect = region.position;
            int count = s_ColorBuffer.Count;
            float segmentWidth = rect.width / count;
            float stripeY = rect.yMax - MultiColorStripeHeight;

            for (int i = 0; i < count; i++)
            {
                float xMin = rect.x + segmentWidth * i;
                float xMax = i == count - 1 ? rect.xMax : rect.x + segmentWidth * (i + 1);
                float width = xMax - xMin;
                if (width <= 0f)
                {
                    continue;
                }

                Color c = s_ColorBuffer[i];
                EditorGUI.DrawRect(
                    new Rect(xMin, stripeY, width, MultiColorStripeHeight),
                    new Color(c.r, c.g, c.b, 1f));
            }
        }

        public override void OnCreate(TimelineClip clip, TrackAsset track, TimelineClip clonedFrom)
        {
            base.OnCreate(clip, track, clonedFrom);
            StageTimelineSync.HandleClipCreated(clip, track, clonedFrom);
        }

        public override void OnClipChanged(TimelineClip clip)
        {
            base.OnClipChanged(clip);
            StageTimelineSync.HandleClipChanged(clip);
        }

        private static bool TryResolveClipColors(TimelineClip clip, List<Color> output)
        {
            output.Clear();
            if (clip == null ||
                !(clip.GetParentTrack() is StageTrackAsset trackAsset) ||
                !(clip.asset is StageClipAsset clipAsset) ||
                string.IsNullOrEmpty(clipAsset.ClipId))
            {
                return false;
            }

            StageShowAsset showAsset = trackAsset.ShowAsset;
            if (showAsset == null || showAsset.Show == null)
            {
                return false;
            }

            IStageTrack modelTrack = showAsset.Show.FindTrack(trackAsset.TrackId);
            IStageClip modelClip = modelTrack?.FindClip(clipAsset.ClipId);
            StageEffectBase effect = modelClip?.Effect;
            if (effect == null)
            {
                return false;
            }

            Color? explicitColor = effect.GetPreviewColor();
            if (explicitColor.HasValue)
            {
                output.Add(NormalizeDisplayColor(explicitColor.Value));
                return true;
            }

            FieldInfo colorField = GetCachedColorField(effect.GetType());
            if (colorField == null)
            {
                return false;
            }

            object value = colorField.GetValue(effect);
            ExtractColors(value, output);
            return output.Count > 0;
        }

        private static FieldInfo GetCachedColorField(Type effectType)
        {
            if (s_ColorFieldCache.TryGetValue(effectType, out FieldInfo cached))
            {
                return cached;
            }

            FieldInfo found = FindFirstColorField(effectType);
            s_ColorFieldCache[effectType] = found;
            return found;
        }

        private static FieldInfo FindFirstColorField(Type effectType)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type current = effectType; current != null && current != typeof(StageEffectBase) && current != typeof(object); current = current.BaseType)
            {
                FieldInfo[] fields = current.GetFields(flags);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo field = fields[i];
                    if (field.IsNotSerialized || field.IsDefined(typeof(HideInInspector), true))
                    {
                        continue;
                    }

                    bool isSerialized = field.IsPublic || field.IsDefined(typeof(SerializeField), true);
                    if (!isSerialized)
                    {
                        continue;
                    }

                    if (IsSupportedColorFieldType(field.FieldType))
                    {
                        return field;
                    }
                }
            }

            return null;
        }

        private static bool IsSupportedColorFieldType(Type fieldType)
        {
            return fieldType == typeof(Color) ||
                   fieldType == typeof(Color32) ||
                   fieldType == typeof(Color[]) ||
                   fieldType == typeof(List<Color>) ||
                   fieldType == typeof(Gradient);
        }

        private static void ExtractColors(object value, List<Color> output)
        {
            switch (value)
            {
                case Color c:
                    output.Add(NormalizeDisplayColor(c));
                    break;

                case Color32 c32:
                    output.Add(NormalizeDisplayColor(c32));
                    break;

                case Color[] array when array.Length > 0:
                    CollectPalette(array, array.Length, output);
                    break;

                case List<Color> list when list.Count > 0:
                    CollectPalette(list, list.Count, output);
                    break;

                case Gradient gradient:
                    for (int i = 0; i < GradientSampleCount; i++)
                    {
                        float t = GradientSampleCount > 1 ? i / (float)(GradientSampleCount - 1) : 0.5f;
                        output.Add(NormalizeDisplayColor(gradient.Evaluate(t)));
                    }
                    break;
            }
        }

        private static void CollectPalette(IReadOnlyList<Color> source, int count, List<Color> output)
        {
            if (count <= MaxDrawnColors)
            {
                for (int i = 0; i < count; i++)
                {
                    output.Add(NormalizeDisplayColor(source[i]));
                }

                return;
            }

            // Downsample evenly when palette exceeds MaxDrawnColors
            for (int i = 0; i < MaxDrawnColors; i++)
            {
                int index = Mathf.RoundToInt(i * (count - 1) / (float)(MaxDrawnColors - 1));
                output.Add(NormalizeDisplayColor(source[index]));
            }
        }

        private static Color NormalizeDisplayColor(Color raw)
        {
            float maxChannel = Mathf.Max(raw.r, Mathf.Max(raw.g, raw.b));
            if (maxChannel > 1f)
            {
                return new Color(raw.r / maxChannel, raw.g / maxChannel, raw.b / maxChannel, 1f);
            }

            return new Color(Mathf.Clamp01(raw.r), Mathf.Clamp01(raw.g), Mathf.Clamp01(raw.b), 1f);
        }
    }
}
