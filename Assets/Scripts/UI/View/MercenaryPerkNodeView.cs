using Alchemy.Inspector;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkNodeView : MonoBehaviour
    {
        [BoxGroup("기본 요소"), LabelText("노드 Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("기본 요소"), LabelText("노드 버튼"), SerializeField]
        private Button _button;
        [BoxGroup("기본 요소"), LabelText("배경 이미지"), SerializeField]
        private Image _background;
        [BoxGroup("기본 요소"), LabelText("해금 레벨"), SerializeField]
        private TextMeshProUGUI _unlockLevelText;

        [BoxGroup("배경 색상"), LabelText("기본 배경 색상"), SerializeField]
        private Color _normalBackgroundColor;
        [BoxGroup("배경 색상"), LabelText("확장 배경 색상"), SerializeField]
        private Color _expandedBackgroundColor;
        [BoxGroup("배경 색상"), LabelText("선택 가능 배경 색상"), SerializeField]
        private Color _selectableBackgroundColor;

        [BoxGroup("상태 루트"), LabelText("잠김 영역 (자물쇠)"), SerializeField]
        private GameObject _lockedRoot;
        [BoxGroup("상태 루트"), LabelText("선택 가능 영역"), SerializeField]
        private GameObject _selectableRoot;
        [BoxGroup("상태 루트"), LabelText("확정 영역"), SerializeField]
        private GameObject _selectedRoot;

        [BoxGroup("특성 정보"), LabelText("특성 이름"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("특성 정보"), LabelText("특성 설명"), SerializeField]
        private TextMeshProUGUI _descriptionText;

        private LayoutElement _descriptionLayoutElement;
        private float _collapsedDescriptionHeight;
        private bool _isExpanded;

        public RectTransform Rect => _rect;
        public int SlotIndex { get; private set; } = -1;
        public bool IsExpanded => _isExpanded;

        private void Awake()
        {
            if (_rect == null)
            {
                _rect = transform as RectTransform;
            }

            EnsureDescriptionLayout();
        }

        /// <summary>
        /// 슬롯 인덱스 설정
        /// </summary>
        public void SetSlotIndex(int slotIndex)
        {
            SlotIndex = slotIndex;
        }

        /// <summary>
        /// 잠김 상태 표시
        /// </summary>
        public void SetLocked(int unlockLevel)
        {
            _isExpanded = false;
            SetRootVisibility(true, false, false);

            if (_unlockLevelText != null)
            {
                _unlockLevelText.SetTextFormat("Lv {0} 이상이 되어야 합니다.", unlockLevel);
            }

            SetBackgroundColor(_normalBackgroundColor);
            SetButtonInteractable(false);
            RebuildLayout();
        }

        /// <summary>
        /// 선택 가능 상태 표시
        /// </summary>
        public void SetSelectable()
        {
            _isExpanded = false;
            SetRootVisibility(false, true, false);
            SetBackgroundColor(_selectableBackgroundColor);
            SetButtonInteractable(true);
            RebuildLayout();
        }

        /// <summary>
        /// 확정 특성 표시
        /// </summary>
        public void SetSelected(string perkName, string description, bool isExpanded)
        {
            SetRootVisibility(false, false, true);

            if (_nameText != null)
            {
                _nameText.SetText(perkName);
            }

            if (_descriptionText != null)
            {
                _descriptionText.SetText(description);
            }

            SetButtonInteractable(true);
            SetExpanded(isExpanded);
        }

        /// <summary>
        /// 확정 노드의 확장 여부 설정
        /// </summary>
        public void SetExpanded(bool isExpanded)
        {
            _isExpanded = isExpanded;
            SetBackgroundColor(isExpanded ? _expandedBackgroundColor : _normalBackgroundColor);

            EnsureDescriptionLayout();
            if (_descriptionText != null)
            {
                _descriptionText.overflowMode = isExpanded ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
                _descriptionText.maxVisibleLines = isExpanded ? int.MaxValue : 1;
            }

            if (_descriptionLayoutElement != null)
            {
                _descriptionLayoutElement.preferredHeight = isExpanded ? -1f : _collapsedDescriptionHeight;
            }

            RebuildLayout();
        }

        /// <summary>
        /// 노드 클릭 스트림 반환
        /// </summary>
        public Observable<Unit> OnClickAsObservable()
        {
            if (_button == null) return Observable.Empty<Unit>();
            return _button.OnClickAsObservable();
        }

        private void EnsureDescriptionLayout()
        {
            if (_descriptionText == null || _descriptionLayoutElement != null) return;

            _descriptionLayoutElement = _descriptionText.GetComponent<LayoutElement>();
            if (_descriptionLayoutElement == null)
            {
                _descriptionLayoutElement = _descriptionText.gameObject.AddComponent<LayoutElement>();
            }

            float initialHeight = _descriptionText.rectTransform.sizeDelta.y;
            _collapsedDescriptionHeight = initialHeight > 0f ? initialHeight : Mathf.Ceil(_descriptionText.fontSize * 1.35f);
        }

        private void SetRootVisibility(bool locked, bool selectable, bool selected)
        {
            if (_lockedRoot != null && _lockedRoot.activeSelf != locked)
            {
                _lockedRoot.SetActive(locked);
            }

            if (_selectableRoot != null && _selectableRoot.activeSelf != selectable)
            {
                _selectableRoot.SetActive(selectable);
            }

            if (_selectedRoot != null && _selectedRoot.activeSelf != selected)
            {
                _selectedRoot.SetActive(selected);
            }
        }

        private void SetBackgroundColor(Color color)
        {
            if (_background != null)
            {
                _background.color = color;
            }
        }

        private void SetButtonInteractable(bool interactable)
        {
            if (_button != null)
            {
                _button.interactable = interactable;
            }
        }

        private void RebuildLayout()
        {
            if (_rect != null && gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
            }
        }
    }
}
