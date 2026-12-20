using LitMotion;
using LitMotion.Extensions;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class CodexDecoratorView : MonoBehaviour
    {
        [SerializeField] private RectTransform _outerRing;
        [SerializeField] private RectTransform _innerCircle;
        [SerializeField] private Image _lightBeam;

        private MotionHandle _outerRingRotate;
        private MotionHandle _innerCircleRotate;
        private MotionHandle _lightBeamFade;
        private void OnEnable()
        {
            _outerRingRotate = LMotion.Create(0f, 360f, 120f)
                                        .WithLoops(-1, LoopType.Restart)
                                        .WithEase(Ease.Linear)
                                        .BindToLocalEulerAnglesZ(_outerRing)
                                        .AddTo(gameObject);
            _innerCircleRotate = LMotion.Create(360, 0f, 40f)
                                        .WithLoops(-1, LoopType.Restart)
                                        .WithEase(Ease.Linear)
                                        .BindToLocalEulerAnglesZ(_innerCircle)
                                        .AddTo(gameObject);
            _lightBeamFade = LMotion.Create(0.1f, 0.13f, 13f)
                                        .WithLoops(-1, LoopType.Yoyo)
                                        .WithEase(Ease.InOutQuint)
                                        .BindToColorA(_lightBeam)
                                        .AddTo(gameObject);
        }
        private void OnDisable()
        {
            _outerRingRotate.TryCancel();
            _innerCircleRotate.TryCancel();
            _lightBeamFade.TryCancel();
        }
    }
}