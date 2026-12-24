using System;
using Alchemy.Inspector;
using ElementalBlacksmithStory.Core;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class EvolutionPanelView : MonoBehaviour
    {
        [Serializable]
        private struct EvolutionButton
        {
            [LabelText("진화 버튼")]
            [SerializeField] private Button _button;
            public readonly Button Button => _button;

            [LabelText("진화 무기 이름")]
            [SerializeField] private TextMeshProUGUI _weaponName;
            public readonly TextMeshProUGUI WeaponName => _weaponName;
        }
        [LabelText("패널 (배경)")]
        [SerializeField] private Image _panel;
        [LabelText("패널 (박스)")]
        [SerializeField] private Transform _rect;
        [LabelText("패널 색상")]
        [SerializeField] private Color _panelColor;


        [LabelText("진화 선택 버튼 목록")]
        [SerializeField] private EvolutionButton[] _buttons = new EvolutionButton[Weapon.MaxEvolutionCandidateCount];

        public int ChoiceButtonCount => _buttons != null ? _buttons.Length : 0;

        private MotionHandle _motionHandle;
        private const float ANIM_DUR = 0.2f;
        private Action _onCompleteHide;

        private void Awake()
        {
            _onCompleteHide = InactivateRect;
        }
        public Observable<Unit> OnChoiceClickAsObservable(int index)
        {
            if (_buttons == null || index < 0 || index >= _buttons.Length)
            {
                Debug.LogError("[EvolutionPanelView] 진화 선택 버튼 인덱스가 범위를 벗어났습니다.");
                return Observable.Empty<Unit>();
            }

            Button button = _buttons[index].Button;
            if (button == null)
            {
                Debug.LogError("[EvolutionPanelView] 진화 선택 버튼 참조가 연결되지 않았습니다.");
                return Observable.Empty<Unit>();
            }

            return button.OnClickAsObservable();
        }
        public void SetButtons(string evo1, string evo2)
        {
            _buttons[0].WeaponName.SetText(evo1);
            _buttons[1].WeaponName.SetText(evo2);
        }
        public void Show()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _panel.gameObject.SetActive(true);
            _motionHandle = LSequence.Create()
                                        .Append(
                                            LMotion.Create(_panel.color, _panelColor, ANIM_DUR)
                                                    .WithEase(Ease.InOutQuint)
                                                    .BindToColor(_panel)
                                                    .AddTo(gameObject))
                                        .Append(
                                            LMotion.Create(Vector3.zero, Vector3.one, ANIM_DUR)
                                                    .WithEase(Ease.InOutQuint)
                                                    .BindToLocalScale(_rect)
                                                    .AddTo(gameObject))
                                        .Run().AddTo(gameObject);
        }
        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            _motionHandle = LSequence.Create()
                                        .Append(
                                            LMotion.Create(Vector3.one, Vector3.zero, ANIM_DUR)
                                                    .WithEase(Ease.InOutQuint)
                                                    .WithOnComplete(_onCompleteHide)
                                                    .BindToLocalScale(_rect)
                                                    .AddTo(gameObject))
                                        .Append(
                                            LMotion.Create(_panel.color, Color.clear, ANIM_DUR)
                                                    .WithEase(Ease.InOutQuint)
                                                    .BindToColor(_panel)
                                                    .AddTo(gameObject))
                                        .Run().AddTo(gameObject);
        }
        public void InactivateRect()
        {
            _panel.gameObject.SetActive(false);
        }
    }
}