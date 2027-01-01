using System;
using System.Collections.Generic;
using System.Threading;
using Alchemy.Inspector;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public readonly struct ForgeMaterialDisplayData
    {
        public readonly Sprite Icon;
        public readonly uint OwnedCount;
        public readonly uint RequiredCount;
        public readonly bool IsFulfilled;

        public ForgeMaterialDisplayData(Sprite icon, uint ownedCount, uint requiredCount, bool isFulfilled)
        {
            Icon = icon;
            OwnedCount = ownedCount;
            RequiredCount = requiredCount;
            IsFulfilled = isFulfilled;
        }
    }

    public class ForgeView : MonoBehaviour
    {
        [Serializable]
        private struct MaterialSlot
        {
            [SerializeField] private GameObject _root;
            [SerializeField] private Image _iconImage;
            [SerializeField] private TextMeshProUGUI _amountText;

            public GameObject Root => _root;
            public Image IconImage => _iconImage;
            public TextMeshProUGUI AmountText => _amountText;
        }

        [BoxGroup("텍스트")]
        [LabelText("무기 이름")]
        [SerializeField] private TextMeshProUGUI _weaponNameText;
        [BoxGroup("텍스트")]
        [LabelText("강화 확률")]
        [SerializeField] private TextMeshProUGUI _enhanceChanceText;
        [BoxGroup("텍스트")]
        [LabelText("강화 비용")]
        [SerializeField] private TextMeshProUGUI _enhanceCostText;
        [BoxGroup("텍스트")]
        [LabelText("빠른 판매 금액")]
        [SerializeField] private TextMeshProUGUI _quickSellPriceText;

        [FoldoutGroup("재료 슬롯")]
        [SerializeField] private MaterialSlot[] _materialSlots;

        [BoxGroup("버튼")]
        [SerializeField] private Button _enhanceButton;
        [BoxGroup("버튼")]
        [SerializeField] private Button _quickSellButton;
        [BoxGroup("버튼")]
        [SerializeField] private Button _inventoryButton;
        [BoxGroup("버튼")]
        [SerializeField] private Button _recipeTreeButton;


        [FoldoutGroup("레거시")]
        [Obsolete("누적 소요는 판매 이후 모달에서 표시할 예정")]
        [SerializeField] private TextMeshProUGUI _accumulatedCostText;

        public Observable<Unit> OnEnhanceButtonAsObservable()
        {
            if (_enhanceButton == null)
            {
                Debug.LogWarning("[ForgeView]_enhanceButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _enhanceButton.OnClickAsObservable();
        }
        public Observable<Unit> OnQuickSellButtonAsObservable()
        {
            if (_quickSellButton == null)
            {
                Debug.LogWarning("[ForgeView]_quickSellButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _quickSellButton.OnClickAsObservable();
        }
        public Observable<Unit> OnInventoryButtonAsObservable()
        {
            if (_inventoryButton == null)
            {
                Debug.LogWarning("[ForgeView]_inventoryButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _inventoryButton.OnClickAsObservable();
        }
        public Observable<Unit> OnRecipeTreeButtonAsObservable()
        {
            if (_recipeTreeButton == null)
            {
                Debug.LogWarning("[ForgeView]_recipeTreeButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _recipeTreeButton.OnClickAsObservable();
        }
        public void SetQuickSellInteractable(bool interactable)
        {
            if (_quickSellButton != null)
            {
                _quickSellButton.interactable = interactable;
            }
        }
        public void SetWeaponNameText(string text)
        {
            _weaponNameText.SetText(text);
        }
        public void SetEnhanceCostText(string text)
        {
            _enhanceCostText.SetText(text);
        }
        [Obsolete("추후 빠른 판매 결과 모달에서 띄울 것")]
        public void SetAccumulatedCostText(string text)
        {
            if (_accumulatedCostText != null)
            {
                _accumulatedCostText.SetText(text);
            }
        }
        /// <summary>
        /// 요구 재료 슬롯 갱신 (슬롯 수를 초과하는 항목은 무시하고 남는 슬롯은 비활성화)
        /// </summary>
        public void SetMaterials(ForgeMaterialDisplayData[] materials, int count)
        {
            if (_materialSlots == null || _materialSlots.Length == 0) return;

            int slotCount = _materialSlots.Length;
            int validCount = materials != null && count > 0 ? count : 0;
            if (validCount > slotCount)
            {
                Debug.LogWarning($"[ForgeView] 요구 재료({validCount}종)가 슬롯 수({slotCount}개)를 초과했습니다.");
                validCount = slotCount;
            }

            for (int i = 0; i < slotCount; i++)
            {
                var slot = _materialSlots[i];
                if (i < validCount)
                {
                    if (slot.Root != null) slot.Root.SetActive(true);
                    if (slot.IconImage != null) slot.IconImage.sprite = materials[i].Icon;
                    if (slot.AmountText != null)
                    {
                        slot.AmountText.SetTextFormat(
                            materials[i].IsFulfilled ? "{0:N0}" : "<color=red>{0:N0}({1:N0})</color>",
                            materials[i].RequiredCount, materials[i].OwnedCount);
                    }
                }
                else
                {
                    if (slot.Root != null) slot.Root.SetActive(false);
                }
            }
        }
        public void SetEnhanceChanceText(string text)
        {
            _enhanceChanceText.SetText(text);
        }
        private ulong _currentQuickSellPrice;
        private CancellationTokenSource _priceCts;

        private void OnDestroy()
        {
            _priceCts?.Cancel();
            _priceCts?.Dispose();
        }

        public async UniTaskVoid SetQuickSellPriceAsync(ulong targetPrice)
        {
            _priceCts?.Cancel();
            _priceCts?.Dispose();
            _priceCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var token = _priceCts.Token;

            double startPrice = _currentQuickSellPrice;
            double endPrice = targetPrice;
            const float duration = 0.5f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (token.IsCancellationRequested) return;

                elapsed += Time.deltaTime;
                double t = Mathf.Clamp01(elapsed / duration);

                _currentQuickSellPrice = (ulong)(startPrice + (endPrice - startPrice) * t);
                _quickSellPriceText.SetText(CurrencyFormatHelper.FormatGoldWithIcon(_currentQuickSellPrice, CurrencyFormatHelper.COMPACT_COIN_ICON_PREFIX));

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            _currentQuickSellPrice = targetPrice;
            _quickSellPriceText.SetText(CurrencyFormatHelper.FormatGoldWithIcon(_currentQuickSellPrice, CurrencyFormatHelper.COMPACT_COIN_ICON_PREFIX));
        }
    }
}