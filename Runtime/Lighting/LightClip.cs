using System;
using Lumiscore.Core;
using UnityEngine;

namespace Lumiscore.Lighting
{
    [Serializable]
    public class LightClip<TModule> : IStageClip
        where TModule : class, ILightStateModule
    {
        [SerializeField] private string _id;
        [SerializeField] private string _name;
        [SerializeField] private float _startTime;
        [SerializeField] private float _endTime;
        [SerializeField] private StageBlendMode _blendMode = StageBlendMode.Override;
        [SerializeField] private float _weight = 1f;
        [SerializeField] private float _easeInDuration;
        [SerializeField] private float _easeOutDuration;
        [SerializeReference] private StageEffectBase _effect;

        public string Id => _id;

        public string Name
        {
            get => _name;
            set => _name = value ?? string.Empty;
        }

        public float StartTime
        {
            get => _startTime;
            set => _startTime = value;
        }

        public float EndTime
        {
            get => _endTime;
            set => _endTime = value;
        }

        public StageBlendMode BlendMode
        {
            get => _blendMode;
            set => _blendMode = value;
        }

        public float Weight
        {
            get => _weight;
            set => _weight = value;
        }

        public float EaseInDuration
        {
            get => _easeInDuration;
            set => _easeInDuration = value;
        }

        public float EaseOutDuration
        {
            get => _easeOutDuration;
            set => _easeOutDuration = value;
        }

        public LightEffectBase<TModule> Effect
        {
            get => _effect as LightEffectBase<TModule>;
            set => _effect = value;
        }

        StageEffectBase IStageClip.Effect => _effect;

        public string GetDisplayName()
        {
            if (!string.IsNullOrEmpty(_name))
            {
                return _name;
            }

            if (_effect != null)
            {
                string effectName = _effect.GetName();
                if (!string.IsNullOrEmpty(effectName))
                {
                    return effectName;
                }
            }

            return "Empty";
        }

        public bool TrySetEffect(StageEffectBase effect)
        {
            if (effect == null)
            {
                _effect = null;
                return true;
            }

            if (effect is LightEffectBase<TModule>)
            {
                _effect = effect;
                return true;
            }

            return false;
        }

        public float Duration => _endTime - _startTime;

        public LightClip()
            : this(null)
        {
        }

        public LightClip(string id)
        {
            _id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;
        }

        public bool IsActiveAt(float timelineTime)
            => timelineTime >= _startTime && timelineTime <= _endTime;
    }
}
