using Alchemy.Inspector;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkCardView : MonoBehaviour
    {
        [BoxGroup("기본 요소"), LabelText("카드 Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("기본 요소"), LabelText("뒤집기 버튼"), SerializeField]
        private Button _flipButton;

        [BoxGroup("앞면"), LabelText("앞면 루트"), SerializeField]
        private GameObject _frontRoot;
        [BoxGroup("앞면"), LabelText("특성 뒷 배경"), SerializeField]
        private Image _backgroundImage;
        [BoxGroup("앞면"), LabelText("캐릭터 이미지"), SerializeField]
        private Image _characterImage;
        [BoxGroup("앞면"), LabelText("특성 앞 장식"), SerializeField]
        private Image _foregroundDecorationImage;
        [BoxGroup("앞면"), LabelText("특성명"), SerializeField]
        private TextMeshProUGUI _nameText;

        [BoxGroup("뒷면"), LabelText("뒷면 루트"), SerializeField]
        private GameObject _backRoot;
        [BoxGroup("뒷면"), LabelText("뒷면 배경"), SerializeField]
        private Image _backBackgroundImage;
        [BoxGroup("뒷면"), LabelText("뒷면 특성명"), SerializeField]
        private TextMeshProUGUI _backNameText;
        [BoxGroup("뒷면"), LabelText("특성 상세 설명"), SerializeField]
        private TextMeshProUGUI _descriptionText;

        [BoxGroup("애니메이션"), LabelText("뒤집기 시간"), SerializeField]
        private float _flipDuration = 0.25f;
        [BoxGroup("애니메이션"), LabelText("뒤집기 확대 폭"), SerializeField]
        private float _flipScalePunch = 0.05f;

        private MotionHandle _flipMotionHandle;
        private Transform _frontTransform;
        private Transform _backTransform;
        private float _flipProgress;
        private bool _isFlipped;
        private bool _isShowingBack;

        public bool IsFlipped => _isFlipped;

        private void Awake()
        {
            if (_rect == null)
            {
                _rect = transform as RectTransform;
            }

            if (_frontRoot != null)
            {
                _frontTransform = _frontRoot.transform;
            }

            if (_backRoot != null)
            {
                _backTransform = _backRoot.transform;
            }

            if (_flipButton != null)
            {
                _flipButton.OnClickAsObservable()
                    .Subscribe(this, static (_, self) => self.Flip())
                    .AddTo(this);
            }

            _isFlipped = false;
            ApplyFlipProgress(0f, true);
        }

        private void OnDisable()
        {
            if (_flipMotionHandle.IsActive())
            {
                _flipMotionHandle.Cancel();
            }

            ApplyFlipProgress(_isFlipped ? 1f : 0f, false);
        }

        public void Flip()
        {
            SetFlipped(!_isFlipped);
        }

        public void SetFlipped(bool isFlipped, bool immediate = false)
        {
            _isFlipped = isFlipped;
            float target = isFlipped ? 1f : 0f;

            if (_flipMotionHandle.IsActive())
            {
                _flipMotionHandle.Cancel();
            }

            if (immediate || !gameObject.activeInHierarchy || _flipDuration <= 0f)
            {
                ApplyFlipProgress(target, false);
                return;
            }

            float remaining = Mathf.Abs(target - _flipProgress);
            if (remaining <= 0.001f)
            {
                ApplyFlipProgress(target, false);
                return;
            }

            float duration = _flipDuration * remaining;
            _flipMotionHandle = LMotion.Create(_flipProgress, target, duration)
                .WithEase(Ease.InOutCubic)
                .Bind(this, static (progress, self) => self.ApplyFlipProgress(progress, false))
                .AddTo(this);
        }

        public void SetFlippable(bool flippable)
        {
            if (_flipButton != null)
            {
                _flipButton.interactable = flippable;
            }
        }

        private void ApplyFlipProgress(float progress, bool forceVisibility)
        {
            _flipProgress = Mathf.Clamp01(progress);
            bool showBack = _flipProgress >= 0.5f;

            if (forceVisibility || _isShowingBack != showBack)
            {
                _isShowingBack = showBack;
                if (_frontRoot != null)
                {
                    _frontRoot.SetActive(!showBack);
                }
                if (_backRoot != null)
                {
                    _backRoot.SetActive(showBack);
                }

                Transform inactiveFace = showBack ? _frontTransform : _backTransform;
                if (inactiveFace != null)
                {
                    inactiveFace.localScale = Vector3.one;
                }
            }

            float angleY = showBack ? (_flipProgress - 1f) * 180f : _flipProgress * 180f;
            if (_rect != null)
            {
                Vector3 euler = _rect.localEulerAngles;
                euler.y = angleY;
                _rect.localEulerAngles = euler;
            }

            Transform activeFace = showBack ? _backTransform : _frontTransform;
            if (activeFace != null)
            {
                float scale = 1f + Mathf.Sin(_flipProgress * Mathf.PI) * _flipScalePunch;
                activeFace.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
