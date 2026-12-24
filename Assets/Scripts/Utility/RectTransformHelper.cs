using UnityEngine;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// RectTransform 좌표 계산 헬퍼
    /// </summary>
    public static class RectTransformHelper
    {
        /// <summary>
        /// 대상 Rect의 중심을 상위 트랜스폼의 로컬 좌표로 구합니다.
        /// 월드 좌표를 거치지 않으므로 상위 트랜스폼이나 그 위의 스케일이 0이어도 값이 유지됩니다.
        /// </summary>
        /// <returns>ancestor가 target의 상위 트랜스폼이 아니면 false</returns>
        public static bool TryGetCenterInAncestor(RectTransform target, Transform ancestor, out Vector3 center)
        {
            center = Vector3.zero;
            if (target == null || ancestor == null) return false;

            Vector3 point = target.rect.center;
            Transform current = target;
            while (current != null && current != ancestor)
            {
                point = current.localPosition + current.localRotation * Vector3.Scale(current.localScale, point);
                current = current.parent;
            }

            if (current == null) return false;

            center = point;
            return true;
        }
    }
}
