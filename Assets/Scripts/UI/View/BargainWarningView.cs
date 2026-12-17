using System;
using ElementalBlacksmithStory.Core;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class BargainWarningView : MonoBehaviour
    {
        private const float ANIM_DURATION = 0.2f;

        [SerializeField] private RectTransform _warningUI;
        [SerializeField] private Image _warningPanel;
        [SerializeField] private Color _panelColor;
        [SerializeField] private Button _acceptButton;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private TextMeshProUGUI _opponentText;
        [SerializeField] private TextMeshProUGUI _mineText;

        private MotionHandle _motionHandle;
        private Action _onHideComplete;

        private void Awake()
        {
            _onHideComplete = () =>
            {
                if (_warningUI != null)
                {
                    _warningUI.gameObject.SetActive(false);
                }
            };
            EnsureButtonSound(_acceptButton, true);
            EnsureButtonSound(_cancelButton, true);
        }

        private void EnsureButtonSound(Button btn, bool autoBind)
        {
            if (btn != null && !btn.TryGetComponent<UIButtonSound>(out var sound))
            {
                sound = btn.gameObject.AddComponent<UIButtonSound>();
                sound.SetAutoBindOnClick(autoBind);
            }
        }

        public Observable<Unit> OnAcceptButtonAsObservable()
        {
            if (_acceptButton == null)
            {
                Debug.LogWarning("[BargainWarningView] _acceptButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            return _acceptButton.OnClickAsObservable();
        }

        public Observable<Unit> OnCancelButtonAsObservable()
        {
            if (_cancelButton == null)
            {
                Debug.LogWarning("[BargainWarningView] _cancelButton이 존재하지 않습니다.");
                return Observable.Empty<Unit>();
            }
            return _cancelButton.OnClickAsObservable();
        }

        public void SetPrices(ulong opponentPrice, ulong minePrice)
        {
            if (_opponentText != null)
            {
                _opponentText.SetText(CurrencyFormatHelper.FormatGold(opponentPrice));
            }
            if (_mineText != null)
            {
                _mineText.SetText(CurrencyFormatHelper.FormatGold(minePrice));
            }
        }

        public void Show()
        {
            if (_motionHandle.IsActive())
            {
                _motionHandle.Cancel();
            }

            if (_warningUI != null)
            {
                _warningUI.gameObject.SetActive(true);
            }

            if (_warningPanel != null && _warningUI != null)
            {
                _motionHandle = LSequence.Create()
                    .Append(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                        .WithEase(Ease.InOutBack)
                        .BindToLocalScale(_warningUI))
                    .Append(LMotion.Create(Color.clear, _panelColor, ANIM_DURATION)
                        .WithEase(Ease.InOutBack)
                        .BindToColor(_warningPanel))
                    .Run()
                    .AddTo(gameObject);
            }
            else if (_warningUI != null)
            {
                _motionHandle = LMotion.Create(Vector3.zero, Vector3.one, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .BindToLocalScale(_warningUI)
                    .AddTo(gameObject);
            }
        }

        public void Hide()
        {
            if (_motionHandle.IsActive())
            {
                _motionHandle.Cancel();
            }

            if (_warningPanel != null && _warningUI != null)
            {
                _motionHandle = LSequence.Create()
                    .Append(LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                        .WithEase(Ease.InOutBack)
                        .BindToLocalScale(_warningUI))
                    .Append(LMotion.Create(_panelColor, Color.clear, ANIM_DURATION)
                        .WithEase(Ease.InOutBack)
                        .WithOnComplete(_onHideComplete)
                        .BindToColor(_warningPanel))
                    .Run()
                    .AddTo(gameObject);
            }
            else if (_warningUI != null)
            {
                _motionHandle = LMotion.Create(Vector3.one, Vector3.zero, ANIM_DURATION)
                    .WithEase(Ease.InOutBack)
                    .WithOnComplete(_onHideComplete)
                    .BindToLocalScale(_warningUI)
                    .AddTo(gameObject);
            }
        }
    }
}
