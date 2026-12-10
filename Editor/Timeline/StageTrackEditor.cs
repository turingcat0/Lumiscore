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
    [CustomTimelineEditor(typeof(StageTrackAsset))]
    public class StageTrackEditor : TrackEditor
    {
        private readonly struct ResolvedTrackStyle
        {
            public readonly Texture2D Icon;
            public readonly bool HasColor;
            public readonly Color TrackColor;

            public ResolvedTrackStyle(Texture2D icon, bool hasColor, Color trackColor)
            {
                Icon = icon;
                HasColor = hasColor;
                TrackColor = trackColor;
            }
        }

        private static readonly Dictionary<Type, ResolvedTrackStyle> s_StyleCache =
            new Dictionary<Type, ResolvedTrackStyle>();

        public override TrackDrawOptions GetTrackOptions(TrackAsset track, UnityEngine.Object binding)
        {
            TrackDrawOptions options = base.GetTrackOptions(track, binding);

            if (track is StageTrackAsset stageTrack)
            {
                Type moduleType = stageTrack.ResolveModuleType();
                if (moduleType != null)
                {
                    ResolvedTrackStyle style = GetStyle(moduleType);
                    if (style.Icon != null)
                    {
                        options.icon = style.Icon;
                    }

                    if (style.HasColor)
                    {
                        options.trackColor = style.TrackColor;
                    }
                }
            }

            return options;
        }

        public override void OnCreate(TrackAsset track, TrackAsset copiedFrom)
        {
            base.OnCreate(track, copiedFrom);
        }

        public override void OnTrackChanged(TrackAsset track)
        {
            base.OnTrackChanged(track);
            StageTimelineSync.HandleTrackChanged(track);
        }

        private static ResolvedTrackStyle GetStyle(Type moduleType)
        {
            if (s_StyleCache.TryGetValue(moduleType, out ResolvedTrackStyle cached))
            {
                return cached;
            }

            StageTrackStyleAttribute attr = moduleType.GetCustomAttribute<StageTrackStyleAttribute>(inherit: false);
            if (attr == null)
            {
                var empty = default(ResolvedTrackStyle);
                s_StyleCache[moduleType] = empty;
                return empty;
            }

            Texture2D icon = ResolveIcon(attr.Icon);
            Color parsedColor = default;
            bool hasColor = !string.IsNullOrEmpty(attr.ColorHex) &&
                            ColorUtility.TryParseHtmlString(attr.ColorHex, out parsedColor);
            var resolved = new ResolvedTrackStyle(icon, hasColor, parsedColor);
            s_StyleCache[moduleType] = resolved;
            return resolved;
        }

        private static Texture2D ResolveIcon(string icon)
        {
            if (string.IsNullOrEmpty(icon))
            {
                return null;
            }

            if (icon.StartsWith("Assets/", StringComparison.Ordinal) ||
                icon.StartsWith("Packages/", StringComparison.Ordinal))
            {
                return AssetDatabase.LoadAssetAtPath<Texture2D>(icon);
            }

            Texture2D builtIn = EditorGUIUtility.FindTexture(icon);
            if (builtIn != null)
            {
                return builtIn;
            }

            Texture2D resource = Resources.Load<Texture2D>(icon);
            if (resource != null)
            {
                return resource;
            }

            GUIContent content = EditorGUIUtility.IconContent(icon);
            return content != null ? content.image as Texture2D : null;
        }
    }
}
