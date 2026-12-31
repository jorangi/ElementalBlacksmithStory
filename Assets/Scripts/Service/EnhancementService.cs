using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using ElementalBlacksmithStory.Inventory;
using MessagePipe;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer.Unity;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 강화 비용, 확률을 담은 구조체
    /// </summary>
    public struct EnhanceInfoPayload
    {
        public float Chance;
        public ulong Cost;
    }

    /// <summary>
    /// 무기 진화 실행 결과
    /// </summary>
    public enum EvolveResult
    {
        Success,
        InvalidWeapon,
        ConditionNotMet,
        RouteNotSelected,
        RecipeNotFound,
        NotEnoughMoney,
        LackOfMaterialsWeapons,
        LackOfMaterialsPureMaterials
    }

    public class EnhancementService : IDisposable, IStartable
    {
        private readonly PlayerData _playerData;
        private readonly IPublisher<ChangeWeaponEvent> _weaponChangePublisher;
        private readonly IPublisher<ChangeSelectedMaterialsEvent> _changedSelectedMaterialPublisher;
        private readonly IPublisher<AcquireItemEvent> _acquireItemPublisher;
        private readonly ReactiveProperty<EnhanceInfoPayload> enhanceInfo = new();
        public ReadOnlyReactiveProperty<EnhanceInfoPayload> EnhanceInfo => enhanceInfo;
        private readonly IPublisher<PlaySoundEvent> _soundPublisher;
        private readonly IPublisher<QuickSellCompleteEvent> _quickSellPublisher;
        private readonly IDisposable subscription;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly SO_MaterialDatabase _materialDatabase;
        private readonly MaterialInventory _materialInventory;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly RecipeKeyHelper _recipeKeyHelper;
        private readonly RecipeUnlockService _recipeUnlockService;
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        private readonly WeaponRollbackService _weaponRollbackService;
        [Obsolete("목표 핀 경로 탐색이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        private readonly WeaponTreePathService _pathService;
        private readonly SO_EnhanceSettings _enhanceSettings;
        [Obsolete("목표 핀 기능이 폐기되어 더 이상 사용하지 않습니다.")]
        List<uint> cachedPinnedWeaponEnhancePath = null;
        [Obsolete("목표 핀 기능이 폐기되어 더 이상 사용하지 않습니다.")]
        uint pinnedRecipeId;
        private readonly CompositeDisposable _disposables = new();
        private Weapon _currentWeapon;
        [Obsolete("신규 시스템에서는 Weapon.GetSelectedEvolutionRecipe()를 사용합니다.")]
        private SO_CraftRecipe _currentRecipe;
        private readonly Dictionary<BaseMaterialData, uint> _selectedMaterials = new();
        private bool _fixedRecipe;
        [Obsolete("목표 핀 고정 기능이 폐기되어 더 이상 사용하지 않습니다.")]
        public bool FixedRecipe
        {
            get => _fixedRecipe;
            set
            {
                if (_fixedRecipe != value)
                {
                    _fixedRecipe = value;
                }
            }
        }
        private bool _isHardMode = true;
        [Obsolete("강화 실패 시 강등 모드가 폐기되었습니다(항상 -1 하락).")]
        public bool IsHardMode
        {
            get => _isHardMode;
            set => _isHardMode = value;
        }

        public EnhancementService(PlayerData playerData,
                                    IPublisher<ChangeWeaponEvent> weaponChangePublisher,
                                    IPublisher<PlaySoundEvent> soundPublisher,
                                    IPublisher<ChangeSelectedMaterialsEvent> changedSelectedMaterialPublisher,
                                    IPublisher<UpdateEnhanceChanceEvent> updateEnhanceChancePublisher,
                                    IPublisher<AcquireItemEvent> acquireItemPublisher,
                                    IPublisher<QuickSellCompleteEvent> quickSellPublisher,
                                    SO_WeaponDatabase weaponDatabase,
                                    SO_MaterialDatabase materialDatabase,
                                    MaterialInventory materialInventory,
                                    EquipmentInventory equipmentInventory,
                                    RecipeKeyHelper recipeKeyHelper,
                                    RecipeUnlockService recipeUnlockService,
                                    WeaponRollbackService weaponRollbackService,
                                    WeaponTreePathService pathService,
                                    ISubscriber<ChangeRecipeFlagEvent> changeRecipeFlagSubscriber,
                                    ISubscriber<SubmitMaterialEvent> submitMaterialSubscriber,
                                    SO_EnhanceSettings enhanceSettings = null
                                    )
        {
            _playerData = playerData;
            _weaponDatabase = weaponDatabase;
            _materialDatabase = materialDatabase;
            _materialInventory = materialInventory;
            _equipmentInventory = equipmentInventory;
            _recipeKeyHelper = recipeKeyHelper;
            _recipeUnlockService = recipeUnlockService;
            _quickSellPublisher = quickSellPublisher;
#pragma warning disable CS0618
            _weaponRollbackService = weaponRollbackService;
            _pathService = pathService;
#pragma warning restore CS0618
            _enhanceSettings = enhanceSettings;
            _weaponChangePublisher = weaponChangePublisher;
            _soundPublisher = soundPublisher;
            _changedSelectedMaterialPublisher = changedSelectedMaterialPublisher;
            _acquireItemPublisher = acquireItemPublisher;

            // [Deprecated] 수동 재료 투입 및 목표 핀 지정은 자동 재료 투입/분기 선택 기획으로 대체되어 비활성화 유지
            // submitMaterialSubscriber / changeRecipeFlagSubscriber는 DI 시그니처 호환을 위해 유지합니다.
        }

        public void Start()
        {
            EquipDraftStarterWeapon(_playerData.LastStarterWeaponId);
        }

        private void EquipDraftStarterWeapon(uint requestedStarterWeaponId)
        {
            SO_WeaponData starterData = _weaponDatabase != null
                ? _weaponDatabase.GetStarterWeaponOrDefault(requestedStarterWeaponId)
                : null;
            if (starterData == null)
            {
                Debug.LogWarning($"[EnhancementService] 기본 무기 데이터를 찾을 수 없습니다. RequestedId: {requestedStarterWeaponId}");
                return;
            }

            Weapon previousDraft = (_currentWeapon != null && !_currentWeapon.IsOwned) ? _currentWeapon : null;

            _playerData.SetLastStarterWeaponId(starterData.Id);
            _currentWeapon = Weapon.CreateDraft(starterData);
            cachedWeaponId = starterData.Id;
            RefreshEnhanceState(_currentWeapon);
            _weaponChangePublisher.Publish(new ChangeWeaponEvent(_currentWeapon, starterData.Id, 0));

            if (previousDraft != null && !ReferenceEquals(previousDraft, _currentWeapon))
            {
                previousDraft.Dispose();
            }
        }

        private bool EnsureWeaponOwned(Weapon weapon, string reason)
        {
            if (weapon == null || weapon.IsOwned) return false;

            weapon.PromoteToOwned();
            if (!_equipmentInventory.Contains(weapon))
            {
                _acquireItemPublisher.Publish(new AcquireItemEvent(
                    weapon: weapon,
                    sender: "EnhancementService",
                    reason: reason));
            }
            return true;
        }

        /// <summary>
        /// 인벤토리의 고정 기본 무기 슬롯에서 선택한 기본 무기를 미소유 임시(+0) 상태로 모루에 올립니다.
        /// </summary>
        public void SelectStarterWeapon(uint starterWeaponId)
        {
            if (_weaponDatabase == null || !_weaponDatabase.IsStarterWeapon(starterWeaponId))
            {
                Debug.LogWarning($"[EnhancementService] 유효한 기본 무기 ID가 아닙니다: {starterWeaponId}");
                return;
            }

            if (_currentWeapon != null && !_currentWeapon.IsOwned && _currentWeapon.WeaponId == starterWeaponId)
            {
                _playerData.SetLastStarterWeaponId(starterWeaponId);
                return;
            }

            EquipDraftStarterWeapon(starterWeaponId);
        }

        /// <summary>
        /// 인벤토리 등에서 선택한 보유 무기를 현재 모루 무기로 교체하고 관련 UI 상태를 동기화합니다.
        /// </summary>
        public void SelectWeapon(Weapon weapon)
        {
            if (weapon == null || weapon.Data == null) return;
            if (ReferenceEquals(_currentWeapon, weapon)) return;

            Weapon previousDraft = (_currentWeapon != null && !_currentWeapon.IsOwned) ? _currentWeapon : null;

            if (weapon.BaseWeaponData != null && _weaponDatabase != null && _weaponDatabase.IsStarterWeapon(weapon.BaseWeaponData.Id))
            {
                _playerData.SetLastStarterWeaponId(weapon.BaseWeaponData.Id);
            }

            _currentWeapon = weapon;
            cachedWeaponId = weapon.WeaponId;
            RefreshEnhanceState(_currentWeapon);
            _weaponChangePublisher.Publish(new ChangeWeaponEvent(_currentWeapon, weapon.WeaponId, 0));

            if (previousDraft != null && !ReferenceEquals(previousDraft, _currentWeapon))
            {
                previousDraft.Dispose();
            }
        }

        /// <summary>
        /// 현재 무기의 +N 강화 비용, 성공 확률, 자동 투입 재료를 갱신하고 UI에 브로드캐스트합니다.
        /// </summary>
        public void RefreshEnhanceState(Weapon weapon)
        {
            _currentWeapon = weapon;
            _selectedMaterials.Clear();

            if (weapon == null || weapon.Data == null)
            {
                enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = 0f, Cost = 0UL });
                _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));
                return;
            }

            RecordProfitIfSellable(weapon, GetQuickSellPrice(weapon));

            // 기존 핀 자동 재료 선택 메커니즘을 재사용해 현재 무기의 강화 재료를 자동 투입 표시
            var enhanceMats = weapon.Data.enhanceMaterials;
            if (enhanceMats != null)
            {
                for (int i = 0; i < enhanceMats.Count; i++)
                {
                    var rm = enhanceMats[i];
                    if (rm.material == null || rm.count == 0 || RecipeKeyHelper.IsWeaponId(rm.material.Id)) continue;
                    _selectedMaterials[rm.material] = rm.count;
                }
            }

            _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true, _selectedMaterials));

            float chance = weapon.CanEnhance ? GetCurrentEnhanceChance(weapon) : 0f;
            ulong cost = weapon.CanEnhance ? GetCurrentEnhanceCost(weapon) : 0UL;
            enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = chance, Cost = cost });
        }

        /// <summary>
        /// 지금 판매했을 때의 손익을 최고 손익 기록에 반영합니다. 판매할 수 없는 미소유 임시 무기는 제외합니다.
        /// </summary>
        private static void RecordProfitIfSellable(Weapon weapon, ulong sellPrice)
        {
            if (!weapon.IsOwned) return;
            weapon.RecordProfitSnapshot(sellPrice);
        }

        /// <summary>
        /// 현재 무기의 다음 +N 강화 성공 확률 조회 (0.0 ~ 1.0)
        /// </summary>
        public float GetCurrentEnhanceChance(Weapon weapon)
        {
            if (weapon == null || !weapon.CanEnhance) return 0f;
            return _enhanceSettings != null
                ? _enhanceSettings.GetSuccessChance(weapon.EnhanceLevel)
                : SO_EnhanceSettings.DefaultFallbackSuccessChance;
        }

        /// <summary>
        /// 현재 무기의 다음 +N 강화 골드 비용 조회
        /// </summary>
        public ulong GetCurrentEnhanceCost(Weapon weapon)
        {
            if (weapon == null || !weapon.CanEnhance) return 0UL;
            return _enhanceSettings != null
                ? _enhanceSettings.CalculateEnhanceCost(weapon.EnhanceCost, weapon.EnhanceLevel)
                : weapon.EnhanceCost;
        }

        /// <summary>
        /// 현재 무기의 +N 보너스가 반영된 판매가 조회
        /// </summary>
        public ulong GetEnhancedSellPrice(Weapon weapon)
        {
            if (weapon == null) return 0UL;
            return ApplyEnhanceSellBonus(weapon.Price, weapon.EnhanceLevel);
        }

        /// <summary>
        /// 빠른 판매 시 받게 될 금액 조회 (최근 거래가와 +N 보너스 반영, 최근 거래가 사용 횟수는 차감하지 않음)
        /// </summary>
        public ulong GetQuickSellPrice(Weapon weapon)
        {
            if (weapon == null) return 0UL;
            ulong baseSellPrice = _playerData.TryPeekLatestPrice(weapon.WeaponId, out ulong latestPrice)
                ? latestPrice
                : weapon.Price;
            return ApplyEnhanceSellBonus(baseSellPrice, weapon.EnhanceLevel);
        }

        private ulong ApplyEnhanceSellBonus(ulong baseSellPrice, int enhanceLevel)
        {
            return _enhanceSettings != null
                ? _enhanceSettings.CalculateEnhancedSellPrice(baseSellPrice, enhanceLevel)
                : baseSellPrice;
        }

        /// <summary>
        /// 현재 무기의 +N 강화에 필요한 재료를 보유 중인지 확인
        /// </summary>
        public bool HasEnhanceMaterials(Weapon weapon)
        {
            if (weapon == null || weapon.Data == null) return false;
            return HasRequiredMaterials(weapon.Data.enhanceMaterials, weapon, out _);
        }

        /// <summary>
        /// +N 강화 시도
        /// </summary>
        public EnhanceResult TryEnhance(Weapon weapon)
        {
            if (weapon == null || weapon.Data == null)
            {
                return EnhanceResult.NOMOREENHANCEMENT;
            }

            _currentWeapon = weapon;

            if (!weapon.CanEnhance)
            {
                Debug.LogWarning("[EnhancementService] 이미 최대 강화 수치(+99)에 도달했습니다.");
                return EnhanceResult.NOMOREENHANCEMENT;
            }

            if (!HasRequiredMaterials(weapon.Data.enhanceMaterials, weapon, out EnhanceResult lackResult))
            {
                return lackResult;
            }

            ulong cost = GetCurrentEnhanceCost(weapon);
            if (cost > 0UL && !_playerData.TrySpend(cost))
            {
                Debug.LogWarning($"[EnhancementService] 강화 비용이 부족합니다. 요구비용: {cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                return EnhanceResult.NEEDSMOREMONEY;
            }

            ConsumeRequiredMaterials(weapon.Data.enhanceMaterials, weapon);
            weapon.AddTotalCost(cost);
            totalCost += cost;

            float chance = GetCurrentEnhanceChance(weapon);
            bool success = UnityEngine.Random.value <= chance;

            if (success)
            {
                int step = _enhanceSettings != null ? _enhanceSettings.DefaultSuccessStep : SO_EnhanceSettings.DefaultEnhanceSuccessStep;
                weapon.ApplyEnhanceSuccess(step);
                if (!weapon.IsOwned && weapon.EnhanceLevel >= 1)
                {
                    EnsureWeaponOwned(weapon, "Enhance_FirstSuccess");
                }
                _soundPublisher.Publish(new PlaySoundEvent(40104));
                Debug.Log($"[EnhancementService] +N 강화 성공 -> {weapon.DisplayName} (확률: {chance * 100f:0.#}%)");
            }
            else
            {
                int drop = _enhanceSettings != null ? _enhanceSettings.DefaultFailureDrop : SO_EnhanceSettings.DefaultEnhanceFailureDrop;
                weapon.ApplyEnhanceFailure(drop);
                _soundPublisher.Publish(new PlaySoundEvent(40101));
                Debug.Log($"[EnhancementService] +N 강화 실패 -> {weapon.DisplayName} (확률: {chance * 100f:0.#}%)");
            }

            cachedWeaponId = weapon.WeaponId;
            _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: weapon.WeaponId, totalCost: totalCost));
            RefreshEnhanceState(weapon);

            return success ? EnhanceResult.SUCESS : EnhanceResult.FAIL;
        }

        /// <summary>
        /// 고정된 2개 진화 후보 중 1택을 확정합니다 (재료·골드 미소모, 되돌리기 불가).
        /// </summary>
        public bool TrySelectEvolution(Weapon weapon, uint recipeId)
        {
            if (weapon == null) return false;
            return weapon.TrySelectEvolutionRecipe(recipeId);
        }

        /// <summary>
        /// 확정 진화 실행 (재료와 골드 충족 시 100% 성공, +N 수치는 +0으로 초기화, 강등 없음)
        /// </summary>
        public EvolveResult TryEvolve(Weapon weapon)
        {
            if (weapon == null || weapon.Data == null)
            {
                return EvolveResult.InvalidWeapon;
            }

            _currentWeapon = weapon;

            if (!weapon.IsEvolutionConditionMet)
            {
                Debug.LogWarning($"[EnhancementService] 진화 강화 기준 미달입니다. ({weapon.EnhanceLevel}/{weapon.RequiredEnhanceLevel})");
                return EvolveResult.ConditionNotMet;
            }

            if (!weapon.HasSelectedEvolution)
            {
                Debug.LogWarning("[EnhancementService] 진화 루트가 아직 선택되지 않았습니다.");
                return EvolveResult.RouteNotSelected;
            }

            SO_CraftRecipe recipe = weapon.GetSelectedEvolutionRecipe();
            if (recipe == null || recipe.recipeOutcome.resultWeapon == null)
            {
                Debug.LogWarning("[EnhancementService] 선택된 진화 레시피 데이터를 찾을 수 없습니다.");
                return EvolveResult.RecipeNotFound;
            }

            if (!HasRequiredMaterials(recipe.recipeMaterials, weapon, out EnhanceResult lackResult))
            {
                return lackResult == EnhanceResult.LACKOFMATERIALS_WEAPONS
                    ? EvolveResult.LackOfMaterialsWeapons
                    : EvolveResult.LackOfMaterialsPureMaterials;
            }

            ulong cost = weapon.Cost;
            if (cost > 0UL && !_playerData.TrySpend(cost))
            {
                Debug.LogWarning($"[EnhancementService] 진화 비용이 부족합니다. 요구비용: {cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                return EvolveResult.NotEnoughMoney;
            }

            ConsumeRequiredMaterials(recipe.recipeMaterials, weapon);
            weapon.AddTotalCost(cost);
            totalCost += cost;

            SO_WeaponData nextWeaponData = _weaponDatabase.Get(recipe.recipeOutcome.resultWeapon.Id) != null ? _weaponDatabase.Get(recipe.recipeOutcome.resultWeapon.Id) : recipe.recipeOutcome.resultWeapon;
            weapon.ApplyEvolution(nextWeaponData);

            _recipeUnlockService.Unlock(recipe.Id);
            _soundPublisher.Publish(new PlaySoundEvent(40104));

            cachedWeaponId = nextWeaponData.Id;
            Debug.Log($"[EnhancementService] 진화 완료 (100%) -> {nextWeaponData.weaponName} (+0 초기화)");

            _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: nextWeaponData.Id, totalCost: totalCost));
            RefreshEnhanceState(weapon);

            return EvolveResult.Success;
        }

        [Obsolete("기존 핀/수동 재료 기반 레시피 갱신은 폐기되었습니다. RefreshEnhanceState를 사용하세요.")]
        private void UpdateNextRecipe(bool autoFillMaterials = true, bool force = false)
        {
            if (_currentWeapon == null) return;
            SO_WeaponData currentWeaponData = _currentWeapon.Data;

            // 현재 무기 데이터가 없거나, 현재 무기가 레시피가 없을시
            if (currentWeaponData == null || currentWeaponData.recipes == null || currentWeaponData.recipes.Count == 0)
            {
                if (_currentRecipe != null || force)
                {
                    _currentRecipe = null;
                    enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = 0, Cost = 0 });
                }
                return;
            }

            // 핀으로 지정된 목표 무기가 있고, 현재 무기와 다른 경우 경로 탐색
            if (pinnedRecipeId != 0 && pinnedRecipeId != currentWeaponData.Id)
            {
                if (cachedPinnedWeaponEnhancePath == null || cachedWeaponId != _currentWeapon.WeaponId)
                {
                    cachedWeaponId = _currentWeapon.WeaponId;
                    var path = _pathService.FindPath(currentWeaponData.Id, pinnedRecipeId);
                    if (path != null && path.Count > 1)
                    {
                        path.RemoveAt(0);
                        cachedPinnedWeaponEnhancePath = path;
                    }
                    else
                    {
                        if (!_fixedRecipe)
                        {
                            pinnedRecipeId = 0;
                        }
                        cachedPinnedWeaponEnhancePath = null;
                    }
                }
            }
            else
            {
                // 현재 무기가 목표 무기와 같거나(현재 노드 선택 또는 도달), 핀이 없는 경우
                if (pinnedRecipeId == currentWeaponData.Id && !_fixedRecipe)
                {
                    pinnedRecipeId = 0;
                }
                cachedPinnedWeaponEnhancePath = null;
            }

            SO_CraftRecipe newRecipe = null;

            // 1. 유저가 직접 재료를 선택/수정 중이거나, 핀 경로가 없는 경우 (또는 현재 단계 노드일 때):
            // -> 현재 _selectedMaterials(유저가 선택한 재료)를 기반으로 완전 일치 레시피 탐색!
            if (!autoFillMaterials || cachedPinnedWeaponEnhancePath == null || cachedPinnedWeaponEnhancePath.Count == 0)
            {
                newRecipe = _recipeKeyHelper.FindMatchingRecipe(_selectedMaterials, currentWeaponData.recipes, _currentWeapon);
                _currentRecipe = newRecipe;

                if (newRecipe != null)
                {
                    // 수동 조작 시 ClearMaterials를 false로 하여 유저가 선택한 슬롯을 유지
                    _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(false, _selectedMaterials));
                    if (!_recipeUnlockService.IsUnlocked(newRecipe.Id))
                    {
                        ulong cost = _currentWeapon.BasePrice;
                        float chance = -1f;
                        foreach (var kv in _selectedMaterials)
                        {
                            cost += kv.Key.Value * kv.Value;
                        }
                        enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = chance, Cost = cost });
                        return;
                    }
                    enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = newRecipe.recipeOutcome.chance, Cost = _currentWeapon.Cost });
                    return;
                }
                else
                {
                    // 일치하는 레시피가 없는 경우 (없는 레시피 조합 또는 재료 미투입)
                    _currentRecipe = null;
                    ulong cost = _currentWeapon.BasePrice;
                    if (_selectedMaterials != null)
                    {
                        foreach (var kv in _selectedMaterials)
                        {
                            cost += kv.Key.Value * kv.Value;
                        }
                    }
                    enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = -1f, Cost = cost });
                    _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(false, _selectedMaterials));
                    return;
                }
            }

            // 2. autoFillMaterials가 true이고 핀 경로가 있는 경우:
            // -> 핀으로 지정된 다음 단계 레시피를 찾고 재료를 자동 선택!
            foreach (var r in currentWeaponData.recipes)
            {
                if (r.recipeOutcome.resultWeapon.Id == cachedPinnedWeaponEnhancePath[0])
                {
                    newRecipe = r;
                    break;
                }
            }

            if (newRecipe != null)
            {
                _currentRecipe = newRecipe;

                if (_recipeUnlockService.IsUnlocked(newRecipe.Id))
                {
                    _selectedMaterials.Clear();
                    if (newRecipe.recipeMaterials != null)
                    {
                        for (int i = 0; i < newRecipe.recipeMaterials.Count; i++)
                        {
                            var rm = newRecipe.recipeMaterials[i];
                            if (rm.material == null || RecipeKeyHelper.IsWeaponId(rm.material.Id)) continue;
                            _selectedMaterials[rm.material] = rm.count;
                        }
                    }
                    _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true, _selectedMaterials));

                    enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = newRecipe.recipeOutcome.chance, Cost = _currentWeapon.Cost });
                }
                else
                {
                    _selectedMaterials.Clear();
                    _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));

                    enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = -1f, Cost = _currentWeapon.BasePrice });
                }
            }
            else
            {
                _currentRecipe = null;
                _selectedMaterials.Clear();
                enhanceInfo.OnNext(new EnhanceInfoPayload { Chance = -1f, Cost = _currentWeapon.BasePrice });
                _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));
            }
        }
        private ulong totalCost;
        private uint cachedWeaponId = 0;
        /// <summary>
        /// [Deprecated] 수동 재료 투입 기반 강화 시그니처. 신규 +N 강화(TryEnhance(Weapon))로 위임합니다.
        /// </summary>
        [Obsolete("수동 재료 투입 강화는 폐기되었습니다. TryEnhance(Weapon) 또는 TryEvolve(Weapon)을 사용하세요.")]
        public EnhanceResult TryEnhance(Weapon weapon, IReadOnlyDictionary<BaseMaterialData, uint> materials)
        {
            return TryEnhance(weapon);
        }

        /// <summary>
        /// [Deprecated] 구버전 레시피 기반 강화/롤백 로직 (참고 및 롤백 정리 전까지 보관)
        /// </summary>
        [Obsolete("레시피 기반 확률 강화 및 강등은 폐기되었습니다. TryEnhance(Weapon)과 TryEvolve(Weapon)을 사용하세요.")]
        public EnhanceResult TryEnhanceLegacy(Weapon weapon, IReadOnlyDictionary<BaseMaterialData, uint> materials = null)
        {
            _currentWeapon = weapon;
            materials ??= _selectedMaterials;
            ulong cost;

            // 더 이상 강화가 불가능한 무기면 시도 차단
            if (_currentWeapon.Data.recipes == null || _currentWeapon.Data.recipes.Count == 0)
            {
                Debug.LogWarning("[EnhancementService] 진행 가능한 강화 레시피가 없습니다.");
                return EnhanceResult.NOMOREENHANCEMENT;
            }

            // 핀이 꽂혀있지 않다면, 현재 투입된 재료 기반으로 레시피 탐색 (이전 레시피 잔류 방지)
            if (pinnedRecipeId == 0 || _currentRecipe == null)
            {
                _currentRecipe = _recipeKeyHelper.FindMatchingRecipe(materials, _currentWeapon.Data.recipes, _currentWeapon);
            }

            // [미해금 / 미지의 레시피 조합 처리]
            // 1. 레시피가 아예 없거나(일치하지 않는 재료 조합), 2. 아직 해금되지 않은 레시피인 경우
            if (_currentRecipe == null || !_recipeUnlockService.IsUnlocked(_currentRecipe.Id))
            {
                // 1) 조합 결과가 아예 없는 경우 -> 확률 0% (무조건 실패 처리, 비용 및 재료 소모)
                if (_currentRecipe == null)
                {
                    cost = _currentWeapon.BasePrice;
                    foreach (var kv in materials)
                    {
                        //실패처리 코스트: 재료값
                        cost += kv.Value * kv.Key.Value;
                    }

                    if (!_playerData.TrySpend(cost))
                    {
                        Debug.LogWarning($"[EnhancementService] 강화 비용이 부족합니다. 요구비용: {cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                        return EnhanceResult.NEEDSMOREMONEY;
                    }

                    _soundPublisher.Publish(new PlaySoundEvent(40101));
                    totalCost += cost;

                    ConsumeMaterials(materials);

                    if (_isHardMode)
                    {
                        // 하드모드: 강화 1단계 강등 처리 (기본 무기인 경우 제외)
                        if (_weaponRollbackService.TryRollbackOneStep(weapon))
                        {
                            cachedPinnedWeaponEnhancePath = null;
                            cachedWeaponId = weapon.WeaponId;
                            Debug.LogWarning($"[EnhancementService][하드모드] 없는 레시피로 강화 실패 -> 1단계 강등됨: {(weapon.Data != null ? weapon.Data.weaponName : null ?? weapon.WeaponId.ToString())}");
                        }
                        else
                        {
                            Debug.LogWarning("[EnhancementService][하드모드] 없는 레시피로 강화 실패 -> 기본 무기 상태이므로 강등되지 않음");
                        }
                    }
                    else
                    {
                        // 이지모드: 무기 강등 없이 유지, 재료 및 비용만 소모
                        Debug.LogWarning($"[EnhancementService][이지모드] 없는 레시피로 강화 실패 -> 무기 유지: {(weapon.Data != null ? weapon.Data.weaponName : null)}");
                    }

                    _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: weapon.WeaponId, totalCost: totalCost));
                    UpdateNextRecipe();
                    Debug.LogWarning("[EnhancementService] 재료가 일치하는 레시피가 없습니다.");
                    return EnhanceResult.INVAILDRECIPE;
                }

                // 2) 조합 결과는 맞지만 아직 해금되지 않은 레시피인 경우
                if (!HasRequiredRecipeMaterials(_currentRecipe, _currentWeapon, out EnhanceResult ununlockedLackResult))
                {
                    return ununlockedLackResult;
                }

                cost = _currentWeapon.BasePrice;
                foreach (var kv in materials)
                {
                    //실패처리 코스트: 재료값
                    cost += kv.Value * kv.Key.Value;
                }

                if (!_playerData.TrySpend(cost))
                {
                    Debug.LogWarning($"[EnhancementService] 강화 비용이 부족합니다. 요구비용: {cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                    return EnhanceResult.NEEDSMOREMONEY;
                }

                totalCost += cost;

                ConsumeRecipeMaterials(_currentRecipe, _currentWeapon);
                _selectedMaterials.Clear();
                _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));

                // 조합 결과가 존재하므로 정해진 본래 확률로 성공 판정
                if (UnityEngine.Random.value <= _currentRecipe.recipeOutcome.chance)
                {
                    _soundPublisher.Publish(new PlaySoundEvent(40104));

                    weapon.PushEnhanceStep(_currentRecipe.recipeOutcome.resultWeapon.Id, _currentRecipe.recipeOutcome.resultWeapon.basePrice, _currentRecipe.recipeOutcome.resultWeapon.cost);
                    Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 성공, 결과물: {_currentRecipe.recipeOutcome.resultWeapon.weaponName}");

                    cachedWeaponId = _currentRecipe.recipeOutcome.resultWeapon.Id;

                    Debug.Log($"[EnhancementService] 현재 무기: {_currentRecipe.recipeOutcome.resultWeapon.weaponName}, 가격: {weapon.Price} / 총 소모비용: {totalCost}");
                    _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: _currentRecipe.recipeOutcome.resultWeapon.Id, totalCost: totalCost));

                    // 새로운 레시피 해금
                    _recipeUnlockService.Unlock(_currentRecipe.Id);
                    Debug.Log($"[EnhancementService] 새로운 레시피{_currentRecipe.RecipeName}을(를) 발견했습니다.");
                    UpdateNextRecipe();
                    return EnhanceResult.SUCESS;
                }
                else // 조합 결과는 맞지만 확률로 실패 판정
                {
                    _soundPublisher.Publish(new PlaySoundEvent(40101));
                    _weaponRollbackService.RollbackTo(weapon, _currentRecipe.recipeOutcome.defaultFailWeapon);
                    Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 실패, 결과물: {_currentRecipe.recipeOutcome.defaultFailWeapon.weaponName}");
                    cachedPinnedWeaponEnhancePath = null;
                    cachedWeaponId = _currentRecipe.recipeOutcome.defaultFailWeapon.Id;

                    Debug.Log($"[EnhancementService] 현재 무기: {weapon.Data.weaponName}, 가격: {weapon.Price} / 총 소모비용: {totalCost}");
                    _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: _currentRecipe.recipeOutcome.defaultFailWeapon.Id, totalCost: totalCost));

                    UpdateNextRecipe();
                    return EnhanceResult.FAIL;
                }
            }

            RecipeOutcome result = _currentRecipe.recipeOutcome;

            // 레시피 선택됐을 때, 재료 판별
            if (!HasRequiredRecipeMaterials(_currentRecipe, _currentWeapon, out EnhanceResult lackResult))
            {
                return lackResult;
            }

            cost = weapon.Cost;
            if (!_playerData.TrySpend(cost))
            {
                Debug.LogWarning($"[EnhancementService]강화 비용이 부족합니다. 요구비용: {weapon.Cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                return EnhanceResult.NEEDSMOREMONEY;
            }
            totalCost += cost;

            ConsumeRecipeMaterials(_currentRecipe, _currentWeapon);

            _selectedMaterials.Clear();
            _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));

            bool success = UnityEngine.Random.value <= result.chance;

            SO_WeaponData currentWeaponData;
            if (success)
            {
                _soundPublisher.Publish(new PlaySoundEvent(40104));
                currentWeaponData = _weaponDatabase.Get(result.resultWeapon.Id) ?? result.resultWeapon;

                weapon.PushEnhanceStep(currentWeaponData.Id, result.resultWeapon.basePrice, currentWeaponData.cost);
                Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 성공, 결과물: {currentWeaponData.weaponName}");
                if (cachedPinnedWeaponEnhancePath != null && cachedPinnedWeaponEnhancePath.Count > 0)
                {
                    cachedPinnedWeaponEnhancePath.RemoveAt(0);
                }
                cachedWeaponId = currentWeaponData.Id;

                Debug.Log($"[EnhancementService] 현재 무기: {currentWeaponData.weaponName}, 가격: {weapon.Price} / 총 소모비용: {totalCost}");
                _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: currentWeaponData.Id, totalCost: totalCost));

                UpdateNextRecipe();
                return EnhanceResult.SUCESS;
            }
            else
            {
                _soundPublisher.Publish(new PlaySoundEvent(40101));
                _weaponRollbackService.RollbackTo(weapon, result.defaultFailWeapon);
                currentWeaponData = weapon.Data != null ? weapon.Data : result.defaultFailWeapon;
                Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 실패, 결과물: {currentWeaponData.weaponName}");
                cachedPinnedWeaponEnhancePath = null;
                cachedWeaponId = currentWeaponData.Id;

                Debug.Log($"[EnhancementService] 현재 무기: {currentWeaponData.weaponName}, 가격: {weapon.Price} / 총 소모비용: {totalCost}");
                _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: currentWeaponData.Id, totalCost: totalCost));

                UpdateNextRecipe();
                return EnhanceResult.FAIL;
            }

        }

        /// <summary>
        /// 요구 재료 목록 보유 여부를 검사합니다 (현재 모루 위 무기는 1개 자동 충족).
        /// </summary>
        private bool HasRequiredMaterials(IReadOnlyList<RecipeMaterial> requiredMaterials, Weapon currentWeapon, out EnhanceResult failReason)
        {
            failReason = EnhanceResult.SUCESS;
            if (requiredMaterials == null || requiredMaterials.Count == 0) return true;

            for (int i = 0; i < requiredMaterials.Count; i++)
            {
                var rm = requiredMaterials[i];
                if (rm.material == null || rm.count == 0) continue;

                uint id = rm.material.Id;
                if (RecipeKeyHelper.IsWeaponId(id))
                {
                    uint reqCount = RecipeKeyHelper.GetRequiredAdditionalWeaponCount(id, rm.count, currentWeapon);
                    if (reqCount > 0)
                    {
                        int owned = _equipmentInventory.GetCountByWeaponId(id, currentWeapon);
                        if (owned < reqCount)
                        {
                            Debug.LogWarning($"[EnhancementService] 무기 재료가 부족합니다: {rm.material.DisplayName} ({owned}/{reqCount})");
                            failReason = EnhanceResult.LACKOFMATERIALS_WEAPONS;
                            return false;
                        }
                    }
                }
                else if (rm.material is SO_MaterialData matData)
                {
                    uint owned = _materialInventory.GetCount(matData);
                    if (owned < rm.count)
                    {
                        Debug.LogWarning($"[EnhancementService] 재료가 부족합니다: {rm.material.DisplayName} ({owned}/{rm.count})");
                        failReason = EnhanceResult.LACKOFMATERIALS_PUREMATERIALS;
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 요구 재료 목록을 인벤토리에서 차감합니다 (현재 모루 위 무기는 1개 제외).
        /// </summary>
        private void ConsumeRequiredMaterials(IReadOnlyList<RecipeMaterial> requiredMaterials, Weapon currentWeapon)
        {
            if (requiredMaterials == null || requiredMaterials.Count == 0) return;

            for (int i = 0; i < requiredMaterials.Count; i++)
            {
                var rm = requiredMaterials[i];
                if (rm.material == null || rm.count == 0) continue;

                uint id = rm.material.Id;
                if (RecipeKeyHelper.IsWeaponId(id))
                {
                    uint reqCount = RecipeKeyHelper.GetRequiredAdditionalWeaponCount(id, rm.count, currentWeapon);
                    if (reqCount > 0)
                    {
                        _equipmentInventory.RemoveByWeaponId(id, (int)reqCount, currentWeapon);
                    }
                }
                else if (rm.material is SO_MaterialData matData)
                {
                    _materialInventory.Get(matData, rm.count);
                }
            }
        }

        /// <summary>
        /// 레시피 요구 재료 보유 여부를 검사합니다 (현재 모루 위 무기는 1개 자동 충족).
        /// </summary>
        private bool HasRequiredRecipeMaterials(SO_CraftRecipe recipe, Weapon currentWeapon, out EnhanceResult failReason)
        {
            if (recipe == null)
            {
                failReason = EnhanceResult.SUCESS;
                return true;
            }
            return HasRequiredMaterials(recipe.recipeMaterials, currentWeapon, out failReason);
        }

        /// <summary>
        /// 레시피 요구 재료를 인벤토리에서 차감합니다 (현재 모루 위 무기는 1개 제외).
        /// </summary>
        private void ConsumeRecipeMaterials(SO_CraftRecipe recipe, Weapon currentWeapon)
        {
            if (recipe == null) return;
            ConsumeRequiredMaterials(recipe.recipeMaterials, currentWeapon);
        }

        /// <summary>
        /// 투입된 재료를 인벤토리에서 차감하고 선택 상태를 초기화
        /// </summary>
        private void ConsumeMaterials(IReadOnlyDictionary<BaseMaterialData, uint> mats)
        {
            if (mats == null) return;

            foreach (var kv in mats)
            {
                if (kv.Key == null || kv.Value == 0) continue;
                uint id = kv.Key.Id;
                if (RecipeKeyHelper.IsWeaponId(id))
                {
                    _equipmentInventory.RemoveByWeaponId(id, (int)kv.Value, _currentWeapon);
                }
                else if (kv.Key is SO_MaterialData materialData)
                {
                    _materialInventory.Get(materialData, kv.Value);
                }
            }

            _selectedMaterials.Clear();
            _changedSelectedMaterialPublisher.Publish(new ChangeSelectedMaterialsEvent(true));
        }

        [Obsolete("강화는 이벤트 기반보다 직접 실행하는 게 디버깅추적 등 흐름 제어에 용이할듯")]
        private void OnEnhanceRequested(EnhanceRequestEvent request)
        {
            Weapon weapon = request.Weapon;
            _currentWeapon = weapon;
            if (_currentRecipe == null)
            {
                Debug.LogWarning("[EnhancementService] 진행 가능한 강화 레시피가 없습니다.");
                return;
            }

            RecipeOutcome result = _currentRecipe.recipeOutcome;

            if (!HasRequiredRecipeMaterials(_currentRecipe, _currentWeapon, out _))
            {
                return;
            }

            ulong cost = weapon.Cost;
            if (!_playerData.TrySpend(cost))
            {
                Debug.LogWarning($"[EnhancementService]강화 비용이 부족합니다. 요구비용: {weapon.Cost}, 현재보유금액: {_playerData.Money.CurrentValue}");
                return;
            }
            totalCost += cost;

            ConsumeRecipeMaterials(_currentRecipe, _currentWeapon);

            bool success = UnityEngine.Random.value <= result.chance;

            SO_WeaponData currentWeaponData;
            if (success)
            {
                _soundPublisher.Publish(new PlaySoundEvent(40104));
                currentWeaponData = _weaponDatabase.Get(result.resultWeapon.Id) ?? result.resultWeapon;

                weapon.PushEnhanceStep(currentWeaponData.Id, result.resultWeapon.basePrice, currentWeaponData.cost);
                Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 성공, 결과물: {currentWeaponData.weaponName}");
                if (cachedPinnedWeaponEnhancePath != null && cachedPinnedWeaponEnhancePath.Count > 0)
                {
                    cachedPinnedWeaponEnhancePath.RemoveAt(0);
                }
                cachedWeaponId = currentWeaponData.Id;
            }
            else
            {
                _soundPublisher.Publish(new PlaySoundEvent(40101));
                _weaponRollbackService.RollbackTo(weapon, result.defaultFailWeapon);
                currentWeaponData = weapon.Data ?? result.defaultFailWeapon;
                Debug.Log($"[EnhancementService] 강화 요청 처리됨 -> 실패, 결과물: {currentWeaponData.weaponName}");
                cachedPinnedWeaponEnhancePath = null;
                cachedWeaponId = currentWeaponData.Id;
            }
            Debug.Log($"[EnhancementService] 현재 무기: {currentWeaponData.weaponName}, 가격: {weapon.Price} / 총 소모비용: {totalCost}");
            _weaponChangePublisher.Publish(new ChangeWeaponEvent(weapon: weapon, nextWeaponId: currentWeaponData.Id, totalCost: totalCost));

            UpdateNextRecipe();
        }

        /// <summary>
        /// 현재 모루 위 무기를 빠른 판매 가격으로 판매
        /// </summary>
        public void QuickSell()
        {
            if (_currentWeapon == null || !_currentWeapon.IsOwned) return;
            ulong baseSellPrice = _playerData.TryConsumeLatestPrice(_currentWeapon.WeaponId, out ulong latestPrice)
                ? latestPrice
                : _currentWeapon.Price;
            ulong price = ApplyEnhanceSellBonus(baseSellPrice, _currentWeapon.EnhanceLevel);
            // [임시] 테스트용: 판매가 0원이어도 빠른 판매가 동작하도록 차단 조건을 주석 처리
            // if (price == 0) return;
            // 마지막 갱신 이후 시세가 바뀌었을 수 있으므로 실제 판매가로 한 번 더 기록
            RecordProfitIfSellable(_currentWeapon, price);
            uint[] runeIds = new uint[_currentWeapon.ActiveRuneSlotCount];
            for (int i = 0; i < runeIds.Length; i++)
            {
                Rune rune = _currentWeapon.GetRune(i);
                runeIds[i] = rune != null ? rune.ItemId : 0u;
            }
            _quickSellPublisher.Publish(
                new QuickSellCompleteEvent
                {
                    DisplayName = _currentWeapon.DisplayName,
                    WeaponId = _currentWeapon.WeaponId,
                    RuneIds = runeIds,
                    SellPrice = price,
                    AccumulatedCost = _currentWeapon.TotalCost.CurrentValue,
                    BestProfitTime = _currentWeapon.BestProfitEnhanceLevel,
                    BestProfit = _currentWeapon.BestProfit
                }
            );
            _playerData.AddMoney(price);
            totalCost = 0;

            _selectedMaterials.Clear();

            _playerData.EquipmentInventory.Remove(_currentWeapon);

            EquipDraftStarterWeapon(_playerData.LastStarterWeaponId);
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }

    }
}