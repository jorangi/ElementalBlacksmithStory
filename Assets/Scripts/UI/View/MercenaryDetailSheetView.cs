using Alchemy.Inspector;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryDetailSheetView : MonoBehaviour
    {
        [BoxGroup("패널, 버튼"), LabelText("시트 Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("패널, 버튼"), LabelText("스크롤 Rect"), SerializeField]
        private RectTransform _scrollRectTransform;
        [BoxGroup("패널, 버튼"), LabelText("핸들"), SerializeField]
        private DraggableHandle _handle;
        [BoxGroup("패널, 버튼"), LabelText("숨김 좌표"), SerializeField]
        private float _hiddenY;
        [BoxGroup("패널, 버튼"), LabelText("표시 좌표"), SerializeField]
        private float _shownY;
        [BoxGroup("패널, 버튼"), LabelText("기준 좌표"), SerializeField]
        private float _standardY;
        [BoxGroup("패널, 버튼"), LabelText("시트를 따라가는 요소"), SerializeField]
        private SheetFollowMotion _followMotion;

        [BoxGroup("탭, 인디케이터"), LabelText("탭 버튼 목록"), SerializeField]
        private Button[] _tabButtons;
        [BoxGroup("탭, 인디케이터"), LabelText("탭 내용 목록 (버튼과 같은 순서)"), SerializeField]
        private GameObject[] _tabContents;
        [BoxGroup("탭, 인디케이터"), LabelText("인디케이터"), SerializeField]
        private RectTransform _indicator;
        [BoxGroup("탭, 인디케이터"), LabelText("활성화 색상"), SerializeField]
        private Color _enableColor;
        [BoxGroup("탭, 인디케이터"), LabelText("비활성화 색상"), SerializeField]
        private Color _disableColor;

        private const float MIN_DURATION = 0.08f;
        private const float MAX_DURATION = 0.25f;
        private const float INDICATOR_ANIM_DURATION = 0.1f;

        private readonly Subject<int> _onTabClick = new();
        public Observable<int> OnTabClickAsObservable => _onTabClick;

        private MotionHandle _snapHandle;
        private MotionHandle _indicatorMotionHandle;
        private RectTransform[] _tabRects;
        private TextMeshProUGUI[] _tabLabels;
        private RectTransform _indicatorParent;
        private bool _hasLayoutParent;
        private bool _isIndicatorInitialized;
        private float _fullScrollHeight;

        private void Awake()
        {
            if (_scrollRectTransform != null)
            {
                _fullScrollHeight = _scrollRectTransform.sizeDelta.y;
                UpdateScrollHeight(_rect.anchoredPosition.y);
            }

            if (_followMotion != null)
            {
                _followMotion.Initialize(_rect, _hiddenY, _shownY);
            }

            if (_tabButtons != null)
            {
                for (int i = 0; i < _tabButtons.Length; i++)
                {
                    Button button = _tabButtons[i];
                    if (button == null) continue;

                    button.OnClickAsObservable()
                        .Subscribe((this, i), static (_, state) => state.Item1._onTabClick.OnNext(state.i))
                        .AddTo(this);
                }
            }

            _handle.OnDragEndAsObservable.Subscribe(
                this, static (_, self) =>
                {
                    var curY = self._rect.anchoredPosition.y;
                    self.SnapTo(curY >= self._standardY ? self._shownY : self._hiddenY);
                }
            ).AddTo(this);
            _handle.OnDragYAsObservable.Subscribe(
                this, static (y, self) =>
                {
                    if (self._snapHandle.IsActive()) self._snapHandle.Cancel();
                    float minY = Mathf.Min(self._hiddenY, self._shownY);
                    float maxY = Mathf.Max(self._hiddenY, self._shownY);
                    self.SetSheetY(Mathf.Clamp(self._rect.anchoredPosition.y + y, minY, maxY));
                }
            ).AddTo(this);
        }

        private void OnDestroy()
        {
            _onTabClick.Dispose();
        }

        /// <summary>
        /// 탭 선택 비주얼 갱신 (선택된 탭의 내용/버튼 interactable/텍스트 스타일/indicator 반영)
        /// </summary>
        public void SetTabVisual(int tabIndex)
        {
            if (_tabButtons == null || tabIndex < 0 || tabIndex >= _tabButtons.Length) return;

            EnsureCachedRects();

            for (int i = 0; i < _tabButtons.Length; i++)
            {
                bool isSelected = i == tabIndex;
                if (_tabButtons[i] != null)
                {
                    _tabButtons[i].interactable = !isSelected;
                }

                if (_tabLabels != null && _tabLabels[i] != null)
                {
                    _tabLabels[i].color = isSelected ? _enableColor : _disableColor;
                    _tabLabels[i].fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }
            }

            SetTabContent(tabIndex);
            MoveIndicator(tabIndex);
        }

        private void SetTabContent(int tabIndex)
        {
            if (_tabContents == null) return;

            for (int i = 0; i < _tabContents.Length; i++)
            {
                if (_tabContents[i] != null)
                {
                    _tabContents[i].SetActive(i == tabIndex);
                }
            }
        }

        private void EnsureCachedRects()
        {
            if (_tabButtons != null && (_tabRects == null || _tabRects.Length != _tabButtons.Length))
            {
                _tabRects = new RectTransform[_tabButtons.Length];
                _tabLabels = new TextMeshProUGUI[_tabButtons.Length];
                _hasLayoutParent = false;

                for (int i = 0; i < _tabButtons.Length; i++)
                {
                        if (_tabButtons[i] == null) continue;

                    RectTransform tabRect = _tabButtons[i].transform as RectTransform;
                    _tabRects[i] = tabRect;

                    TextMeshProUGUI label = _tabButtons[i].GetComponent<TextMeshProUGUI>();
                    if (label == null)
                    {
                        label = _tabButtons[i].GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                    _tabLabels[i] = label;

                    if (!_hasLayoutParent && tabRect != null && tabRect.parent != null)
                    {
                        _hasLayoutParent = tabRect.parent.GetComponent<ILayoutGroup>() != null;
                    }
                }
            }

            if (_indicatorParent == null && _indicator != null)
            {
                _indicatorParent = _indicator.parent as RectTransform;
            }
        }

        private void MoveIndicator(int tabIndex)
        {
            if (_indicator == null) return;

            EnsureCachedRects();
            if (_tabRects == null || tabIndex < 0 || tabIndex >= _tabRects.Length) return;

            RectTransform targetRect = _tabRects[tabIndex];
            if (targetRect == null || _indicatorParent == null) return;

                if (_hasLayoutParent && targetRect.parent is RectTransform layoutParent)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(layoutParent);
                }

            Vector3 targetWorldCenter = targetRect.TransformPoint(targetRect.rect.center);
            Vector3 localPos = _indicatorParent.InverseTransformPoint(targetWorldCenter);
            Vector3 to = new Vector3(localPos.x, _indicator.localPosition.y, _indicator.localPosition.z);

            if (_indicatorMotionHandle.IsActive())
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
                .AddTo(this);
        }
        private void SnapTo(float targetY)
        {
            if (_snapHandle.IsActive()) _snapHandle.Cancel();

            float curY = _rect.anchoredPosition.y;
            float remaining = Mathf.Abs(targetY - curY);
            if (remaining <= 0.5f)
            {
                SetSheetY(targetY);
                return;
            }
            float total = Mathf.Abs(_shownY - _hiddenY);
            float ratio = total > 0f ? remaining / total : 0f;
            float duration = Mathf.Clamp(MAX_DURATION * ratio, MIN_DURATION, MAX_DURATION);

            _snapHandle = LMotion.Create(curY, targetY, duration)
                                .WithEase(Ease.OutCubic)
                                .Bind(this, static (y, self) => self.SetSheetY(y))
                                .AddTo(this);
        }
        private void SetSheetY(float y)
        {
            Vector2 pos = _rect.anchoredPosition;
            pos.y = y;
            _rect.anchoredPosition = pos;
            UpdateScrollHeight(y);
            if (_followMotion != null) _followMotion.Apply();
        }
        private void UpdateScrollHeight(float sheetY)
        {
            if (_scrollRectTransform == null) return;
            float hiddenAmount = Mathf.Max(0f, _shownY - sheetY);
            Vector2 size = _scrollRectTransform.sizeDelta;
            size.y = Mathf.Max(0f, _fullScrollHeight - hiddenAmount);
            _scrollRectTransform.sizeDelta = size;
        }
    }
}