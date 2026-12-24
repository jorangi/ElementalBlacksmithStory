using Alchemy.Inspector;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenarySkillNodeView : MonoBehaviour
    {
        private const string LEVEL_HIGHLIGHT_COLOR = "#eedaa1";

        [BoxGroup("기본 요소"), LabelText("노드 Rect"), SerializeField]
        private RectTransform _rect;
        [BoxGroup("기본 요소"), LabelText("토글 버튼"), SerializeField]
        private Button _button;
        [BoxGroup("기본 요소"), LabelText("배경 이미지"), SerializeField]
        private Image _background;
        [BoxGroup("기본 요소"), LabelText("축소 배경 색상"), SerializeField]
        private Color _collapsedBackgroundColor;
        [BoxGroup("기본 요소"), LabelText("확장 배경 색상"), SerializeField]
        private Color _expandedBackgroundColor;

        [BoxGroup("스킬 정보"), LabelText("스킬 이름"), SerializeField]
        private TextMeshProUGUI _nameText;
        [BoxGroup("스킬 정보"), LabelText("스킬 레벨"), SerializeField]
        private TextMeshProUGUI _levelText;
        [BoxGroup("스킬 정보"), LabelText("스킬 설명"), SerializeField]
        private TextMeshProUGUI _descriptionText;

        [BoxGroup("확장 영역"), LabelText("확장 루트"), SerializeField]
        private GameObject _expandedRoot;
        [BoxGroup("확장 영역"), LabelText("출처 컨테이너"), SerializeField]
        private RectTransform _sourceContainer;

        public RectTransform Rect => _rect;
        public RectTransform SourceContainer => _sourceContainer;
        public int DataIndex { get; private set; } = -1;

        private bool _hasContentSizeFitter;

        private void Awake()
        {
            if (_rect == null)
            {
                _rect = transform as RectTransform;
            }

            _hasContentSizeFitter = GetComponent<ContentSizeFitter>() != null;
        }

        /// <summary>
        /// 데이터 인덱스 설정
        /// </summary>
        public void SetDataIndex(int dataIndex)
        {
            DataIndex = dataIndex;
        }

        /// <summary>
        /// 스킬 이름 설정
        /// </summary>
        public void SetName(string skillName)
        {
            if (_nameText != null)
            {
                _nameText.SetText(skillName);
            }
        }

        /// <summary>
        /// 스킬 레벨 설정
        /// </summary>
        public void SetLevel(int currentLevel, int maxLevel)
        {
            if (_levelText != null)
            {
                _levelText.SetTextFormat("Lv <size=150%><color={0}>{1}</color></size> / {2}", LEVEL_HIGHLIGHT_COLOR, currentLevel, maxLevel);
            }
        }

        /// <summary>
        /// 스킬 설명 설정
        /// </summary>
        public void SetDescription(string description)
        {
            if (_descriptionText != null)
            {
                _descriptionText.SetText(description);
            }
        }

        /// <summary>
        /// 노드 확장 여부 설정
        /// </summary>
        public void SetExpanded(bool isExpanded)
        {
            if (_expandedRoot != null && _expandedRoot.activeSelf != isExpanded)
            {
                _expandedRoot.SetActive(isExpanded);
            }

            if (_background != null)
            {
                _background.color = isExpanded ? _expandedBackgroundColor : _collapsedBackgroundColor;
            }
        }

        /// <summary>
        /// 노드 높이 설정
        /// </summary>
        public void SetHeight(float height)
        {
            if (_rect == null || _hasContentSizeFitter) return;
            Vector2 size = _rect.sizeDelta;
            size.y = height;
            _rect.sizeDelta = size;
        }

        /// <summary>
        /// 노드 레이아웃 즉시 재계산
        /// </summary>
        public void RebuildLayout()
        {
            if (_sourceContainer != null && _sourceContainer.gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_sourceContainer);
            }

            if (_rect != null && gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
            }
        }

        /// <summary>
        /// 노드 클릭 스트림 반환
        /// </summary>
        public Observable<Unit> OnClickAsObservable()
        {
            if (_button == null) return Observable.Empty<Unit>();
            return _button.OnClickAsObservable();
        }
    }
}
