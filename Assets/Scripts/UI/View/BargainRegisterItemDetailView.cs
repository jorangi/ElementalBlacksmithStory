using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class BargainRegisterItemDetailView : MonoBehaviour
    {
        private const float ANIM_DURATION = 0.2f;

        [SerializeField] private Image _bottomSeparator;
        [SerializeField] private Image _iconSeparator;
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TMP_InputField _amountInput;
        [SerializeField] private TextMeshProUGUI _itemName;
        [SerializeField] private TextMeshProUGUI _itemDesc;
        [SerializeField] private TextMeshProUGUI _registerAmountTitle;
        [SerializeField] private Button _maxButton;
        [SerializeField] private TextMeshProUGUI _maxAmountTitle;
        [SerializeField] private Button _decreaseButton;
        [SerializeField] private Button _increaseButton;
        [SerializeField] private TextMeshProUGUI _emptyText;

        private CancellationTokenSource _cts;
        private MotionHandle motionHandle;
        private bool _hasData;

        private void Awake()
        {
            EnsureButtonSounds();
            EnsureHoldButtons();
            if (!_hasData)
            {
                SetEmptyState(true);
            }
        }
        private void EnsureButtonSounds()
        {
            EnsureButtonSound(_increaseButton, false);
            EnsureButtonSound(_decreaseButton, false);
        }
        private void EnsureButtonSound(Button btn, bool autoBind)
        {
            if (btn != null && !btn.TryGetComponent<UIButtonSound>(out var sound))
            {
                sound = btn.gameObject.AddComponent<UIButtonSound>();
                sound.SetAutoBindOnClick(autoBind);
            }
        }
        public void SetEmptyState(bool isEmpty)
        {
            _hasData = !isEmpty;
            bool isActive = !isEmpty;

            if (_bottomSeparator != null) _bottomSeparator.gameObject.SetActive(isActive);
            if (_iconSeparator != null) _iconSeparator.gameObject.SetActive(isActive);
            if (_itemIcon != null) _itemIcon.gameObject.SetActive(isActive);
            if (_amountInput != null) _amountInput.gameObject.SetActive(isActive);
            if (_itemName != null) _itemName.gameObject.SetActive(isActive);
            if (_itemDesc != null) _itemDesc.gameObject.SetActive(isActive);
            if (_registerAmountTitle != null) _registerAmountTitle.gameObject.SetActive(isActive);
            if (_maxButton != null) _maxButton.gameObject.SetActive(isActive);
            if (_maxAmountTitle != null) _maxAmountTitle.gameObject.SetActive(isActive);
            if (_decreaseButton != null) _decreaseButton.gameObject.SetActive(isActive);
            if (_increaseButton != null) _increaseButton.gameObject.SetActive(isActive);

            if (_emptyText != null)
            {
                if (isEmpty)
                {
                    _emptyText.SetText("아이템을 눌러서 선택하세요");
                }
                _emptyText.gameObject.SetActive(isEmpty);
            }
        }
        public void SetData(string itemName, Sprite sprite)
        {
            SetEmptyState(false);
            SetItemName(itemName);
            SetIcon(sprite);
        }
        public void SetItemName(string itemName)
        {
            _itemName.SetText(itemName);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_itemName.rectTransform);
        }
        public void SetIcon(Sprite sprite)
        {
            _itemIcon.sprite = sprite;
        }
        public void SetRegisterAmount(uint amount = 1)
        {
            _amountInput.SetTextWithoutNotify(ZString.Format("{0:N0}", amount));
        }
        private HoldRepeatButton _increaseHoldButton;
        private HoldRepeatButton _decreaseHoldButton;
        private void EnsureHoldButtons()
        {
            EnsureButtonSounds();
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
        public Observable<uint> OnAmountChangedAsObservable()
        {
            if (_amountInput == null)
            {
                return Observable.Empty<uint>();
            }
            return _amountInput.onValueChanged.AsObservable().Select(text =>
            {
                if (string.IsNullOrEmpty(text)) return 0u;
                string cleanText = text.Replace(",", "");
                return uint.TryParse(cleanText, out uint amount) ? amount : 0u;
            });
        }
        public Observable<Unit> OnIncreaseButtonAsObservable()
        {
            if (_increaseButton == null)
            {
                Debug.LogError("[BargainRegisterItemDetailView] _increaseButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            EnsureHoldButtons();
            return _increaseHoldButton != null ? _increaseHoldButton.OnTickAsObservable() : _increaseButton.OnClickAsObservable();
        }
        public Observable<Unit> OnDecreaseButtonAsObservable()
        {
            if (_decreaseButton == null)
            {
                Debug.LogError("[BargainRegisterItemDetailView] _decreaseButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            EnsureHoldButtons();
            return _decreaseHoldButton != null ? _decreaseHoldButton.OnTickAsObservable() : _decreaseButton.OnClickAsObservable();
        }
    }
}