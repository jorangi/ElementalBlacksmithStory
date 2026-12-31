using System;
using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Data.DTO;
using ElementalBlacksmithStory.Events;
using ElementalBlacksmithStory.Inventory;
using R3;
using UnityEngine;

namespace ElementalBlacksmithStory.Core
{
    public class Weapon : IShopItem, IDisposable
    {
        private SO_WeaponData _weaponData;
        public SO_WeaponData Data => _weaponData;
        /// <summary>
        /// Weapon 인스턴스 Id 누적용
        /// </summary>
        private static uint lastId;

        /// <summary>
        /// Weapon 인스턴스의 id
        /// </summary>
        private readonly uint _id;
        public uint Id => _id;

        /// <summary>
        /// Weapon의 데이터 id
        /// </summary>
        public uint WeaponId => _weaponData.Id;

        /// <summary>
        /// 최종 비용
        /// </summary>
        private ulong _cost;
        public ulong Cost => _cost;

        /// <summary>
        /// 누적 가격(+최종)
        /// </summary>
        private ulong _basePrice;
        public ulong BasePrice => _basePrice;
        public ulong Price => _basePrice;
        private readonly SO_WeaponData _baseWeaponData;
        public SO_WeaponData BaseWeaponData => _baseWeaponData;
        private bool _isOwned = true;
        /// <summary>
        /// 인벤토리에 귀속된 소유 무기 여부 (false는 모루 위 임시 +0 무기)
        /// </summary>
        public bool IsOwned => _isOwned;
        public const int MaxEnhanceLevel = 99;
        public const int MaxRuneSlotCount = 3;
        public const int FirstBonusRuneSlotLevel = 1;
        public const int SecondBonusRuneSlotLevel = 2;
        public const int MaxEvolutionCandidateCount = 2;

        /// <summary>
        /// [Deprecated] 강화 히스토리 스택 (진화 강등 폐기로 미사용, 기존 롤백 코드 정리 전까지 유지)
        /// </summary>
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        private readonly Stack<EnhanceStep> _enhanceHistory = new();
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public IReadOnlyCollection<EnhanceStep> EnhanceHistory => _enhanceHistory;

        private readonly ReactiveProperty<int> _enhanceLevel = new(0);
        /// <summary>
        /// 현재 +N 강화
        /// </summary>
        public ReadOnlyReactiveProperty<int> EnhanceLevelProperty => _enhanceLevel;
        public int EnhanceLevel => _enhanceLevel.Value;
        /// <summary>
        /// 진화 조건 충족에 필요한 +N 강화 수치
        /// </summary>
        public int RequiredEnhanceLevel => _weaponData != null ? _weaponData.requiredEnhanceLevel : 0;
        /// <summary>
        /// 1회 +N 강화 기본 골드 비용
        /// </summary>
        public ulong EnhanceCost => _weaponData != null ? _weaponData.enhanceCost : 0UL;
        /// <summary>
        /// 진화 조건(+N 달성) 충족 여부
        /// </summary>
        public bool IsEvolutionConditionMet => RequiredEnhanceLevel > 0 && _enhanceLevel.Value >= RequiredEnhanceLevel;

        private readonly uint[] _evolutionCandidateRecipeIds = new uint[MaxEvolutionCandidateCount];
        private int _evolutionCandidateCount;
        private uint _selectedEvolutionRecipeId;
        private readonly Subject<uint> _onEvolutionSelected = new();
        private readonly ReactiveProperty<bool> _needsEvolutionChoice = new(false);
        private string _cachedDisplayName = string.Empty;
        /// <summary>
        /// 무기 데이터 설정 시점에 고정된 진화 후보 레시피 ID 배열
        /// </summary>
        public IReadOnlyList<uint> EvolutionCandidateRecipeIds => _evolutionCandidateRecipeIds;
        /// <summary>
        /// 고정된 진화 후보 개수 (0 ~ 2)
        /// </summary>
        public int EvolutionCandidateCount => _evolutionCandidateCount;
        /// <summary>
        /// 유저가 선택해 고정한 진화 레시피 ID
        /// </summary>
        public uint SelectedEvolutionRecipeId => _selectedEvolutionRecipeId;
        /// <summary>
        /// 진화 루트 선택 완료 여부
        /// </summary>
        public bool HasSelectedEvolution => _selectedEvolutionRecipeId != 0;
        /// <summary>
        /// +N 강화 가능 여부 (최대 99 미만)
        /// </summary>
        public bool CanEnhance => _enhanceLevel.Value < MaxEnhanceLevel;
        /// <summary>
        /// 진화 조건은 충족했으나 2택 루트 선택이 필요한 상태인지 여부
        /// </summary>
        public bool NeedsEvolutionChoice => !HasSelectedEvolution && _evolutionCandidateCount > 1 && IsEvolutionConditionMet;
        /// <summary>
        /// 진화 선택 필요 여부 반응형 프로퍼티 (조건 충족/선택 완료/무기 교체 시 갱신)
        /// </summary>
        public ReadOnlyReactiveProperty<bool> NeedsEvolutionChoiceProperty => _needsEvolutionChoice;
        /// <summary>
        /// 진화 버튼 활성화 가능 여부 (루트 고정 완료 + 현재 강화 수치가 진화 기준 이상)
        /// </summary>
        public bool CanEvolve => HasSelectedEvolution && IsEvolutionConditionMet;
        /// <summary>
        /// 진화 레시피 ID
        /// </summary>
        public Observable<uint> OnEvolutionSelected => _onEvolutionSelected;
        /// <summary>
        /// 강화 수치가 반영된 무기 표시 이름 (+0은 생략, +1 이상은 "무기명 +N")
        /// </summary>
        public string DisplayName => _cachedDisplayName;

        public ReactiveProperty<ulong> _totalCost = new(0);
        public ReadOnlyReactiveProperty<ulong> TotalCost => _totalCost;
        private bool _hasBestProfitRecord;
        private uint _bestProfitEnhanceLevel;
        private long _bestProfit;

        /// <summary>
        /// 동일 무기 ID 기준으로 최고 손익 기록이 1회 이상 갱신되었는지 여부
        /// </summary>
        public bool HasBestProfitRecord => _hasBestProfitRecord;

        /// <summary>
        /// 동일 무기 ID 기준으로 가장 이득이던(또는 손실이 적었던) 시점의 +N 강화 수치
        /// </summary>
        public uint BestProfitEnhanceLevel => _bestProfitEnhanceLevel;

        /// <summary>
        /// 동일 무기 ID 기준으로 기록된 최고 손익 (판매가 - 누적 비용)
        /// </summary>
        public long BestProfit => _bestProfit;
        string IShopItem.Name => _cachedDisplayName;
        string IShopItem.Description => string.Empty;
        public ulong Value => _basePrice;

        uint IShopItem.ItemId => Data != null ? WeaponId : 0;

        /// <summary>
        /// 상점 진열용 재고 (0: 품절, -1: 무한 재고). 플레이어가 가진 무기는 항상 1
        /// </summary>
        private int _count = 1;
        int IShopItem.Count => _count;
        public ShopItemCategory Category => (WeaponId >= 11000 && WeaponId <= 11999) ? ShopItemCategory.Bow : ShopItemCategory.Sword;
        private static readonly int StatTypeCount = Enum.GetValues(typeof(StatType)).Length;
        private readonly Stat[] _stats = new Stat[StatTypeCount];
        public IReadOnlyList<Stat> Stats => _stats;


        /// <summary>
        /// 무기 데이터의 기본 스탯으로 Stat 배열 초기화
        /// </summary>
        private void InitStats()
        {
            var empty = Array.Empty<StatModifier>();
            for (int i = 0; i < StatTypeCount; i++)
            {
                float baseVal = _weaponData != null ? _weaponData.GetBaseStat((StatType)i) : 0f;
                _stats[i] = new Stat(baseVal, empty);
            }
        }

        /// <summary>
        /// 현재 무기 데이터의 기본 스탯으로 기존 Stat의 BaseValue 동기화
        /// </summary>
        private void SyncBaseStats()
        {
            for (int i = 0; i < StatTypeCount; i++)
            {
                float baseVal = _weaponData != null ? _weaponData.GetBaseStat((StatType)i) : 0f;
                _stats[i].SetBaseValue(baseVal);
            }
        }
        /// <summary>
        /// 스탯 값을 조회하는 함수
        /// </summary>
        /// <param name="statType"></param>
        /// <returns></returns>
        public float GetStatValue(StatType statType)
        {
            int idx = (int)statType;
            if (idx < 0 || idx >= StatTypeCount) return 0f;
            return _stats[idx].Value;
        }
        /// <summary>
        /// 스탯을 조회하는 함수
        /// </summary>
        /// <param name="statType"></param>
        /// <returns></returns>
        public Stat GetStat(StatType statType)
        {
            int idx = (int)statType;
            if (idx < 0 || idx >= StatTypeCount) return null;
            return _stats[idx];
        }
        /// <summary>
        /// 스탯 모디파이어를 추가하는 함수
        /// </summary>
        /// <param name="statType"></param>
        /// <param name="modifier"></param>
        /// <returns></returns>
        public ModifierHandle AddStatModifier(StatType statType, StatModifier modifier)
        {
            int idx = (int)statType;
            if (idx < 0 || idx >= StatTypeCount) return default;
            return _stats[idx].AddModifier(modifier);
        }
        private Weapon(WeaponSaveData saveData, SO_WeaponData weaponData, SO_WeaponData baseWeaponData)
        {
            _id = saveData.InstanceId;
            if (lastId <= saveData.InstanceId)
            {
                lastId = saveData.InstanceId + 1;
            }
            _weaponData = weaponData;
            _baseWeaponData = baseWeaponData;
            _isOwned = true;
            _cost = saveData.Cost;
            _basePrice = saveData.BasePrice;
            _enhanceLevel.Value = Mathf.Clamp(saveData.EnhanceLevel, 0, MaxEnhanceLevel);
            _selectedEvolutionRecipeId = saveData.SelectedEvolutionRecipeId;
            _evolutionCandidateCount = 0;
            if (saveData.EvolutionCandidateRecipeIds != null)
            {
                int count = Mathf.Min(saveData.EvolutionCandidateRecipeIds.Length, MaxEvolutionCandidateCount);
                for (int i = 0; i < count; i++)
                {
                    if (saveData.EvolutionCandidateRecipeIds[i] != 0)
                    {
                        _evolutionCandidateRecipeIds[_evolutionCandidateCount++] = saveData.EvolutionCandidateRecipeIds[i];
                    }
                }
            }
            if (_evolutionCandidateCount == 0 && _weaponData != null && _weaponData.recipes != null && _weaponData.recipes.Count > 0)
            {
                RollEvolutionCandidates();
            }
            RefreshNeedsEvolutionChoice();
            if (saveData.TotalEnhanceCost > 0)
            {
                _totalCost.OnNext(saveData.TotalEnhanceCost);
            }
            _hasBestProfitRecord = saveData.HasBestProfitRecord;
            _bestProfitEnhanceLevel = saveData.BestProfitEnhanceLevel > (uint)MaxEnhanceLevel
                ? (uint)MaxEnhanceLevel
                : saveData.BestProfitEnhanceLevel;
            _bestProfit = saveData.BestProfit;
#pragma warning disable CS0618
            _runeSlot = ActiveRuneSlotCount;
            if (saveData.EnhanceHistory != null)
            {
                for (int i = 0; i < saveData.EnhanceHistory.Count; i++)
                {
                    var step = saveData.EnhanceHistory[i];
                    PushEnhanceStep(new EnhanceStep(step.WeaponId, step.AddedBasePrice, step.Cost));
                }
            }
#pragma warning restore CS0618
            RefreshDisplayName();
            InitStats();
        }
        public void OnPurchased(IInventoryContext context, uint amount)
        {
            if (_count > 0) _count -= (int)amount;

            // 본 객체는 상점 진열용이므로 플레이어에게는 새 인스턴스를 지급
            var publisher = context.AcquireItemPublisher;
            for (int i = 0; i < amount; i++)
            {
                publisher.Publish(new AcquireItemEvent(new Weapon(_weaponData), sender: "Shop", reason: "Shop_Purchase"));
            }
        }

        public uint GetOwnedCount(IInventoryContext context)
        {
            if (context == null || context.EquipmentInventory == null) return 0;
            int count = context.EquipmentInventory.GetCountByWeaponId(WeaponId);
            return count > 0 ? (uint)count : 0;
        }

        public void OnSold(IInventoryContext context, uint amount)
        {
            if (context == null || context.EquipmentInventory == null) return;
            context.EquipmentInventory.RemoveByWeaponId(WeaponId, (int)amount);
        }
        [Obsolete("룬 슬롯 수는 BaseRuneSlotCount와 EnhanceLevel(+50, +99)로 계산되는 ActiveRuneSlotCount를 사용하세요.")]
        private int _runeSlot = 2;
        private readonly Rune[] _runes = new Rune[MaxRuneSlotCount];
        private readonly Subject<int> _onRuneSlotChanged = new();
        private readonly Subject<(int socketIndex, Rune rune)> _onRuneChanged = new();

        /// <summary>
        /// 무기 데이터의 기본 룬 슬롯 수 (0 ~ 3)
        /// </summary>
        public int BaseRuneSlotCount => _weaponData != null ? Mathf.Clamp(_weaponData.baseRuneSlotCount, 0, MaxRuneSlotCount) : 0;

        /// <summary>
        /// 현재 강화 수치(+50, +99)로 추가 개방된 룬 슬롯 수 (0 ~ 2)
        /// </summary>
        public int BonusRuneSlotCount
        {
            get
            {
                int level = _enhanceLevel.Value;
                int bonus = 0;
                if (level >= FirstBonusRuneSlotLevel) bonus++;
                if (level >= SecondBonusRuneSlotLevel) bonus++;
                return bonus;
            }
        }

        /// <summary>
        /// 현재 활성화된 총 룬 소켓 슬롯 수 (최대 3)
        /// </summary>
        public int ActiveRuneSlotCount => Mathf.Clamp(BaseRuneSlotCount + BonusRuneSlotCount, 0, MaxRuneSlotCount);

        /// <summary>
        /// 해당 소켓 인덱스가 현재 잠금 상태인지 여부 (강화 하락 또는 저슬롯 진화로 비활성화된 슬롯)
        /// </summary>
        public bool IsRuneSlotLocked(int socketIndex)
        {
            return socketIndex >= 0 && socketIndex < MaxRuneSlotCount && socketIndex >= ActiveRuneSlotCount;
        }

        /// <summary>
        /// 해당 소켓이 잠금 상태이면서 룬이 장착되어 있는지 여부
        /// </summary>
        public bool HasLockedRune(int socketIndex)
        {
            return IsRuneSlotLocked(socketIndex) && _runes[socketIndex] != null;
        }

        /// <summary>
        /// 잠김 여부와 무관하게 무기에 룬이 1개 이상 장착되어 있는지 여부 (빠른 판매 확인용)
        /// </summary>
        public bool HasAnyRune()
        {
            for (int i = 0; i < _runes.Length; i++)
            {
                if (_runes[i] != null) return true;
            }
            return false;
        }

        /// <summary>
        /// [Deprecated] 현재 무기에 해금된 룬 소켓 슬롯 수 (ActiveRuneSlotCount로 이전 예정)
        /// </summary>
        [Obsolete("ActiveRuneSlotCount를 사용하세요. 기존 룬 시스템 이전 전까지 유지합니다.")]
        public int RuneSlot => _runeSlot;

        /// <summary>
        /// 룬 슬롯 목록 읽기 전용 컬렉션
        /// </summary>
        public IReadOnlyList<Rune> Runes => _runes;

        /// <summary>
        /// 룬 슬롯 수 변경 시 발행되는 Observable
        /// </summary>
        public Observable<int> OnRuneSlotChanged => _onRuneSlotChanged;

        /// <summary>
        /// 룬 장착/해제 시 발행되는 Observable (socketIndex, rune)
        /// </summary>
        public Observable<(int socketIndex, Rune rune)> OnRuneChanged => _onRuneChanged;

        /// <summary>
        /// 소켓 인덱스로 룬 조회 (인덱서)
        /// </summary>
        public Rune this[int socketIndex] => GetRune(socketIndex);
        public Weapon(SO_WeaponData weaponData, bool isOwned = true, int count = 1)
        {
            _count = count;
            _id = lastId++;
            _weaponData = weaponData;
            _baseWeaponData = weaponData;
            _isOwned = isOwned;
            _cost = weaponData != null ? weaponData.cost : 0;
            _basePrice = weaponData != null ? weaponData.basePrice : 0;
            if (_isOwned)
            {
                RollEvolutionCandidates();
            }
            else
            {
                ClearEvolutionCandidates();
            }
            RefreshDisplayName();
#pragma warning disable CS0618
            _runeSlot = ActiveRuneSlotCount;
#pragma warning restore CS0618
            InitStats();
        }
        /// <summary>
        /// 모루에 올려두는 미소유 임시(+0) 무기를 생성합니다.
        /// </summary>
        public static Weapon CreateDraft(SO_WeaponData weaponData) => new Weapon(weaponData, isOwned: false);
        /// <summary>
        /// 임시 무기를 소유 무기로 전환하고 아직 추첨되지 않은 진화 후보를 확정합니다.
        /// </summary>
        public bool PromoteToOwned()
        {
            if (_isOwned) return false;
            _isOwned = true;
            if (_evolutionCandidateCount == 0 && _weaponData != null && _weaponData.recipes != null && _weaponData.recipes.Count > 0)
            {
                RollEvolutionCandidates();
            }
            else
            {
                RefreshNeedsEvolutionChoice();
            }
            return true;
        }
        /// <summary>
        /// SO 데이터 설정 (소유 무기일 때만 진화 후보 레시피 2개 무작위 고정 포함)
        /// </summary>
        /// <param name="weaponData">새로운 SO 데이터</param>
        public void SetData(SO_WeaponData weaponData)
        {
            uint prevWeaponId = WeaponId;
            int prevActiveSlots = ActiveRuneSlotCount;
            _weaponData = weaponData;
            if (weaponData == null || weaponData.Id != prevWeaponId)
            {
                ResetBestProfitRecord();
            }
            SyncBaseStats();
            if (_isOwned)
            {
                RollEvolutionCandidates();
            }
            else
            {
                ClearEvolutionCandidates();
            }
            RefreshDisplayName();
            NotifyRuneSlotChangeIfNeeded(prevActiveSlots);
        }

        private void ClearEvolutionCandidates()
        {
            _evolutionCandidateCount = 0;
            _selectedEvolutionRecipeId = 0;
            for (int i = 0; i < MaxEvolutionCandidateCount; i++)
            {
                _evolutionCandidateRecipeIds[i] = 0;
            }
            RefreshNeedsEvolutionChoice();
        }

        /// <summary>
        /// 현재 무기 데이터의 가능한 진화 레시피 중 최대 2개를 무할당 저수지 샘플링으로 추첨·고정합니다.
        /// 단일 경로(1개)인 경우 선택 절차 없이 자동으로 고정됩니다.
        /// </summary>
        private void RollEvolutionCandidates()
        {
            ClearEvolutionCandidates();

            if (_weaponData == null || _weaponData.recipes == null || _weaponData.recipes.Count == 0)
            {
                return;
            }

            var recipes = _weaponData.recipes;
            int validCount = 0;
            for (int i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                if (recipe == null || recipe.recipeOutcome.resultWeapon == null) continue;

                uint recipeId = recipe.Id;
                bool isDuplicate = false;
                int filled = validCount < MaxEvolutionCandidateCount ? validCount : MaxEvolutionCandidateCount;
                for (int j = 0; j < filled; j++)
                {
                    if (_evolutionCandidateRecipeIds[j] == recipeId)
                    {
                        isDuplicate = true;
                        break;
                    }
                }
                if (isDuplicate) continue;

                if (validCount < MaxEvolutionCandidateCount)
                {
                    _evolutionCandidateRecipeIds[validCount] = recipeId;
                }
                else
                {
                    int pickIndex = UnityEngine.Random.Range(0, validCount + 1);
                    if (pickIndex < MaxEvolutionCandidateCount)
                    {
                        _evolutionCandidateRecipeIds[pickIndex] = recipeId;
                    }
                }
                validCount++;
            }

            _evolutionCandidateCount = validCount < MaxEvolutionCandidateCount ? validCount : MaxEvolutionCandidateCount;
            if (_evolutionCandidateCount == 1)
            {
                _selectedEvolutionRecipeId = _evolutionCandidateRecipeIds[0];
            }
            RefreshNeedsEvolutionChoice();
        }

        private void RefreshNeedsEvolutionChoice()
        {
            bool needsChoice = NeedsEvolutionChoice;
            if (_needsEvolutionChoice.Value != needsChoice)
            {
                _needsEvolutionChoice.Value = needsChoice;
            }
        }

        /// <summary>
        /// 강화 수치를 반영한 무기 표시 이름 캐시 갱신 (+0은 생략)
        /// </summary>
        private void RefreshDisplayName()
        {
            if (_weaponData == null || string.IsNullOrEmpty(_weaponData.weaponName))
            {
                _cachedDisplayName = string.Empty;
                return;
            }

            int level = _enhanceLevel.Value;
            _cachedDisplayName = level > 0
                ? ZString.Format("{0} +{1}", _weaponData.weaponName, level)
                : _weaponData.weaponName;
        }

        private void NotifyRuneSlotChangeIfNeeded(int prevActiveSlots)
        {
            int nextActiveSlots = ActiveRuneSlotCount;
#pragma warning disable CS0618
            _runeSlot = nextActiveSlots;
#pragma warning restore CS0618
            if (nextActiveSlots != prevActiveSlots)
            {
                _onRuneSlotChanged.OnNext(nextActiveSlots);
            }
        }

        /// <summary>
        /// +N 강화 성공 적용 (기본 +1, 최대 +99)
        /// </summary>
        public bool ApplyEnhanceSuccess(int delta = 1)
        {
            if (delta <= 0 || _enhanceLevel.Value >= MaxEnhanceLevel) return false;
            SetEnhanceLevel(_enhanceLevel.Value + delta);
            return true;
        }

        /// <summary>
        /// +N 강화 실패 적용 (기본 -1, 최소 +0 유지)
        /// </summary>
        public bool ApplyEnhanceFailure(int delta = 1)
        {
            if (delta <= 0 || _enhanceLevel.Value <= 0) return false;
            SetEnhanceLevel(_enhanceLevel.Value - delta);
            return true;
        }

        private void SetEnhanceLevel(int targetLevel)
        {
            int clamped = Mathf.Clamp(targetLevel, 0, MaxEnhanceLevel);
            if (clamped == _enhanceLevel.Value) return;

            int prevActiveSlots = ActiveRuneSlotCount;
            _enhanceLevel.Value = clamped;
            RefreshDisplayName();
            RefreshNeedsEvolutionChoice();
            NotifyRuneSlotChangeIfNeeded(prevActiveSlots);
        }

        /// <summary>
        /// 고정된 진화 후보 중 하나를 선택해 영구 고정합니다.
        /// </summary>
        public bool TrySelectEvolutionRecipe(uint recipeId)
        {
            if (recipeId == 0 || HasSelectedEvolution || !IsEvolutionConditionMet) return false;

            bool isValidCandidate = false;
            for (int i = 0; i < _evolutionCandidateCount; i++)
            {
                if (_evolutionCandidateRecipeIds[i] == recipeId)
                {
                    isValidCandidate = true;
                    break;
                }
            }
            if (!isValidCandidate) return false;

            _selectedEvolutionRecipeId = recipeId;
            RefreshNeedsEvolutionChoice();
            _onEvolutionSelected.OnNext(recipeId);
            return true;
        }

        /// <summary>
        /// 인덱스에 해당하는 진화 후보 레시피 조회 (0 ~ EvolutionCandidateCount - 1)
        /// </summary>
        public SO_CraftRecipe GetEvolutionCandidateRecipe(int candidateIndex)
        {
            if (candidateIndex < 0 || candidateIndex >= _evolutionCandidateCount) return null;
            return FindRecipeById(_evolutionCandidateRecipeIds[candidateIndex]);
        }

        /// <summary>
        /// 현재 선택 고정된 진화 레시피 조회 (미선택 시 null)
        /// </summary>
        public SO_CraftRecipe GetSelectedEvolutionRecipe()
        {
            if (_selectedEvolutionRecipeId == 0) return null;
            return FindRecipeById(_selectedEvolutionRecipeId);
        }

        private SO_CraftRecipe FindRecipeById(uint recipeId)
        {
            if (recipeId == 0 || _weaponData == null || _weaponData.recipes == null) return null;
            var recipes = _weaponData.recipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                if (recipe != null && recipe.Id == recipeId)
                {
                    return recipe;
                }
            }
            return null;
        }

        /// <summary>
        /// 진화 실행: 다음 단계 무기 데이터로 교체하고 +N 강화 수치를 +0으로 초기화합니다.
        /// 넘치는 룬 슬롯은 잠금 상태로 전환되며 장착된 룬은 유지됩니다.
        /// </summary>
        public void ApplyEvolution(SO_WeaponData nextWeaponData)
        {
            if (nextWeaponData == null) return;

            int prevActiveSlots = ActiveRuneSlotCount;
            _enhanceLevel.Value = 0;
            _weaponData = nextWeaponData;
            _cost = nextWeaponData.cost;
            _basePrice = nextWeaponData.basePrice;
            ResetBestProfitRecord();
            SyncBaseStats();
            RollEvolutionCandidates();
            RefreshDisplayName();
            NotifyRuneSlotChangeIfNeeded(prevActiveSlots);
        }

        /// <summary>
        /// 판매가와 누적 비용의 차이(손익)를 오버플로우·부호 반전 없이 계산
        /// </summary>
        public static long CalculateProfit(ulong sellPrice, ulong accumulatedCost)
        {
            if (sellPrice >= accumulatedCost)
            {
                ulong diff = sellPrice - accumulatedCost;
                return diff > (ulong)long.MaxValue ? long.MaxValue : (long)diff;
            }
            else
            {
                ulong diff = accumulatedCost - sellPrice;
                return diff > (ulong)long.MaxValue ? long.MinValue : -(long)diff;
            }
        }

        /// <summary>
        /// 현재 강화 수치와 누적 비용 기준으로 최고 손익 스냅샷을 갱신
        /// </summary>
        public void RecordProfitSnapshot(ulong sellPrice)
        {
            uint level = _enhanceLevel.Value > 0 ? (uint)_enhanceLevel.Value : 0u;
            RecordProfitSnapshot(level, CalculateProfit(sellPrice, _totalCost.Value));
        }

        /// <summary>
        /// 지정 강화 수치와 손익으로 최고 손익 스냅샷을 갱신 (최초 기록이거나 기존 최고 손익 초과 시에만 갱신)
        /// </summary>
        public void RecordProfitSnapshot(uint enhanceLevel, long profit)
        {
            if (!_hasBestProfitRecord || profit > _bestProfit)
            {
                _hasBestProfitRecord = true;
                _bestProfitEnhanceLevel = enhanceLevel > (uint)MaxEnhanceLevel ? (uint)MaxEnhanceLevel : enhanceLevel;
                _bestProfit = profit;
            }
        }

        /// <summary>
        /// 동일 무기 ID 기준 최고 손익 기록 초기화
        /// </summary>
        public void ResetBestProfitRecord()
        {
            _hasBestProfitRecord = false;
            _bestProfitEnhanceLevel = 0u;
            _bestProfit = 0L;
        }

        /// <summary>
        /// 누적 소요 비용 추가
        /// </summary>
        public void AddTotalCost(ulong cost)
        {
            if (cost == 0) return;
            _totalCost.OnNext(_totalCost.Value + cost);
        }
        /// <summary>
        /// 기본 가격 설정
        /// </summary>
        /// <param name="basePrice">새로운 기본 가격</param>
        public void SetBasePrice(ulong basePrice)
        {
            _basePrice = basePrice;
        }
        /// <summary>
        /// 비용 설정
        /// </summary>
        /// <param name="cost">새로운 비용</param>
        public void SetCost(ulong cost)
        {
            _cost = cost;
        }
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public void PushEnhanceStep(EnhanceStep step)
        {
            _enhanceHistory.Push(step);
            _totalCost.OnNext(_totalCost.Value + step.Cost);
        }
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public EnhanceStep PopEnhanceStep()
        {
            var step = _enhanceHistory.Pop();
            _totalCost.OnNext(_totalCost.Value >= step.Cost ? _totalCost.Value - step.Cost : 0);
            return step;
        }
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public bool TryPeekEnhanceStep(out EnhanceStep result)
        {
            if (_enhanceHistory.Count > 0)
            {
                result = _enhanceHistory.Peek();
                return true;
            }
            result = default;
            return false;
        }
        /// <summary>
        /// [Deprecated] 강화 히스토리 설정
        /// </summary>
        /// <param name="weaponId">무기 ID</param>
        /// <param name="addedBasePrice">추가된 기본 가격</param>
        /// <param name="nextCost">다음 비용</param>
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public void PushEnhanceStep(uint weaponId, ulong addedBasePrice, ulong nextCost)
        {
            PushEnhanceStep(new EnhanceStep(weaponId, addedBasePrice, nextCost));
            _basePrice += addedBasePrice;
            _cost = nextCost;
        }
        /// <summary>
        /// [Deprecated] 기본 가격 추가
        /// </summary>
        /// <param name="price">추가할 기본 가격</param>
        [Obsolete("현재 사용되지 않는 구버전 가격 누적 메서드입니다. 추후 정리 예정.")]
        public void PushPrice(ulong price)
        {
            _basePrice += price;
        }
        /// <summary>
        /// [Deprecated] 기본 가격 초기화
        /// </summary>
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
        public void ClearPrice()
        {
            _enhanceHistory.Clear();
            _basePrice = 0;
        }
        /// <summary>
        /// [Deprecated] 비용 초기화
        /// </summary>
        [Obsolete("현재 사용되지 않는 구버전 비용 초기화 메서드입니다. 추후 정리 예정.")]
        public void ClearCost()
        {
            _cost = 0;
        }

        /// <summary>
        /// 활성 소켓에 룬 장착 (잠긴 슬롯에는 장착 불가)
        /// </summary>
        /// <param name="rune">장착할 룬</param>
        /// <param name="socketIndex">장착할 소켓 인덱스</param>
        /// <returns>장착 해제된 룬, 없으면 null</returns>
        public void EquipRune(Rune rune, int socketIndex, out Rune unequippedRune)
        {
            int activeSlots = ActiveRuneSlotCount;
            if (activeSlots == 0 || socketIndex < 0 || socketIndex >= activeSlots)
            {
                Debug.LogWarning("활성화된 소켓 슬롯이 존재하지 않습니다.");
                unequippedRune = null;
                return;
            }
            unequippedRune = _runes[socketIndex];
            _runes[socketIndex] = rune;

            _onRuneChanged.OnNext((socketIndex, rune));
        }

        public bool EquipRune(Rune rune, int socketIndex)
        {
            int activeSlots = ActiveRuneSlotCount;
            if (activeSlots == 0 || socketIndex < 0 || socketIndex >= activeSlots)
            {
                Debug.LogWarning("활성화된 소켓 슬롯이 존재하지 않습니다.");
                return false;
            }
            EquipRune(rune, socketIndex, out _);
            return true;
        }

        /// <summary>
        /// 활성 소켓에서 룬 장착 해제 (잠긴 슬롯은 UnequipLockedRune 사용)
        /// </summary>
        /// <param name="socketIndex">장착 해제할 소켓 인덱스</param>
        /// <returns>장착 해제된 룬, 없으면 null</returns>
        public void UnequipRune(int socketIndex, out Rune unequippedRune)
        {
            int activeSlots = ActiveRuneSlotCount;
            if (activeSlots == 0 || socketIndex < 0 || socketIndex >= activeSlots)
            {
                Debug.LogWarning("활성화된 소켓 슬롯이 존재하지 않습니다.");
                unequippedRune = null;
                return;
            }
            unequippedRune = _runes[socketIndex];
            _runes[socketIndex] = null;
            _onRuneChanged.OnNext((socketIndex, null));
        }

        public bool UnequipRune(int socketIndex)
        {
            int activeSlots = ActiveRuneSlotCount;
            if (activeSlots == 0 || socketIndex < 0 || socketIndex >= activeSlots)
            {
                Debug.LogWarning("활성화된 소켓 슬롯이 존재하지 않습니다.");
                return false;
            }
            UnequipRune(socketIndex, out _);
            return true;
        }

        /// <summary>
        /// 잠긴 슬롯에 남아있는 룬을 강제 해제합니다 (장비점 2배 비용 해제용).
        /// </summary>
        public bool UnequipLockedRune(int socketIndex, out Rune unequippedRune)
        {
            if (!IsRuneSlotLocked(socketIndex) || _runes[socketIndex] == null)
            {
                unequippedRune = null;
                return false;
            }
            unequippedRune = _runes[socketIndex];
            _runes[socketIndex] = null;
            _onRuneChanged.OnNext((socketIndex, null));
            return true;
        }

        /// <summary>
        /// [Deprecated] 해금된 룬 소켓 슬롯 수 수동 설정 (0 ~ 3)
        /// </summary>
        [Obsolete("룬 슬롯은 무기 기본 슬롯과 현재 강화 수치(+50, +99)로 자동 결정됩니다.")]
        public void SetRuneSlot(int slotCount)
        {
            _runeSlot = Mathf.Clamp(slotCount, 0, _runes.Length);
            _onRuneSlotChanged.OnNext(_runeSlot);
        }

        /// <summary>
        /// 잠금 여부와 무관하게 슬롯에 장착된 원본 룬 조회 (잠긴 룬 확인·해제용)
        /// </summary>
        public Rune GetRawRune(int socketIndex)
        {
            if (socketIndex < 0 || socketIndex >= _runes.Length) return null;
            return _runes[socketIndex];
        }

        /// <summary>
        /// 활성 소켓에 장착된 룬 확인 (잠긴 슬롯의 룬은 기능하지 않도록 null 반환)
        /// </summary>
        /// <param name="socketIndex">확인할 소켓 인덱스</param>
        /// <returns>장착된 활성 룬</returns>
        public Rune GetRune(int socketIndex)
        {
            int activeSlots = ActiveRuneSlotCount;
            if (activeSlots == 0 || socketIndex < 0 || socketIndex >= activeSlots)
            {
                return null;
            }
            return _runes[socketIndex];
        }

        public void Dispose()
        {
            _enhanceLevel.Dispose();
            _totalCost.Dispose();
            _onRuneSlotChanged.Dispose();
            _onRuneChanged.Dispose();
            _onEvolutionSelected.Dispose();
            _needsEvolutionChoice.Dispose();
        }
        public WeaponSaveData ToSaveData()
        {
            uint[] runeIds = new uint[_runes.Length];
            for (int i = 0; i < _runes.Length; i++)
            {
                runeIds[i] = _runes[i] != null ? _runes[i].Id : 0;
            }
            uint[] candidateIds = new uint[_evolutionCandidateCount];
            for (int i = 0; i < _evolutionCandidateCount; i++)
            {
                candidateIds[i] = _evolutionCandidateRecipeIds[i];
            }
#pragma warning disable CS0618
            var historyList = new List<EnhanceStepSaveData>(_enhanceHistory.Count);
            var steps = _enhanceHistory.ToArray();
            for (int i = steps.Length - 1; i >= 0; i--)
            {
                historyList.Add(new EnhanceStepSaveData
                {
                    WeaponId = steps[i].WeaponId,
                    AddedBasePrice = steps[i].AddedBasePrice,
                    Cost = steps[i].Cost,
                });
            }
            return new WeaponSaveData
            {
                InstanceId = Id,
                WeaponDataId = _weaponData != null ? _weaponData.Id : 0,
                BaseWeaponDataId = _baseWeaponData != null ? _baseWeaponData.Id : 0,
                Cost = _cost,
                BasePrice = _basePrice,
                Price = _basePrice,
                RuneSlot = _runeSlot,
                SocketedRuneIds = runeIds,
                EnhanceHistory = historyList,
                EnhanceLevel = _enhanceLevel.Value,
                EvolutionCandidateRecipeIds = candidateIds,
                SelectedEvolutionRecipeId = _selectedEvolutionRecipeId,
                TotalEnhanceCost = _totalCost.Value,
                HasBestProfitRecord = _hasBestProfitRecord,
                BestProfitEnhanceLevel = _bestProfitEnhanceLevel,
                BestProfit = _bestProfit
            };
#pragma warning restore CS0618
        }
        public static Weapon FromSaveData(WeaponSaveData saveData, SO_WeaponData weaponData, SO_WeaponData baseWeaponData, SO_RuneDatabase runeDatabase = null)
        {
            if (saveData == null)
            {
                Debug.LogError("[Weapon] SaveData가 비어있습니다.");
                return null;
            }
            var weapon = new Weapon(saveData, weaponData, baseWeaponData);

            if (runeDatabase != null && saveData.SocketedRuneIds != null)
            {
                int count = Mathf.Min(saveData.SocketedRuneIds.Length, weapon._runes.Length);
                for (int i = 0; i < count; i++)
                {
                    var runeId = saveData.SocketedRuneIds[i];
                    if (runeId > 0)
                    {
                        var rune = runeDatabase.Get(runeId);
                        if (rune != null)
                        {
                            // 잠긴 슬롯에 장착되어 있던 룬도 유실되지 않도록 직접 복원
                            weapon._runes[i] = new Rune(rune);
                        }
                    }
                }
            }
            return weapon;
        }
    }

    [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 추후 정리 예정.")]
    public readonly struct EnhanceStep
    {
        public uint WeaponId { get; }
        public ulong AddedBasePrice { get; }
        public ulong Cost { get; }

        public EnhanceStep(uint weaponId, ulong addedBasePrice, ulong cost)
        {
            WeaponId = weaponId;
            AddedBasePrice = addedBasePrice;
            Cost = cost;
        }
    }
}