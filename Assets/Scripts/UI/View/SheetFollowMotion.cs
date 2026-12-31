using System;
using Alchemy.Inspector;
using LitMotion;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 아래에서 올라오는 시트의 윗변에 맞춰 뒤쪽 요소를 움직이는 컴포넌트.
    /// 내린 배치는 프리팹에 놓인 값을, 올린 배치는 인스펙터 값을 사용
    /// </summary>
    public class SheetFollowMotion : MonoBehaviour
    {
        [Serializable]
        private class FollowTarget
        {
            [LabelText("대상"), SerializeField] private RectTransform _target;
            [LabelText("올린 좌표"), SerializeField] private Vector2 _raisedPosition;
            [LabelText("올린 Y를 시트 윗변 기준으로"), SerializeField] private bool _isRelativeToSheet;
            [LabelText("올린 스케일"), SerializeField] private float _raisedScale = 1f;
            [LabelText("올린 크기 (0이면 유지)"), SerializeField] private Vector2 _raisedSize;

            private Vector2 _loweredPosition;
            private Vector3 _loweredScale;
            private Vector2 _loweredSizeDelta;

            public RectTransform Target => _target;
            public float RaisedScale => _raisedScale;
            public Vector2 LoweredPosition => _loweredPosition;
            public float LoweredScaleY => _loweredScale.y;

            public void Capture()
            {
                _loweredPosition = _target.anchoredPosition;
                _loweredScale = _target.localScale;
                _loweredSizeDelta = _target.sizeDelta;
            }

            /// <param name="raisedEdge">올린 상태의 시트 윗변 (대상의 앵커 좌표 기준)</param>
            public float GetRaisedY(float raisedEdge)
            {
                return _isRelativeToSheet ? raisedEdge + _raisedPosition.y : _raisedPosition.y;
            }

            public void Apply(float t, float raisedEdge)
            {
                Vector2 raisedPosition = new Vector2(_raisedPosition.x, GetRaisedY(raisedEdge));
                // 좌우로 뒤집힌 요소는 부호를 유지
                Vector3 raisedScale = new Vector3(
                    Mathf.Sign(_loweredScale.x) * _raisedScale,
                    Mathf.Sign(_loweredScale.y) * _raisedScale,
                    _raisedScale);

                _target.anchoredPosition = Vector2.LerpUnclamped(_loweredPosition, raisedPosition, t);
                _target.localScale = Vector3.LerpUnclamped(_loweredScale, raisedScale, t);
                ApplySize(t);
            }

            private void ApplySize(float t)
            {
                bool hasWidth = _raisedSize.x > 0f;
                bool hasHeight = _raisedSize.y > 0f;
                if (!hasWidth && !hasHeight) return;

                // 늘어나는 앵커에서도 실제 크기가 맞도록 앵커가 차지하는 크기를 제외
                Vector2 anchorSize = _target.rect.size - _target.sizeDelta;
                Vector2 raisedSizeDelta = new Vector2(
                    hasWidth ? _raisedSize.x - anchorSize.x : _loweredSizeDelta.x,
                    hasHeight ? _raisedSize.y - anchorSize.y : _loweredSizeDelta.y);
                _target.sizeDelta = Vector2.LerpUnclamped(_loweredSizeDelta, raisedSizeDelta, t);
            }
        }

        [Serializable]
        private class FollowGroup
        {
            [LabelText("함께 움직일 요소 (첫 번째가 접촉 기준)"), SerializeField] private FollowTarget[] _targets;
            [LabelText("움직이기 시작하면 사라질 요소"), SerializeField] private CanvasGroup _fadeOut;

            [NonSerialized] public MotionHandle FadeHandle;
            [NonSerialized] public bool IsFollowing;

            public FollowTarget[] Targets => _targets;
            public CanvasGroup FadeOut => _fadeOut;
        }

        [Serializable]
        private class CoverReplacement
        {
            [LabelText("가려지는 요소"), SerializeField] private RectTransform _covered;
            [LabelText("대신 들어올 요소"), SerializeField] private RectTransform _replacement;
            [LabelText("화면 밖 X 좌표"), SerializeField] private float _outsideX;

            private float _insideX;

            [NonSerialized] public MotionHandle SlideHandle;
            [NonSerialized] public bool IsCovered;

            public RectTransform Covered => _covered;
            public RectTransform Replacement => _replacement;
            public float InsideX => _insideX;
            public float OutsideX => _outsideX;

            public void Capture()
            {
                _insideX = _replacement.anchoredPosition.x;
            }

            public void SetX(float x)
            {
                Vector2 position = _replacement.anchoredPosition;
                position.x = x;
                _replacement.anchoredPosition = position;
            }
        }

        private const float FADE_DURATION = 0.1f;
        private const float SLIDE_DURATION = 0.2f;
        private const float MAX_CONTACT_PROGRESS = 0.99f;

        [LabelText("시트에 닿으면 따라갈 묶음"), SerializeField] private FollowGroup[] _groups = Array.Empty<FollowGroup>();
        [LabelText("시트에 가려지면 교체할 요소"), SerializeField] private CoverReplacement[] _replacements = Array.Empty<CoverReplacement>();

        private RectTransform _sheet;
        private Transform _space;
        private float _hiddenY;
        private float _shownY;

        /// <summary>
        /// 현재 배치를 내린 상태로 기억하고 시트 위치에 맞춰 초기화
        /// </summary>
        /// <param name="sheet">시트, 움직일 요소는 모두 이 시트의 부모 아래에 있어야 함</param>
        /// <param name="hiddenY">시트를 내린 좌표</param>
        /// <param name="shownY">시트를 올린 좌표</param>
        public void Initialize(RectTransform sheet, float hiddenY, float shownY)
        {
            _sheet = sheet;
            _space = sheet.parent;
            _hiddenY = hiddenY;
            _shownY = shownY;

            for (int i = 0; i < _groups.Length; i++)
            {
                FollowTarget[] targets = _groups[i].Targets;
                for (int j = 0; j < targets.Length; j++) targets[j].Capture();
            }
            for (int i = 0; i < _replacements.Length; i++)
            {
                CoverReplacement item = _replacements[i];
                item.Capture();
                item.SetX(item.OutsideX);
            }

            Apply();
        }

        /// <summary>
        /// 시트의 현재 위치를 모든 요소에 반영
        /// </summary>
        public void Apply()
        {
            if (_sheet == null) return;

            float sheetY = _sheet.anchoredPosition.y;
            float progress = Mathf.InverseLerp(_hiddenY, _shownY, sheetY);
            float edge = _sheet.localPosition.y + _sheet.rect.yMax * _sheet.localScale.y;
            float raisedEdge = edge + _shownY - sheetY;

            for (int i = 0; i < _groups.Length; i++) ApplyGroup(_groups[i], progress, raisedEdge);
            for (int i = 0; i < _replacements.Length; i++) ApplyReplacement(_replacements[i], progress, edge);
        }

        private void ApplyGroup(FollowGroup group, float progress, float raisedEdge)
        {
            FollowTarget[] targets = group.Targets;
            if (targets.Length == 0) return;

            float contact = GetContactProgress(targets[0], raisedEdge);
            float t = Mathf.Clamp01((progress - contact) / (1f - contact));
            for (int i = 0; i < targets.Length; i++) targets[i].Apply(t, GetEdgeInAnchorSpace(targets[i].Target, raisedEdge, out _));

            bool isFollowing = t > 0f;
            if (group.IsFollowing == isFollowing) return;
            group.IsFollowing = isFollowing;
            if (group.FadeOut == null) return;

            if (group.FadeHandle.IsActive()) group.FadeHandle.Cancel();
            group.FadeHandle = LMotion.Create(group.FadeOut.alpha, isFollowing ? 0f : 1f, FADE_DURATION)
                .Bind(group.FadeOut, static (alpha, canvasGroup) => canvasGroup.alpha = alpha)
                .AddTo(this);
        }

        /// <summary>
        /// 올린 상태에서 시트 윗변에 걸리는 지점을 찾아, 내린 상태의 그 지점에 시트가 닿는 진행도를 계산.
        /// 그때부터 선형으로 움직이면 그 지점이 시트 윗변에 계속 붙어 있음
        /// </summary>
        private float GetContactProgress(FollowTarget lead, float raisedEdge)
        {
            float travel = Mathf.Abs(_shownY - _hiddenY);
            if (travel <= 0f || Mathf.Approximately(lead.RaisedScale, 0f)) return 0f;

            RectTransform target = lead.Target;
            float edgeInParent = GetEdgeInAnchorSpace(target, raisedEdge, out float scale);
            float pointOnTarget = (edgeInParent - lead.GetRaisedY(edgeInParent)) / lead.RaisedScale;
            float loweredPoint = lead.LoweredPosition.y + pointOnTarget * lead.LoweredScaleY;

            float remaining = (edgeInParent - loweredPoint) * scale;
            return Mathf.Clamp(1f - remaining / travel, 0f, MAX_CONTACT_PROGRESS);
        }

        /// <summary>
        /// 시트의 부모 기준 높이를 대상의 앵커 좌표로 변환
        /// </summary>
        private float GetEdgeInAnchorSpace(RectTransform target, float edge, out float scale)
        {
            GetSpaceTransform(target.parent, out float offset, out scale);
            float anchorOffset = target.localPosition.y - target.anchoredPosition.y;
            return (edge - offset) / scale - anchorOffset;
        }

        private void ApplyReplacement(CoverReplacement item, float progress, float edge)
        {
            RectTransform covered = item.Covered;
            GetSpaceTransform(covered, out float offset, out float scale);
            bool isCovered = progress > 0f && edge >= offset + covered.rect.yMax * scale;
            if (item.IsCovered == isCovered) return;
            item.IsCovered = isCovered;

            if (item.SlideHandle.IsActive()) item.SlideHandle.Cancel();
            item.SlideHandle = LMotion.Create(item.Replacement.anchoredPosition.x, isCovered ? item.InsideX : item.OutsideX, SLIDE_DURATION)
                .WithEase(Ease.OutCubic)
                .Bind(item, static (x, state) => state.SetX(x))
                .AddTo(this);
        }

        /// <summary>
        /// 시트의 부모를 기준으로 한 세로 위치와 배율.
        /// 화면이 열릴 때 전체 스케일이 0이 될 수 있어 월드 좌표 대신 로컬 값을 누적
        /// </summary>
        private void GetSpaceTransform(Transform from, out float offset, out float scale)
        {
            offset = 0f;
            scale = 1f;
            for (Transform current = from; current != null && current != _space; current = current.parent)
            {
                float localScale = current.localScale.y;
                offset = current.localPosition.y + offset * localScale;
                scale *= localScale;
            }
        }
    }
}
