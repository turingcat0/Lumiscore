using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

namespace Lumiscore.Core
{
    /// <summary>
    /// Non-generic serializable base class for all stage effects stored under <c>[SerializeReference]</c>.
    /// Concrete subclasses must be non-generic and marked <see cref="SerializableAttribute"/>.
    /// </summary>
    [Serializable]
    public abstract class StageEffectBase
    {
        [SerializeField] private StagePresetManager _presets = new StagePresetManager();

        public StagePresetManager Presets => _presets;

        /// <summary>
        /// Returns the display name shown for this effect in Editor UI and Timeline views.
        /// Defaults to the concrete class name.
        /// </summary>
        public virtual string GetName() => GetType().Name;

        /// <summary>
        /// Optional tint color displayed on the Timeline clip in the Editor.
        /// Return <c>null</c> to fall back to automatic detection from serialized color fields.
        /// </summary>
        public virtual Color? GetPreviewColor() => null;

        /// <summary>
        /// Deep-clones this effect for clip duplication (e.g., Ctrl+D in Timeline) via reflection,
        /// preserving <see cref="UnityEngine.Object"/> references while cloning arrays, curves, and gradients.
        /// </summary>
        public virtual StageEffectBase Clone()
        {
            var visited = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);
            return (StageEffectBase)DeepCloneObject(this, visited);
        }

        private static object DeepCloneObject(object source, Dictionary<object, object> visited)
        {
            if (source == null)
            {
                return null;
            }

            Type type = source.GetType();
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal))
            {
                return source;
            }

            if (source is UnityEngine.Object || type == typeof(Type) || typeof(Delegate).IsAssignableFrom(type))
            {
                return source;
            }

            if (source is AnimationCurve curve)
            {
                return new AnimationCurve(curve.keys)
                {
                    preWrapMode = curve.preWrapMode,
                    postWrapMode = curve.postWrapMode
                };
            }

            if (source is Gradient gradient)
            {
                var copy = new Gradient { mode = gradient.mode };
                copy.SetKeys(gradient.colorKeys, gradient.alphaKeys);
                return copy;
            }

            if (!type.IsValueType && visited.TryGetValue(source, out object existing))
            {
                return existing;
            }

            if (type.IsArray)
            {
                var srcArray = (Array)source;
                Type elemType = type.GetElementType();
                Array dstArray = Array.CreateInstance(elemType, srcArray.Length);
                visited[source] = dstArray;
                for (int i = 0; i < srcArray.Length; i++)
                {
                    dstArray.SetValue(DeepCloneObject(srcArray.GetValue(i), visited), i);
                }

                return dstArray;
            }

            object clone = type.IsValueType
                ? Activator.CreateInstance(type)
                : FormatterServices.GetUninitializedObject(type);

            if (!type.IsValueType)
            {
                visited[source] = clone;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                FieldInfo[] fields = current.GetFields(flags);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo field = fields[i];
                    if (field.IsNotSerialized)
                    {
                        continue;
                    }

                    object value = field.GetValue(source);
                    field.SetValue(clone, DeepCloneObject(value, visited));
                }
            }

            return clone;
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();

            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }
}
