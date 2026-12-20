using System;
using Alchemy.Inspector;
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
    public class EvolutionSlideBoxView : MonoBehaviour
    {
        [Serializable]
        private struct MaterialSlot
        {
            [SerializeField] private GameObject _root;
            [SerializeField] private Image _iconImage;
            [SerializeField] private TextMeshProUGUI _amountText;

            public GameObject Root => _root;
            public Image IconImage => _iconImage;
            public TextMeshProUGUI AmountText => _amountText;
        }

        [LabelText("박스")]
        [SerializeField] private RectTransform _rect;
        [LabelText("박스 버튼")]
        [SerializeField] private Button _boxButton;

        [LabelText("무기 이미지")]
        [SerializeField] private Image _weaponImage;
        [LabelText("재료 요소")]
        [SerializeField] private MaterialSlot[] _materialSlots = new MaterialSlot[3];

        [LabelText("진화 텍스트")]
        [SerializeField] private TextMeshProUGUI _evoluionText;

        [LabelText("화살표")]
        [SerializeField] private GameObject _arrow;
        [LabelText("진화 텍스트 (오브젝트)")]
        [SerializeField] private GameObject _evolutionTextObject;
        [LabelText("재료 컨테이너 오브젝트")]
        [SerializeField] private GameObject _materialObjects;

        [LabelText("확장 포지션")]
        [SerializeField] private Vector2 _expandedPosition;
        [LabelText("축소 포지션")]
        [SerializeField] private Vector2 _shrinkedPosition;
        [LabelText("숨김 포지션")]
        [SerializeField] private Vector2 _hidePosition;

        [LabelText("무기 아이콘 확장 포지션")]
        [SerializeField] private Vector2 _expandedWeaponPosition;
        [LabelText("무기 아이콘 축소 포지션")]
        [SerializeField] private Vector2 _shrinkedWeaponPosition;

        private MotionHandle _motionHandle;
        private const float ANIM_DUR = 0.2f;
        private const float STAY_TIME = 2.0f;
        private const string EVOLVE_READY_TEXT = "진화 가능";
        private const string EVOLVE_LACK_TEXT = "진화 재료 부족";
        private Action _onShrink;
        private Action _onSwitching;

        public bool IsExpanded { get; private set; }

        private void Awake()
        {
            _onShrink = Shrink;
            _onSwitching = SwitchingObject;
        }

        public Observable<Unit> OnBoxClickAsObservable()
        {
            if (_boxButton == null)
            {
                return Observable.Empty<Unit>();
            }
            return _boxButton.OnClickAsObservable();
        }

        public void SetWeaponSprite(Sprite sprite)
        {
            if (_weaponImage != null)
            {
                _weaponImage.sprite = sprite;
            }
        }

        public void SetEvolutionStatus(bool isAllMaterialsFulfilled)
        {
            if (_evoluionText != null)
            {
                _evoluionText.SetText(isAllMaterialsFulfilled ? EVOLVE_READY_TEXT : EVOLVE_LACK_TEXT);
            }
        }

        /// <summary>
        /// 진화 요구 재료 슬롯 갱신
        /// </summary>
        public void SetMaterials(ForgeMaterialDisplayData[] materials, int count)
        {
            if (_materialSlots == null || _materialSlots.Length == 0) return;

            int slotCount = _materialSlots.Length;
            int validCount = materials != null && count > 0 ? count : 0;
            if (validCount > slotCount)
            {
                Debug.LogWarning(ZString.Format("[EvolutionSlideBoxView] 요구 재료({0}종)가 슬롯 수({1}개)를 초과했습니다.", validCount, slotCount));
                validCount = slotCount;
            }

            for (int i = 0; i < slotCount; i++)
            {
                var slot = _materialSlots[i];
                if (i < validCount)
                {
                    if (slot.Root != null) slot.Root.SetActive(true);
                    if (slot.IconImage != null) slot.IconImage.sprite = materials[i].Icon;
                    if (slot.AmountText != null)
                    {
                        slot.AmountText.SetText(ZString.Format(
                            materials[i].IsFulfilled ? "{0:N0}" : "<color=red>{0:N0}({1:N0})</color>",
                            materials[i].RequiredCount, materials[i].OwnedCount));
                    }
                }
                else
                {
                    if (slot.Root != null) slot.Root.SetActive(false);
                }
            }
        }

        public void Show()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            IsExpanded = true;
            if (_boxButton != null) _boxButton.interactable = true;
            _rect.gameObject.SetActive(true);

            _arrow.SetActive(false);
            _materialObjects.SetActive(true);
            _evolutionTextObject.SetActive(true);

            _rect.anchoredPosition = _expandedPosition;
            if (_weaponImage != null)
            {
                _weaponImage.rectTransform.anchoredPosition = _expandedWeaponPosition;
            }
            _motionHandle = LSequence.Create()
                                            .Append(LMotion.Create(Vector3.zero, Vector3.one, ANIM_DUR)
                                                                .WithEase(Ease.InOutQuint)
                                                                .BindToLocalScale(_rect))
                                            .Append(LMotion.Create(0f, 1f, STAY_TIME)
                                                                .WithOnComplete(_onShrink)
                                                                .RunWithoutBinding())
                                            .Run().AddTo(gameObject);
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            IsExpanded = false;
            if (_boxButton != null) _boxButton.interactable = false;
            _motionHandle = LMotion.Create(_rect.anchoredPosition, _hidePosition, ANIM_DUR)
                                    .WithEase(Ease.InOutQuint)
                                    .WithOnComplete(() =>
                                    {
                                        _arrow.SetActive(false);
                                        _materialObjects.SetActive(true);
                                        _evolutionTextObject.SetActive(true);

                                        _rect.gameObject.SetActive(false);
                                    })
                                    .BindToAnchoredPosition(_rect)
                                    .AddTo(gameObject);
        }
        public void Expand()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            IsExpanded = true;
            _motionHandle = LSequence.Create()
                                        .Append(LMotion.Create(_shrinkedWeaponPosition, _expandedWeaponPosition, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToAnchoredPosition(_weaponImage.rectTransform)
                                                        .AddTo(gameObject))
                                        .Insert(0.1f, LMotion.Create(0, 0, 0).WithOnComplete(_onSwitching).RunWithoutBinding())
                                        .Insert(0.1f, LMotion.Create(_shrinkedPosition, _expandedPosition, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToAnchoredPosition(_rect)
                                                        .AddTo(gameObject))
                                        .Insert(0.1f + ANIM_DUR, LMotion.Create(0f, 1f, STAY_TIME)
                                                        .WithOnComplete(_onShrink)
                                                        .RunWithoutBinding())
                                        .Run().AddTo(gameObject);
        }
        public void Shrink()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            IsExpanded = false;
            _motionHandle = LSequence.Create()
                                        .Append(LMotion.Create(_expandedPosition, _shrinkedPosition, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToAnchoredPosition(_rect)
                                                        .AddTo(gameObject))
                                        .Insert(0.1f, LMotion.Create(0, 0, 0).WithOnComplete(_onSwitching).RunWithoutBinding())
                                        .Insert(0.1f, LMotion.Create(_expandedWeaponPosition, _shrinkedWeaponPosition, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToAnchoredPosition(_weaponImage.rectTransform)
                                                        .AddTo(gameObject))
                                        .Run().AddTo(gameObject);
        }
        public void SwitchingObject()
        {
            _arrow.SetActive(!_arrow.activeSelf);
            _evolutionTextObject.SetActive(!_evolutionTextObject.activeSelf);
            _materialObjects.SetActive(!_materialObjects.activeSelf);
        }
    }
}