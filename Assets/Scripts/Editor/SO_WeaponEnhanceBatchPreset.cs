#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using UnityEngine;

namespace ElementalBlacksmithStory.Editor
{
    public enum WeaponCategoryFilter
    {
        Any,
        Sword,
        Bow
    }

    [Serializable]
    public struct EnhanceBatchTierRule
    {
        [Range(0, 3)]
        public int baseRuneSlotCount;
        [Range(0, 99)]
        public int requiredEnhanceLevel;
        public uint enhanceMaterialCount;
    }

    [Serializable]
    public struct EnhanceBatchMaterialRule
    {
        public ElementType elementType;
        public WeaponCategoryFilter categoryFilter;
        public SO_MaterialData material;
    }

    /// <summary>
    /// 무기 강화·진화 데이터 일괄 세팅에 사용되는 에디터 전용 프리셋 ScriptableObject
    /// </summary>
    [CreateAssetMenu(fileName = "SO_WeaponEnhanceBatchPreset", menuName = "Scriptable Objects/Editor/SO_WeaponEnhanceBatchPreset")]
    public class SO_WeaponEnhanceBatchPreset : ScriptableObject
    {
        [Header("1. 티어별 기본 규칙 (인덱스 0 = 1티어)")]
        [SerializeField] private List<EnhanceBatchTierRule> _tierRules = new()
        {
            new EnhanceBatchTierRule { baseRuneSlotCount = 0, requiredEnhanceLevel = 3, enhanceMaterialCount = 1 },
            new EnhanceBatchTierRule { baseRuneSlotCount = 1, requiredEnhanceLevel = 4, enhanceMaterialCount = 2 },
            new EnhanceBatchTierRule { baseRuneSlotCount = 1, requiredEnhanceLevel = 5, enhanceMaterialCount = 3 },
            new EnhanceBatchTierRule { baseRuneSlotCount = 2, requiredEnhanceLevel = 5, enhanceMaterialCount = 4 },
            new EnhanceBatchTierRule { baseRuneSlotCount = 2, requiredEnhanceLevel = 5, enhanceMaterialCount = 5 }
        };

        [Header("2. 1회 강화 골드 비용 규칙 (항상 진화 비용보다 낮게 보정)")]
        [Range(0.05f, 0.8f)]
        [SerializeField] private float _enhanceCostRatio = 0.2f;
        [SerializeField] private ulong _minEnhanceCost = 10UL;
        [SerializeField] private ulong _costRoundUnit = 10UL;

        [Header("3. 속성·무기 계열별 1회 강화 재료 매핑")]
        [SerializeField] private List<EnhanceBatchMaterialRule> _materialRules = new();

        public IReadOnlyList<EnhanceBatchTierRule> TierRules => _tierRules;
        public float EnhanceCostRatio => _enhanceCostRatio;
        public ulong MinEnhanceCost => _minEnhanceCost > 0UL ? _minEnhanceCost : 1UL;
        public ulong CostRoundUnit => _costRoundUnit > 0UL ? _costRoundUnit : 1UL;
        public IReadOnlyList<EnhanceBatchMaterialRule> MaterialRules => _materialRules;

        private void Reset()
        {
            EnsureMaterialRuleSkeleton();
        }

        public void EnsureTierRuleCount(int requiredTierCount)
        {
            while (_tierRules.Count < requiredTierCount)
            {
                int nextTier = _tierRules.Count + 1;
                EnhanceBatchTierRule prev = _tierRules.Count > 0
                    ? _tierRules[_tierRules.Count - 1]
                    : new EnhanceBatchTierRule { baseRuneSlotCount = 0, requiredEnhanceLevel = 3, enhanceMaterialCount = 1 };

                _tierRules.Add(new EnhanceBatchTierRule
                {
                    baseRuneSlotCount = Mathf.Clamp(prev.baseRuneSlotCount, 0, 3),
                    requiredEnhanceLevel = Mathf.Clamp(prev.requiredEnhanceLevel, 0, 99),
                    enhanceMaterialCount = (uint)nextTier
                });
            }
        }

        /// <summary>
        /// ElementType 열거형을 순회해 누락된 속성 매핑 슬롯만 빈 상태로 자동 채웁니다 (특정 재료 ID 하드코딩 없음).
        /// </summary>
        public void EnsureMaterialRuleSkeleton()
        {
            var elements = (ElementType[])Enum.GetValues(typeof(ElementType));
            for (int i = 0; i < elements.Length; i++)
            {
                ElementType elem = elements[i];
                if (elem == ElementType.None)
                {
                    EnsureRuleExists(elem, WeaponCategoryFilter.Sword);
                    EnsureRuleExists(elem, WeaponCategoryFilter.Bow);
                }
                else
                {
                    EnsureRuleExists(elem, WeaponCategoryFilter.Any);
                }
            }
        }

        private void EnsureRuleExists(ElementType elementType, WeaponCategoryFilter filter)
        {
            for (int i = 0; i < _materialRules.Count; i++)
            {
                if (_materialRules[i].elementType == elementType && _materialRules[i].categoryFilter == filter)
                {
                    return;
                }
            }

            _materialRules.Add(new EnhanceBatchMaterialRule
            {
                elementType = elementType,
                categoryFilter = filter,
                material = null
            });
        }

        public EnhanceBatchTierRule GetTierRule(int tier)
        {
            if (_tierRules == null || _tierRules.Count == 0)
            {
                return new EnhanceBatchTierRule { baseRuneSlotCount = 0, requiredEnhanceLevel = 3, enhanceMaterialCount = 1 };
            }
            int idx = Mathf.Clamp(tier - 1, 0, _tierRules.Count - 1);
            return _tierRules[idx];
        }

        public ulong ComputeEnhanceCost(ulong evolutionCost)
        {
            ulong minCost = MinEnhanceCost;
            if (evolutionCost == 0UL) return minCost;

            double raw = evolutionCost * (double)_enhanceCostRatio;
            ulong roundUnit = CostRoundUnit;
            ulong rounded = roundUnit > 1UL
                ? (ulong)(Math.Round(raw / roundUnit) * roundUnit)
                : (ulong)Math.Round(raw);

            if (rounded < minCost) rounded = minCost;
            if (evolutionCost > 1UL && rounded >= evolutionCost)
            {
                rounded = evolutionCost - 1UL;
            }
            return rounded;
        }

        public SO_MaterialData ResolveMaterial(SO_WeaponData weapon)
        {
            if (weapon == null || _materialRules == null || _materialRules.Count == 0) return null;

            ElementType primary = weapon.elementTypes != null && weapon.elementTypes.Count > 0
                ? weapon.elementTypes[0]
                : ElementType.None;
            WeaponCategoryFilter category = (weapon.Id >= 11000u && weapon.Id <= 11999u)
                ? WeaponCategoryFilter.Bow
                : WeaponCategoryFilter.Sword;

            SO_MaterialData fallbackAny = null;
            for (int i = 0; i < _materialRules.Count; i++)
            {
                var rule = _materialRules[i];
                if (rule.elementType != primary || rule.material == null) continue;

                if (rule.categoryFilter == category)
                {
                    return rule.material;
                }
                if (rule.categoryFilter == WeaponCategoryFilter.Any && fallbackAny == null)
                {
                    fallbackAny = rule.material;
                }
            }
            return fallbackAny;
        }
    }
}
#endif
