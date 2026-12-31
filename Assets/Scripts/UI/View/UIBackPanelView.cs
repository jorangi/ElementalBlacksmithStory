using System;
using LitMotion;
using LitMotion.Extensions;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class UIBackPanelView : MonoBehaviour
    {
        [SerializeField] private Image _rootPanel;
        private const float ANIM_DURATION = 0.1f;
        [SerializeField] private Color rootPanelColor;
        private MotionHandle _motionHandle;
        private Action _onHideComplete;

        public void Show()
        {
            if (_rootPanel == null) return;

            _rootPanel.gameObject.SetActive(true);

            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LMotion.Create(Color.clear, rootPanelColor, ANIM_DURATION)
                    .WithEase(Ease.Linear)
                    .BindToColor(_rootPanel)
                    .AddTo(_rootPanel);
        }

        public void Hide()
        {
            if (_rootPanel == null) return;

            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            if (!_rootPanel.gameObject.activeSelf) return;

            _onHideComplete ??= OnHideComplete;

            _motionHandle = LMotion.Create(rootPanelColor, Color.clear, ANIM_DURATION)
                            .WithEase(Ease.Linear)
                            .WithOnComplete(_onHideComplete)
                            .BindToColor(_rootPanel)
                            .AddTo(_rootPanel);
        }

        private void OnHideComplete()
        {
            if (_rootPanel != null) _rootPanel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();
        }
    }
}