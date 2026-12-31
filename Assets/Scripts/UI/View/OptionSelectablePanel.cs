using System;
using Alchemy.Inspector;
using ElementalBlacksmithStory.UI;
using LitMotion;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory
{
    public class OptionSelectablePanel : MonoBehaviour
    {
        [BoxGroup("오브젝트 필드"), LabelText("Rect"), SerializeField]
        private RectTransform _rect;

        [BoxGroup("오브젝트 필드"), LabelText("핸들"), SerializeField]
        private DraggableHandle _handle;

        [BoxGroup("오브젝트 필드"), LabelText("프리팹"), SerializeField]
        private GameObject _prefab;

        [BoxGroup("오브젝트 필드"), LabelText("컨테이너"), SerializeField]
        private Transform _container;

        [BoxGroup("애니메이션"), LabelText("닫힘 기준 비율"), Range(0.1f, 0.9f), SerializeField]
        private float _closeThresholdRatio = 0.35f;

        private const float MIN_DURATION = 0.08f;
        private const float MAX_DURATION = 0.25f;

        private OptionSelectableItem[] _optionSelectableItems = new OptionSelectableItem[5];
        private int _initializedCount;
        private bool _isHandleBound;
        private float _shownY;
        private float _hiddenY;
        private float _standardY;
        private MotionHandle _snapHandle;
        private Action _onHideComplete;

        private readonly Subject<int> _onSelectOptionNumberSubject = new();
        public Observable<int> OnSelectOptionNumberAsObservable => _onSelectOptionNumberSubject;

        private readonly Subject<Unit> _onClosedSubject = new();
        public Observable<Unit> OnClosedAsObservable => _onClosedSubject;

        private void Awake()
        {
            _onHideComplete = OnHideAnimationComplete;
            BindHandle();
        }

        private void OnDestroy()
        {
            if (_snapHandle.IsActive()) _snapHandle.Cancel();
            _onSelectOptionNumberSubject.Dispose();
            _onClosedSubject.Dispose();
        }

        public void Open(string[] contents, int selectedIndex = -1)
        {
            if (contents == null) return;

            if (_snapHandle.IsActive()) _snapHandle.Cancel();
            if (_onHideComplete == null) _onHideComplete = OnHideAnimationComplete;

            BindHandle();
            _rect.gameObject.SetActive(true);
            EnsureItemCapacity(contents.Length);
            CreateItem(contents, selectedIndex);
            RecalculateBounds();

            SetSheetY(_hiddenY);
            SnapTo(_shownY, false);
        }

        public void Close(bool immediate = false)
        {
            if (!_rect.gameObject.activeSelf)
            {
                if (_snapHandle.IsActive()) _snapHandle.Cancel();
                return;
            }

            if (_onHideComplete == null) _onHideComplete = OnHideAnimationComplete;

            if (immediate)
            {
                if (_snapHandle.IsActive()) _snapHandle.Cancel();
                SetSheetY(_hiddenY);
                OnHideAnimationComplete();
                return;
            }

            SnapTo(_hiddenY, true);
        }

        private void BindHandle()
        {
            if (_isHandleBound) return;
            if (_handle == null)
            {
                Debug.LogErrorFormat("[{0} - OptionSelectablePanel] _handle is null", this.name);
                return;
            }

            _isHandleBound = true;

            _handle.OnDragYAsObservable
                .Subscribe(this, static (deltaY, self) =>
                {
                    if (self._snapHandle.IsActive()) self._snapHandle.Cancel();
                    float nextY = Mathf.Clamp(self._rect.anchoredPosition.y + deltaY, self._hiddenY, self._shownY);
                    self.SetSheetY(nextY);
                })
                .AddTo(this);

            _handle.OnDragEndAsObservable
                .Subscribe(this, static (_, self) =>
                {
                    float curY = self._rect.anchoredPosition.y;
                    if (curY <= self._standardY)
                    {
                        self.SnapTo(self._hiddenY, true);
                    }
                    else
                    {
                        self.SnapTo(self._shownY, false);
                    }
                })
                .AddTo(this);
        }

        private void RecalculateBounds()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
            float height = _rect.rect.height;
            float pivotY = _rect.pivot.y;

            // 하단 앵커(anchorMin.y == 0, anchorMax.y == 0) 기준:
            // 표시 시 패널 하단이 화면 하단(0)에 맞고, 숨김 시 패널 상단이 화면 하단(0) 아래로 완전히 내려감
            _shownY = pivotY * height;
            _hiddenY = _shownY - height;
            _standardY = _shownY - height * _closeThresholdRatio;
        }

        private void SnapTo(float targetY, bool deactivateOnComplete)
        {
            if (_snapHandle.IsActive()) _snapHandle.Cancel();

            float curY = _rect.anchoredPosition.y;
            float remaining = Mathf.Abs(targetY - curY);
            if (remaining <= 0.5f)
            {
                SetSheetY(targetY);
                if (deactivateOnComplete)
                {
                    OnHideAnimationComplete();
                }
                return;
            }

            float total = Mathf.Abs(_shownY - _hiddenY);
            float ratio = total > 0f ? remaining / total : 0f;
            float duration = Mathf.Clamp(MAX_DURATION * ratio, MIN_DURATION, MAX_DURATION);

            var builder = LMotion.Create(curY, targetY, duration)
                                 .WithEase(Ease.OutCubic);

            if (deactivateOnComplete)
            {
                builder = builder.WithOnComplete(_onHideComplete);
            }

            _snapHandle = builder
                .Bind(this, static (y, self) => self.SetSheetY(y))
                .AddTo(this);
        }

        private void SetSheetY(float y)
        {
            Vector2 pos = _rect.anchoredPosition;
            pos.y = y;
            _rect.anchoredPosition = pos;
        }

        private void OnHideAnimationComplete()
        {
            _rect.gameObject.SetActive(false);
            _onClosedSubject.OnNext(Unit.Default);
        }

        /// <summary>
        /// 필요한 개수만큼 OptionSelectableItem을 생성하고 구독한다.
        /// </summary>
        private void EnsureItemCapacity(int requiredCount)
        {
            if (requiredCount > _optionSelectableItems.Length)
            {
                Array.Resize(ref _optionSelectableItems, requiredCount);
            }

            int targetCount = _initializedCount == 0
                ? _optionSelectableItems.Length
                : requiredCount;

            for (int i = _initializedCount; i < targetCount; i++)
            {
                GameObject obj = Instantiate(_prefab, _container);
                OptionSelectableItem item = obj.GetComponent<OptionSelectableItem>();
                _optionSelectableItems[i] = item;
                item.OnButtonClickAsObservable().Subscribe((self: this, index: i), static (_, state) =>
                {
                    state.self._onSelectOptionNumberSubject.OnNext(state.index);
                }).AddTo(this);
            }

            if (targetCount > _initializedCount)
            {
                _initializedCount = targetCount;
            }
        }

        /// <summary>
        /// OptionSelectableItem를 설정하는 함수
        /// </summary>
        /// <param name="contents"></param>
        private void CreateItem(string[] contents, int selectedIndex)
        {
            for (int i = 0; i < _initializedCount; i++)
            {
                if (i < contents.Length && !string.IsNullOrEmpty(contents[i]))
                {
                    _optionSelectableItems[i].gameObject.SetActive(true);
                    _optionSelectableItems[i].SetOptionTitle(contents[i]);
                    _optionSelectableItems[i].SetSelected(i == selectedIndex);
                }
                else
                {
                    _optionSelectableItems[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
