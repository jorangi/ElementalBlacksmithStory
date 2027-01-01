using Alchemy.Inspector;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public class SessionButtonsView : MonoBehaviour
    {
        [BoxGroup("오브젝트 필드"), LabelText("전체 컨테이터 Rect"), SerializeField]
        private RectTransform _rect;

        [BoxGroup("오브젝트 필드"), LabelText("버튼 배열"), SerializeField]
        private RectTransform[] _buttons;

        private MotionHandle _motionHandle;
        private const float ANIM_DUR = 0.2f;
        private const float ANIM_INTERVAL = 0.05f;

        private Vector3 _r = new(0, 0, 180f);
        private Vector3 _p = new(0, 0, 180f);

        public void Show()
        {
            _rect.gameObject.SetActive(true);
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            if (_buttons == null || _buttons.Length == 0) return;

            var sequence = LSequence.Create();

            for (int i = 0; i < _buttons.Length; i++)
            {
                var rotationMotion = LMotion.Create(_p, Vector3.zero, ANIM_DUR)
                                    .WithEase(Ease.OutBack)
                                    .BindToEulerAngles(_buttons[i]);

                sequence.Insert(i * ANIM_INTERVAL, rotationMotion);
            }
            _motionHandle = sequence.Run().AddTo(gameObject);
        }
        public void Hide()
        {
            HideAsync().Forget();
        }
        private async UniTaskVoid HideAsync()
        {
            _rect.gameObject.SetActive(true);
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
            if (_buttons == null || _buttons.Length == 0) return;

            var sequence = LSequence.Create();

            for (int i = _buttons.Length - 1; i >= 0; i--)
            {
                var rotationMotion = LMotion.Create(Vector3.zero, _p, ANIM_DUR)
                                    .WithEase(Ease.OutBack)
                                    .BindToEulerAngles(_buttons[i]);
                sequence.Insert((_buttons.Length - 1 - i) * ANIM_INTERVAL, rotationMotion);
            }
            _motionHandle = sequence.Run().AddTo(gameObject);

            bool _isCanceled = await _motionHandle.ToUniTask(destroyCancellationToken).SuppressCancellationThrow();

            if (!_isCanceled) _rect.gameObject.SetActive(false);
        }
    }
}
