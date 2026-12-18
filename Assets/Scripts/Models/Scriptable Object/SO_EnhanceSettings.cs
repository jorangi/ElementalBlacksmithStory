using System;
using System.Collections.Generic;
using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    /// <summary>
    /// +99강 달성 시 부여되는 스탯별 최대 고정 보너스 정의
    /// </summary>
    [Serializable]
    public struct EnhanceStatBonus
    {
        public StatType statType;
        public float maxFlatBonus;
    }

    /// <summary>
    /// +N 강화 확률, 비용 배율, 판매가 보너스, 고정 스탯 보너스, 잠긴 룬 해제 배율을 관리하는 밸런스 설정 ScriptableObject
    /// </summary>
    [CreateAssetMenu(fileName = "SO_EnhanceSettings", menuName = "Scriptable Objects/SO_EnhanceSettings")]
    public class SO_EnhanceSettings : ScriptableObject
    {
        public const int MaxEnhanceLevel = 99;
        public const int DefaultEnhanceSuccessStep = 1;
        public const int DefaultEnhanceFailureDrop = 1;
        public const float DefaultLockedRuneUnequipCostMultiplier = 2.0f;
        public const ulong DefaultMinRuneActionCost = 100UL;
        public const float DefaultRuneValueCostRatio = 0.3f;
        public const float DefaultWeaponValueCostRatio = 0.05f;
        public const float DefaultFallbackSuccessChance = 0.55f;

        [Header("1. +N 강화 성공 확률 곡선")]
        [Tooltip("X축: 현재 강화 비율 (0 = +0, 1 = +99), Y축: 성공 확률 (0.0 ~ 1.0)")]
        [SerializeField] private AnimationCurve _successChanceCurve = CreateDefaultSuccessChanceCurve();
        [Range(0f, 1f)]
        [SerializeField] private float _minSuccessChance = 0.05f;
        [Range(0f, 1f)]
        [SerializeField] private float _maxSuccessChance = 1.0f;

        [Header("2. +N 강화 골드 비용 배율 곡선")]
        [Tooltip("X축: 현재 강화 비율 (0 = +0, 1 = +99), Y축: 기본 강화 비용(enhanceCost) 대비 배율")]
        [SerializeField] private AnimationCurve _costMultiplierCurve = CreateDefaultCostMultiplierCurve();

        [Header("3. +N 판매가 보너스 곡선")]
        [Tooltip("X축: 강화 비율 (0 = +0, 1 = +99), Y축: 보너스 진행률 (0.0 ~ 1.0, 예: (N/99)^2)")]
        [SerializeField] private AnimationCurve _sellPriceBonusCurve = CreateQuadraticCurve();
        [Tooltip("+99강 달성 시 기본 판매가에 추가로 더해지는 최대 배율 (예: 9.0이면 +99강 시 총 10배)")]
        [SerializeField] private float _maxSellPriceBonusMultiplier = 9.0f;

        [Header("4. +N 고정 스탯 보너스 곡선 (모든 무기 공통 고정값)")]
        [Tooltip("X축: 강화 비율 (0 = +0, 1 = +99), Y축: 보너스 진행률 (0.0 ~ 1.0, 예: (N/99)^2)")]
        [SerializeField] private AnimationCurve _statBonusCurve = CreateQuadraticCurve();
        [Tooltip("스탯별 +99강 기준 최대 고정 가산치")]
        [SerializeField] private List<EnhanceStatBonus> _maxStatBonuses = new List<EnhanceStatBonus>
        {
            new EnhanceStatBonus { statType = StatType.ATK, maxFlatBonus = 50f }
        };

        [Header("5. 강화 증감 및 잠긴 룬 해제 규칙")]
        [Min(1)]
        [SerializeField] private int _defaultSuccessStep = DefaultEnhanceSuccessStep;
        [Min(1)]
        [SerializeField] private int _defaultFailureDrop = DefaultEnhanceFailureDrop;
        [Tooltip("잠긴 룬 해제 시 일반 해제 비용 대비 배율 (기본 2배)")]
        [Min(1f)]
        [SerializeField] private float _lockedRuneUnequipCostMultiplier = DefaultLockedRuneUnequipCostMultiplier;
        [Tooltip("단일 룬 장착·해제 최소 골드 비용")]
        [SerializeField] private ulong _minRuneActionCost = DefaultMinRuneActionCost;
        [Tooltip("단일 룬 장착·해제 시 룬 가치 반영 비율")]
        [Range(0f, 1f)]
        [SerializeField] private float _runeValueCostRatio = DefaultRuneValueCostRatio;
        [Tooltip("단일 룬 장착·해제 시 무기 가치 반영 비율")]
        [Range(0f, 1f)]
        [SerializeField] private float _weaponValueCostRatio = DefaultWeaponValueCostRatio;

        public int DefaultSuccessStep => _defaultSuccessStep > 0 ? _defaultSuccessStep : DefaultEnhanceSuccessStep;
        public int DefaultFailureDrop => _defaultFailureDrop > 0 ? _defaultFailureDrop : DefaultEnhanceFailureDrop;
        public float LockedRuneUnequipCostMultiplier => _lockedRuneUnequipCostMultiplier > 0f ? _lockedRuneUnequipCostMultiplier : DefaultLockedRuneUnequipCostMultiplier;
        public ulong MinRuneActionCost => _minRuneActionCost > 0UL ? _minRuneActionCost : DefaultMinRuneActionCost;
        public float RuneValueCostRatio => _runeValueCostRatio >= 0f ? _runeValueCostRatio : DefaultRuneValueCostRatio;
        public float WeaponValueCostRatio => _weaponValueCostRatio >= 0f ? _weaponValueCostRatio : DefaultWeaponValueCostRatio;
        public IReadOnlyList<EnhanceStatBonus> MaxStatBonuses => _maxStatBonuses;

        /// <summary>
        /// 현재 강화 수치(+N)에서 다음 강화 시도의 성공 확률 반환 (0.0 ~ 1.0, 1% 정수 단위 반올림)
        /// </summary>
        public float GetSuccessChance(int currentLevel)
        {
            float t = NormalizeLevel(currentLevel);
            float raw = _successChanceCurve != null ? _successChanceCurve.Evaluate(t) : DefaultFallbackSuccessChance;
            float min = Mathf.Clamp01(_minSuccessChance);
            float max = Mathf.Clamp(_maxSuccessChance, min, 1f);
            float clamped = Mathf.Clamp(raw, min, max);
            return Mathf.Round(clamped * 100f) * 0.01f;
        }

        /// <summary>
        /// 무기 기본 강화 비용과 현재 강화 수치(+N)를 바탕으로 1회 강화 골드 비용 산출
        /// </summary>
        public ulong CalculateEnhanceCost(ulong baseEnhanceCost, int currentLevel)
        {
            if (baseEnhanceCost == 0UL) return 0UL;

            float t = NormalizeLevel(currentLevel);
            float mult = _costMultiplierCurve != null ? Mathf.Max(0f, _costMultiplierCurve.Evaluate(t)) : 1f;
            double scaled = baseEnhanceCost * (double)mult;
            if (scaled <= 1d) return 1UL;
            if (scaled >= ulong.MaxValue) return ulong.MaxValue;
            return (ulong)Math.Round(scaled);
        }

        /// <summary>
        /// 기본 판매가와 현재 강화 수치(+N)를 바탕으로 강화 보너스가 반영된 판매가 산출
        /// </summary>
        public ulong CalculateEnhancedSellPrice(ulong basePrice, int enhanceLevel)
        {
            if (basePrice == 0UL || enhanceLevel <= 0) return basePrice;

            float t = NormalizeLevel(enhanceLevel);
            float progress = _sellPriceBonusCurve != null ? Mathf.Max(0f, _sellPriceBonusCurve.Evaluate(t)) : t * t;
            double totalMultiplier = 1d + (double)progress * Mathf.Max(0f, _maxSellPriceBonusMultiplier);
            double scaled = basePrice * totalMultiplier;
            if (scaled >= ulong.MaxValue) return ulong.MaxValue;
            return (ulong)Math.Round(scaled);
        }

        /// <summary>
        /// 현재 강화 수치(+N)에 따른 스탯별 공통 고정 보너스 산출
        /// </summary>
        public float GetFlatStatBonus(StatType statType, int enhanceLevel)
        {
            if (enhanceLevel <= 0 || _maxStatBonuses == null || _maxStatBonuses.Count == 0) return 0f;

            float maxBonus = 0f;
            bool found = false;
            for (int i = 0; i < _maxStatBonuses.Count; i++)
            {
                if (_maxStatBonuses[i].statType == statType)
                {
                    maxBonus = _maxStatBonuses[i].maxFlatBonus;
                    found = true;
                    break;
                }
            }
            if (!found || maxBonus == 0f) return 0f;

            float t = NormalizeLevel(enhanceLevel);
            float progress = _statBonusCurve != null ? Mathf.Max(0f, _statBonusCurve.Evaluate(t)) : t * t;
            return maxBonus * progress;
        }

        private static float NormalizeLevel(int level)
        {
            return Mathf.Clamp01(level / (float)MaxEnhanceLevel);
        }

        private static AnimationCurve CreateDefaultSuccessChanceCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.90f),
                new Keyframe(0.15f, 0.75f),
                new Keyframe(0.50f, 0.60f),
                new Keyframe(1f, 0.55f)
            );
        }

        private static AnimationCurve CreateDefaultCostMultiplierCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.50f, 2.0f),
                new Keyframe(1f, 4.0f)
            );
        }

        private static AnimationCurve CreateQuadraticCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(0.5f, 0.25f, 1f, 1f),
                new Keyframe(1f, 1f, 2f, 2f)
            );
        }

#if UNITY_EDITOR
        [ContextMenu("기획안 기준 기본 곡선 초기화")]
        public void ResetCurvesToDefault()
        {
            _successChanceCurve = CreateDefaultSuccessChanceCurve();
            _costMultiplierCurve = CreateDefaultCostMultiplierCurve();
            _sellPriceBonusCurve = CreateQuadraticCurve();
            _statBonusCurve = CreateQuadraticCurve();
            _minSuccessChance = 0.05f;
            _maxSuccessChance = 1.0f;
            _maxSellPriceBonusMultiplier = 9.0f;
            _defaultSuccessStep = DefaultEnhanceSuccessStep;
            _defaultFailureDrop = DefaultEnhanceFailureDrop;
            _lockedRuneUnequipCostMultiplier = DefaultLockedRuneUnequipCostMultiplier;
            _minRuneActionCost = DefaultMinRuneActionCost;
            _runeValueCostRatio = DefaultRuneValueCostRatio;
            _weaponValueCostRatio = DefaultWeaponValueCostRatio;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
