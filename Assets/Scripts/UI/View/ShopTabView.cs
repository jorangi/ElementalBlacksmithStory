using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 상점 구매/판매 탭 전환 제어 View
    /// </summary>
    public class ShopTabView : MonoBehaviour
    {
        private const float INDICATOR_ANIM_DURATION = 0.1f;

        [SerializeField] private Button _buyTabButton;
        [SerializeField] private Button _sellTabButton;
        [SerializeField] private RectTransform _indicator;

        private RectTransform _buyTabRect;
        private RectTransform _sellTabRect;
        private RectTransform _indicatorParent;
        private MotionHandle _indicatorMotionHandle;
        private bool _isIndicatorInitialized;

        public Observable<Unit> OnClickBuyTabAsObservable()
        {
            if (_buyTabButton == null) return Observable.Empty<Unit>();
            return _buyTabButton.OnClickAsObservable();
        }

        public Observable<Unit> OnClickSellTabAsObservable()
        {
            if (_sellTabButton == null) return Observable.Empty<Unit>();
            return _sellTabButton.OnClickAsObservable();
        }

        /// <summary>
        /// 탭 선택 비주얼 갱신 (선택된 탭 버튼 interactable/indicator 반영)
        /// </summary>
        public void SetTabVisual(bool isSellMode)
        {
            if (_buyTabButton != null)
            {
                _buyTabButton.interactable = isSellMode;
            }

            if (_sellTabButton != null)
            {
                _sellTabButton.interactable = !isSellMode;
            }

            if (!isSellMode)
            {
                // _buyTabButton.image.color = new Color(1.0f, 0.7451f, 0.5922f, 1f);
                // _sellTabButton.image.color = Color.white;
            }
            else
            {
                // _buyTabButton.image.color = Color.white;
                // _sellTabButton.image.color = new Color(1.0f, 0.7451f, 0.5922f, 1f);
            }

            MoveIndicator(isSellMode);
        }

        private void EnsureCachedRects()
        {
            if (_buyTabRect == null && _buyTabButton != null)
            {
                _buyTabRect = _buyTabButton.transform as RectTransform;
            }

            if (_sellTabRect == null && _sellTabButton != null)
            {
                _sellTabRect = _sellTabButton.transform as RectTransform;
            }

            if (_indicatorParent == null && _indicator != null)
            {
                _indicatorParent = _indicator.parent as RectTransform;
            }
        }

        private void MoveIndicator(bool isSellMode)
        {
            if (_indicator == null) return;

            EnsureCachedRects();
            RectTransform targetRect = isSellMode ? _sellTabRect : _buyTabRect;
            if (targetRect == null || _indicatorParent == null) return;

            if (targetRect.parent is RectTransform layoutParent)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(layoutParent);
            }

            Vector3 targetWorldCenter = targetRect.TransformPoint(targetRect.rect.center);
            Vector3 localPos = _indicatorParent.InverseTransformPoint(targetWorldCenter);
            Vector3 to = new Vector3(localPos.x, _indicator.localPosition.y, _indicator.localPosition.z);

            if (_indicatorMotionHandle.IsPlaying())
            {
                _indicatorMotionHandle.Cancel();
            }

            if (!_isIndicatorInitialized || !gameObject.activeInHierarchy)
            {
                _indicator.localPosition = to;
                _isIndicatorInitialized = true;
                return;
            }

            _indicatorMotionHandle = LMotion.Create(_indicator.localPosition, to, INDICATOR_ANIM_DURATION)
                .WithEase(Ease.OutQuint)
                .BindToLocalPosition(_indicator)
                .AddTo(gameObject);
        }
    }
}
