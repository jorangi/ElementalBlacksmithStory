using System;
using System.Collections.Generic;
using R3;

namespace ElementalBlacksmithStory.Data
{
    public class Stat : IDisposable
    {
        private static uint _nextModId = 1;
        private readonly ReactiveProperty<float> _value = new();
        private float _baseValue = 0f;
        public float BaseValue
        {
            get => _baseValue;
            private set
            {
                _baseValue = value;
                _value.Value = CalculateValue();
            }
        }
        public void SetBaseValue(float baseValue)
        {
            BaseValue = baseValue;
        }
        public float Value => _value.Value;
        public ReadOnlyReactiveProperty<float> ValueProperty => _value;

        private readonly List<StatModifier> statModifiers = new();
        public Stat(float baseValue, IReadOnlyList<StatModifier> modifiers = null)
        {
            _baseValue = baseValue;
            if (modifiers != null)
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    statModifiers.Add(modifiers[i]);
                }
            }
            _value.Value = CalculateValue();
        }
        public ModifierHandle AddModifier(StatModifier modifier)
        {
            modifier.Id = _nextModId++;
            statModifiers.Add(modifier);
            _value.Value = CalculateValue();
            return new ModifierHandle(this, modifier.Id);
        }
        public bool RemoveModifier(uint modId)
        {
            for (int i = 0; i < statModifiers.Count; i++)
            {
                if (statModifiers[i].Id == modId)
                {
                    statModifiers[i] = statModifiers[^1];
                    statModifiers.RemoveAt(statModifiers.Count - 1);
                    _value.Value = CalculateValue();
                    return true;
                }
            }
            return false;
        }
        private float CalculateValue()
        {
            float finalValue = _baseValue;
            float sumPercentAdd = 0f;
            for (int i = 0; i < statModifiers.Count; i++)
            {
                StatModifier mod = statModifiers[i];
                switch (mod.ModifierType)
                {
                    case StatModifierType.Flat:
                        finalValue += mod.Value;
                        break;
                    case StatModifierType.Add:
                        sumPercentAdd += mod.Value;
                        break;
                    case StatModifierType.Multiply:
                        finalValue *= 1f + mod.Value;
                        break;
                }
            }
            finalValue *= 1f + sumPercentAdd;
            return finalValue;
        }
        public void Dispose()
        {
            _value.Dispose();
        }
    }
}