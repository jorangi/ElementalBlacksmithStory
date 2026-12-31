using System;
using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    /// <summary>
    /// 스프라이트에서 보여줄 영역. 모든 값은 스프라이트 크기에 대한 비율이며,
    /// 높이는 표시할 Rect의 비율로 정해지므로 그림이 늘어나지 않음
    /// </summary>
    [Serializable]
    public struct SpriteFocus
    {
        [Tooltip("보여줄 영역의 가로 중심 (0: 왼쪽, 1: 오른쪽)"), Range(0f, 1f), SerializeField]
        private float _centerX;
        [Tooltip("보여줄 영역의 위쪽 끝 (0: 그림 맨 위, 1: 맨 아래)"), Range(0f, 1f), SerializeField]
        private float _top;
        [Tooltip("보여줄 영역의 가로 폭 (작을수록 확대)"), Range(0.05f, 1f), SerializeField]
        private float _width;

        public float CenterX => _centerX;
        public float Top => _top;
        public float Width => _width;

        public SpriteFocus(float centerX, float top, float width)
        {
            _centerX = centerX;
            _top = top;
            _width = width;
        }
    }
}
