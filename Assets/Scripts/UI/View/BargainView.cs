using System;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class BargainView : MonoBehaviour
    {
        private const float ANIM_DURATION = 0.2f;
        /// <summary>
        /// 말풍선 패널
        /// </summary>
        [SerializeField] RectTransform Bubble;
        /// <summary>
        /// 말풍선 텍스트
        /// </summary>
        [SerializeField] TextMeshProUGUI bubbleText;
        [SerializeField] TextMeshProUGUI npcName;
        private CancellationTokenSource _cts;
        private MotionHandle motionHandle;
        private Action _onHideComplete;
        /// <summary>
        /// 상대 제시 금액보다 낮은 금액을 제시할 때 경고성 색상
        /// </summary>
        [SerializeField] private Color _badColor;
        [SerializeField] private Button _offerButton;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private TextMeshProUGUI _offerText;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Image _npcImage;
        [SerializeField] private Image _itemImage;
        [SerializeField] private TMP_InputField _offerPrice;
        [SerializeField] private TextMeshProUGUI _itemName;
        [SerializeField] private TextMeshProUGUI _itemAmount;
        [SerializeField] private TextMeshProUGUI _recentPrice;
        [SerializeField] private TextMeshProUGUI _pricePerAmount;
        [SerializeField] private Button _increaseButton;
        [SerializeField] private Button _decreaseButton;
        [SerializeField] private TextMeshProUGUI _increasePriceText;
        [SerializeField] private TextMeshProUGUI _decreasePriceText;
        [SerializeField] private WeaponBadgeDisplay _weaponBadge = new();
        [SerializeField] private RectTransform _bargainUI;
        public bool _canBargain;

        private void Awake()
        {
            _onHideComplete = () =>
            {
                _bargainUI.gameObject.SetActive(false);
                _npcImage.gameObject.SetActive(false);
                SetInteract(true);
                SetBubbleActive(false);
            };
            EnsureHoldButtons();
            EnsureButtonSounds();
        }
        /// <summary>
        /// 버튼에 UI버튼 사운드 추가
        /// </summary>
        private void EnsureButtonSounds()
        {
            EnsureButtonSound(_increaseButton, false);
            EnsureButtonSound(_decreaseButton, false);
            EnsureButtonSound(_offerButton, true);
            EnsureButtonSound(_cancelButton, true);
        }
        /// <summary>
        /// 버튼에 사운드 추가
        /// </summary>
        /// <param name="btn">버튼</param>
        /// <param name="autoBind">클릭 시 자동 바인딩</param>
        private void EnsureButtonSound(Button btn, bool autoBind)
        {
            if (btn != null && !btn.TryGetComponent<UIButtonSound>(out var sound))
            {
                sound = btn.gameObject.AddComponent<UIButtonSound>();
                sound.SetAutoBindOnClick(autoBind);
            }
        }
        public Observable<Unit> OnOfferButtonAsObservable()
        {
            if (_offerButton == null)
            {
                Debug.LogError("_offerButton is null");
                return Observable.Empty<Unit>();
            }
            return _offerButton.OnClickAsObservable();
        }
        public Observable<Unit> OnCancelButtonAsObservable()
        {
            if (_cancelButton == null)
            {
                Debug.LogError("_cancelBargainButton is null");
                return Observable.Empty<Unit>();
            }
            return _cancelButton.OnClickAsObservable();
        }
        public Observable<Unit> OnConfirmButtonAsObservable()
        {
            if (_confirmButton == null)
            {
                Debug.LogError("[BargainView] _confirmButton is null");
                return Observable.Empty<Unit>();
            }
            return _confirmButton.OnClickAsObservable();
        }
        public Observable<Unit> OnIncreaseButtonAsObservable()
        {
            if (_increaseButton == null)
            {
                Debug.LogError("_increaseButton is null");
                return Observable.Empty<Unit>();
            }
            EnsureHoldButtons();
            return _increaseHoldButton != null ? _increaseHoldButton.OnTickAsObservable() : _increaseButton.OnClickAsObservable();
        }
        public Observable<Unit> OnDecreaseButtonAsObservable()
        {
            if (_decreaseButton == null)
            {
                Debug.LogError("_decreaseButton is null");
                return Observable.Empty<Unit>();
            }
            EnsureHoldButtons();
            return _decreaseHoldButton != null ? _decreaseHoldButton.OnTickAsObservable() : _decreaseButton.OnClickAsObservable();
        }
        public void SetItem(string itemName, Sprite itemImage, uint? amount = null)
        {
            _itemName.SetText(itemName);
            _itemImage.sprite = itemImage;
            if (amount.HasValue)
            {
                _itemAmount.gameObject.SetActive(true);
                _itemAmount.SetTextFormat("x{0}", amount.Value);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_itemAmount.rectTransform);
            }
            else
            {
                _itemAmount.gameObject.SetActive(false);
            }
            SetInteract(true);
        }
        public void HideWeaponBadge() => _weaponBadge.Hide();

        public void SetWeaponBadge(ElementType elementType, Sprite[] runeSprites, int activeSlotCount)
        {
            _weaponBadge.SetElement(elementType);
            _weaponBadge.SetRunes(runeSprites, activeSlotCount);
        }
        public void SetRecentPrice(ulong latestPrice, uint amount = 1)
        {
            if (latestPrice == 0UL)
            {
                _recentPrice.SetText("최근 판매: 기록 없음");
                return;
            }
            _recentPrice.SetTextFormat("최근 판매(x{0}): {1}", amount, CurrencyFormatHelper.FormatGold(latestPrice));
        }
        /// <summary>
        /// 가격 조절 버튼 옆에 한 번 눌렀을 때의 증감 금액 표시
        /// </summary>
        public void SetPriceStep(ulong step)
        {
            string formattedStep = CurrencyFormatHelper.FormatGold(step);
            if (_decreasePriceText != null) _decreasePriceText.SetTextFormat("-{0}", formattedStep);
            if (_increasePriceText != null) _increasePriceText.SetTextFormat("+{0}", formattedStep);
        }
        public void SetOfferPrice(ulong price, bool isLower, uint amount = 1)
        {
            _offerPrice.SetTextWithoutNotify(ZString.Format("{0:N0}G", price));
            _pricePerAmount.SetTextFormat("개당: {0}", CurrencyFormatHelper.FormatGold(amount > 0 ? price / amount : price));
            _offerPrice.textComponent.color = isLower ? _badColor : Color.white;
        }
        /// <summary>
        /// 현재 흥정 가능 상태인지
        /// </summary>
        /// <param name="canBargain"></param>
        public void SetInteract(bool canBargain)
        {
            _canBargain = canBargain;
            _confirmButton.gameObject.SetActive(!canBargain);
            _cancelButton.gameObject.SetActive(canBargain);
            _offerButton.gameObject.SetActive(canBargain);
        }
        public Observable<ulong> OnChangedOfferPriceAsObservable()
        {
            if (_offerPrice == null)
            {
                Debug.LogError("_offerPrice is null");
                return Observable.Empty<ulong>();
            }
            return _offerPrice.onValueChanged.AsObservable().Select(text =>
            {
                if (string.IsNullOrWhiteSpace(text)) return 0UL;
                string cleanText = text.Replace(",", "");
                return ulong.TryParse(cleanText, out ulong amount) ? amount : 0UL;
            });
        }

        public void SetDialogue(string text)
        {
            if (bubbleText != null)
            {
                bubbleText.SetText(text);
                LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleText.rectTransform);
                TypingText(text).Forget();
            }
        }
        private async UniTask TypingText(string text, CancellationToken ct = default)
        {
            if (bubbleText == null) return;
            _cts?.Cancel();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct, destroyCancellationToken);
            for (int i = 0; i < text.Length; i++)
            {
                bubbleText.maxVisibleCharacters = i;

                bool isCanceled = await
                    UniTask.Delay(TimeSpan.FromMilliseconds(10), cancellationToken: _cts.Token)
                    .SuppressCancellationThrow();

                if (isCanceled) break;
            }
            bubbleText.maxVisibleCharacters = text.Length;
        }
        public void SetNPCName(string name)
        {
            if (npcName != null)
            {
                npcName.SetText(name);
                LayoutRebuilder.ForceRebuildLayoutImmediate(npcName.rectTransform);
            }
        }

        private void SetBubbleActive(bool active)
        {
            if (Bubble != null) Bubble.gameObject.SetActive(active);
        }

        public void Show()
        {
            if (motionHandle.IsActive())
            {
                motionHandle.Cancel();
            }
            SetInteract(true);
            _bargainUI.gameObject.SetActive(true);
            _npcImage.gameObject.SetActive(true);
            SetBubbleActive(true);
            motionHandle = LSequence.Create()
                                            .Join(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                                            .WithEase(Ease.InOutBack)
                                                            .BindToLocalScale(_bargainUI))
                                            .Join(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                                                            .WithEase(Ease.InOutBack)
                                                            .BindToLocalScale(_npcImage.rectTransform)).Run().AddTo(gameObject);
        }
        public void Hide()
        {
            if (motionHandle.IsActive())
            {
                motionHandle.Cancel();
            }
            motionHandle = LSequence.Create()
                                            .Join(LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                                            .WithEase(Ease.InOutBack)
                                                            .WithOnComplete(_onHideComplete)
                                                            .BindToLocalScale(_bargainUI))
                                            .Join(LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                                                            .WithOnComplete(_onHideComplete)
                                                            .WithEase(Ease.InOutBack)
                                                            .BindToLocalScale(_npcImage.rectTransform)).Run().AddTo(gameObject);
        }


        private HoldRepeatButton _increaseHoldButton;
        private HoldRepeatButton _decreaseHoldButton;
        /// <summary>
        /// 버튼에 홀드 반복 버튼 추가
        /// </summary>
        private void EnsureHoldButtons()
        {
            if (_increaseButton != null && _increaseHoldButton == null)
            {
                if (!_increaseButton.TryGetComponent<HoldRepeatButton>(out _increaseHoldButton))
                {
                    _increaseHoldButton = _increaseButton.gameObject.AddComponent<HoldRepeatButton>();
                }
            }

            if (_decreaseButton != null && _decreaseHoldButton == null)
            {
                if (!_decreaseButton.TryGetComponent<HoldRepeatButton>(out _decreaseHoldButton))
                {
                    _decreaseHoldButton = _decreaseButton.gameObject.AddComponent<HoldRepeatButton>();
                }
            }
        }
    }
}