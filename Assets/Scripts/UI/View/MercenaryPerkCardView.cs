using Alchemy.Inspector;
using ElementalBlacksmithStory.Data;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkCardView : MonoBehaviour
    {
        private const float EDGE_ANGLE = 90f;

        [BoxGroup("기본 요소"), LabelText("카드 Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("기본 요소"), LabelText("뒤집기 버튼"), SerializeField]
        private Button _flipButton;

        [BoxGroup("앞면"), LabelText("앞면 루트"), SerializeField]
        private GameObject _frontRoot;
        [BoxGroup("앞면"), LabelText("특성 뒷 배경"), SerializeField]
        private Image _backgroundImage;
        [BoxGroup("앞면"), LabelText("뒷 배경 빛"), SerializeField]
        private Image _glowImage;
        [BoxGroup("앞면"), LabelText("특성 뒤 장식"), SerializeField]
        private Image _backDecorationImage;
        [BoxGroup("앞면"), LabelText("캐릭터 이미지"), SerializeField]
        private SpriteFocusGraphic _characterImage;
        [BoxGroup("앞면"), LabelText("특성 앞 장식"), SerializeField]
        private Image _foregroundDecorationImage;
        [BoxGroup("앞면"), LabelText("모서리 덮개"), SerializeField]
        private Image _cornerCoverImage;
        [BoxGroup("앞면"), LabelText("테두리"), SerializeField]
        private Image _frameImage;
        [BoxGroup("앞면"), LabelText("특성명"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("앞면"), LabelText("어둡게 덮기"), SerializeField]
        private Image _dimImage;
        [BoxGroup("앞면"), LabelText("배경에 섞을 특성 색 비율"), Range(0f, 1f), SerializeField]
        private float _backgroundTint = 0.25f;

        [BoxGroup("뒷면"), LabelText("뒷면 루트"), SerializeField]
        private GameObject _backRoot;
        [BoxGroup("뒷면"), LabelText("뒷면 배경"), SerializeField]
        private Image _backBackgroundImage;
        [BoxGroup("뒷면"), LabelText("뒷면 모서리 덮개"), SerializeField]
        private Image _backCornerCoverImage;
        [BoxGroup("뒷면"), LabelText("뒷면 테두리"), SerializeField]
        private Image _backFrameImage;
        [BoxGroup("뒷면"), LabelText("뒷면 특성명"), SerializeField]
        private TextMeshProUGUI _backNameText;
        [BoxGroup("뒷면"), LabelText("특성 상세 설명"), SerializeField]
        private TextMeshProUGUI _descriptionText;
        [BoxGroup("뒷면"), LabelText("뒷면 어둡게 덮기"), SerializeField]
        private Image _backDimImage;

        [BoxGroup("애니메이션"), LabelText("뒤집기 시간"), SerializeField]
        private float _flipDuration = 0.25f;
        [BoxGroup("애니메이션"), LabelText("뒤집기 확대 폭"), SerializeField]
        private float _flipScalePunch = 0.05f;

        private MotionHandle _flipMotionHandle;
        private Transform _frontTransform;
        private Transform _backTransform;
        private float _flipProgress;
        private float _tilt;
        private readonly ReactiveProperty<bool> _isFlipped = new(false);
        private bool _isShowingBack;

        public bool IsFlipped => _isFlipped.Value;
        public ReadOnlyReactiveProperty<bool> IsFlippedAsObservable => _isFlipped;
        /// <summary>
        /// 뒤집기가 끝나 뒷면이 다 보이는지 여부
        /// </summary>
        public bool IsBackRevealed => _isFlipped.Value && !_flipMotionHandle.IsActive();
        public RectTransform Rect => _rect;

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

            _isFlipped.AddTo(this);
            ApplyFlipProgress(0f, true);
        }

        /// <summary>
        /// 특성 내용과 색을 앞뒷면에 표시
        /// </summary>
        /// <param name="perk">표시할 특성</param>
        /// <param name="panelColor">카드가 놓인 화면의 배경색 (둥근 모서리 바깥과 어둡게 덮는 색에 사용)</param>
        public void SetPerk(SO_PerkData perk, Color panelColor)
        {
            Color accent = perk.AccentColor;
            Color backgroundColor = Color.Lerp(panelColor, accent, _backgroundTint);
            _backgroundImage.color = backgroundColor;
            _backBackgroundImage.color = backgroundColor;
            SetTint(_glowImage, accent);
            SetTint(_frameImage, accent);
            SetTint(_backFrameImage, accent);
            _cornerCoverImage.color = panelColor;
            _backCornerCoverImage.color = panelColor;
            SetTint(_dimImage, panelColor);
            SetTint(_backDimImage, panelColor);
            SetDecoration(_backDecorationImage, perk.BackDecoration, accent);
            SetDecoration(_foregroundDecorationImage, perk.FrontDecoration, accent);

            _nameText.SetText(perk.PerkName);
            _backNameText.SetText(perk.PerkName);
            _descriptionText.SetText(perk.Description);
        }

        /// <summary>
        /// 용병 그림 표시. 그림이 아직 없으면 숨김
        /// </summary>
        public void SetCharacter(Sprite sprite, in SpriteFocus focus)
        {
            _characterImage.enabled = sprite != null;
            if (sprite != null)
            {
                _characterImage.SetSprite(sprite, focus);
            }
        }

        /// <summary>
        /// 카드의 배치 적용
        /// </summary>
        /// <param name="position">컨테이너 중심에서의 위치</param>
        /// <param name="scale">크기</param>
        /// <param name="dim">어두운 정도</param>
        /// <param name="tilt">세로축 기울기(도). 양수면 오른쪽 모서리가 앞으로 나옴</param>
        public void SetPlacement(Vector2 position, float scale, float dim, float tilt)
        {
            _rect.anchoredPosition = position;
            _rect.localScale = new Vector3(scale, scale, 1f);
            _tilt = tilt;
            ApplyRotation();

            SetAlpha(_dimImage, dim);
            SetAlpha(_backDimImage, dim);
        }

        // 기울기에서 시작해 옆면을 거쳐 다시 기울기로 돌아오므로, 기울어진 채 뒤집혀도 면이 바뀌는 순간이 보이지 않음
        private void ApplyRotation()
        {
            float angle = _isShowingBack
                ? Mathf.Lerp(-EDGE_ANGLE, _tilt, _flipProgress * 2f - 1f)
                : Mathf.Lerp(_tilt, EDGE_ANGLE, _flipProgress * 2f);
            _rect.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        private static void SetAlpha(Image image, float alpha)
        {
            Color color = image.color;
            color.a = alpha;
            image.color = color;
        }

        private static void SetDecoration(Image image, Sprite sprite, Color accent)
        {
            image.enabled = sprite != null;
            if (sprite == null) return;
            image.sprite = sprite;
            SetTint(image, accent);
        }

        // 투명도는 프리팹에서 정한 값을 유지
        private static void SetTint(Image image, Color tint)
        {
            tint.a = image.color.a;
            image.color = tint;
        }

        private void OnDisable()
        {
            if (_flipMotionHandle.IsActive())
            {
                _flipMotionHandle.Cancel();
            }

            ApplyFlipProgress(_isFlipped.Value ? 1f : 0f, false);
        }

        public void Flip()
        {
            SetFlipped(!_isFlipped.Value);
        }

        public void SetFlipped(bool isFlipped, bool immediate = false)
        {
            _isFlipped.Value = isFlipped;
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

            ApplyRotation();

            Transform activeFace = showBack ? _backTransform : _frontTransform;
            if (activeFace != null)
            {
                float scale = 1f + Mathf.Sin(_flipProgress * Mathf.PI) * _flipScalePunch;
                activeFace.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
