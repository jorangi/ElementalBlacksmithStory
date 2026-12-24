using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 도감 로컬 트리의 모든 베지어 연결선을 단일 메시로 그리는 UI 그래픽
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class WeaponCodexLineView : MaskableGraphic
    {
        private readonly struct LineSegment
        {
            public readonly Vector2 Start;
            public readonly Vector2 End;
            public readonly Vector2 CurveDirection;
            public readonly Color Color;

            public LineSegment(Vector2 start, Vector2 end, Vector2 curveDirection, Color color)
            {
                Start = start;
                End = end;
                CurveDirection = curveDirection;
                Color = color;
            }
        }

        [Header("선 스프라이트/색상")]
        [SerializeField] private Sprite lineSprite;
        [SerializeField] private Color defaultLineColor = new Color(0.76f, 0.64f, 0.45f, 0.85f);

        [Header("선 설정")]
        [SerializeField] private float thickness = 4f;
        [Range(2, 30)]
        [SerializeField] private int segments = 16;
        [Range(0.1f, 0.8f)]
        [SerializeField] private float handleRatio = 0.45f;

        private readonly List<LineSegment> _lines = new(16);
        private readonly List<Vector2> _sampleBuffer = new(32);

        public override Texture mainTexture
        {
            get
            {
                if (lineSprite != null)
                    return lineSprite.texture;
                if (material != null && material.mainTexture != null)
                    return material.mainTexture;
                return s_WhiteTexture;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
            SetMaterialDirty();
        }
#endif

        public void ClearLines()
        {
            _lines.Clear();
        }

        public void AddLine(Vector2 start, Vector2 end, Vector2 curveDirection)
        {
            _lines.Add(new LineSegment(start, end, curveDirection, defaultLineColor));
        }

        public void AddLine(Vector2 start, Vector2 end, Vector2 curveDirection, Color lineColor)
        {
            _lines.Add(new LineSegment(start, end, curveDirection, lineColor));
        }

        public void CommitLines()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_lines.Count == 0) return;

            float halfThickness = thickness * 0.5f;
            Vector4 uvRect = lineSprite != null
                ? DataUtility.GetOuterUV(lineSprite)
                : new Vector4(0f, 0f, 1f, 1f);

            for (int l = 0; l < _lines.Count; l++)
            {
                LineSegment seg = _lines[l];
                _sampleBuffer.Clear();

                Vector2 dir = seg.CurveDirection.sqrMagnitude > 0.0001f
                    ? seg.CurveDirection.normalized
                    : Vector2.right;

                float dist = Vector2.Distance(seg.Start, seg.End);
                float handleLen = dist * handleRatio;

                Vector2 p0 = seg.Start;
                Vector2 p1 = seg.Start + dir * handleLen;
                Vector2 p2 = seg.End - dir * handleLen;
                Vector2 p3 = seg.End;

                for (int i = 0; i <= segments; i++)
                {
                    float t = (float)i / segments;
                    _sampleBuffer.Add(EvaluateCubicBezier(p0, p1, p2, p3, t));
                }

                int baseVert = vh.currentVertCount;
                Color vertColor = seg.Color * color;

                for (int i = 0; i < _sampleBuffer.Count; i++)
                {
                    Vector2 tangent;
                    if (i < _sampleBuffer.Count - 1)
                    {
                        tangent = _sampleBuffer[i + 1] - _sampleBuffer[i];
                    }
                    else
                    {
                        tangent = _sampleBuffer[i] - _sampleBuffer[i - 1];
                    }

                    Vector2 normal = tangent.sqrMagnitude > 0.00001f
                        ? new Vector2(-tangent.y, tangent.x).normalized
                        : Vector2.up;

                    Vector2 v1 = _sampleBuffer[i] + normal * halfThickness;
                    Vector2 v2 = _sampleBuffer[i] - normal * halfThickness;
                    float t = (float)i / segments;
                    float u = Mathf.Lerp(uvRect.x, uvRect.z, t);

                    vh.AddVert(v1, vertColor, new Vector2(u, uvRect.w));
                    vh.AddVert(v2, vertColor, new Vector2(u, uvRect.y));

                    if (i > 0)
                    {
                        int idx = baseVert + (i - 1) * 2;
                        vh.AddTriangle(idx, idx + 1, idx + 2);
                        vh.AddTriangle(idx + 1, idx + 3, idx + 2);
                    }
                }
            }
        }

        private static Vector2 EvaluateCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            float uu = u * u;
            float tt = t * t;
            return (uu * u * p0) + (3f * uu * t * p1) + (3f * u * tt * p2) + (tt * t * p3);
        }
    }
}
