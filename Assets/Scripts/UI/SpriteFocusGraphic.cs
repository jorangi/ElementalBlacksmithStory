using ElementalBlacksmithStory.Data;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 스프라이트의 일부 영역만 그리는 UI 그래픽.
    /// 영역 밖은 메시에 포함하지 않으므로 마스크 없이도 Rect 밖으로 넘치지 않음
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SpriteFocusGraphic : MaskableGraphic
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private SpriteFocus _focus = new(0.5f, 0f, 1f);

        // 스프라이트 픽셀 좌표를 UV로 바꾸는 값. 아틀라스에서 회전되거나 여백이 잘린 스프라이트도 처리
        private Vector2 _uvOrigin;
        private Vector2 _uvPerPixelX;
        private Vector2 _uvPerPixelY;
        private Rect _drawablePixels;
        private Sprite _mappedSprite;

        public override Texture mainTexture => _sprite != null ? _sprite.texture : s_WhiteTexture;

        public void SetSprite(Sprite sprite, in SpriteFocus focus)
        {
            _sprite = sprite;
            _focus = focus;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_sprite == null || !EnsureUvMapping()) return;

            Rect target = GetPixelAdjustedRect();
            if (target.width <= 0f || target.height <= 0f) return;

            Vector2 spriteSize = _sprite.rect.size;
            float focusWidth = Mathf.Max(1f, _focus.Width * spriteSize.x);
            float unitsPerPixel = target.width / focusWidth;
            float focusLeft = _focus.CenterX * spriteSize.x - focusWidth * 0.5f;
            float focusTop = (1f - _focus.Top) * spriteSize.y;
            float focusBottom = focusTop - target.height / unitsPerPixel;

            // 스프라이트에 실제로 있는 부분만 그려 아틀라스의 옆 그림이 비치지 않도록 함
            float xMin = Mathf.Max(focusLeft, _drawablePixels.xMin);
            float xMax = Mathf.Min(focusLeft + focusWidth, _drawablePixels.xMax);
            float yMin = Mathf.Max(focusBottom, _drawablePixels.yMin);
            float yMax = Mathf.Min(focusTop, _drawablePixels.yMax);
            if (xMin >= xMax || yMin >= yMax) return;

            float left = target.xMin + (xMin - focusLeft) * unitsPerPixel;
            float right = target.xMin + (xMax - focusLeft) * unitsPerPixel;
            float bottom = target.yMin + (yMin - focusBottom) * unitsPerPixel;
            float top = target.yMin + (yMax - focusBottom) * unitsPerPixel;

            Color32 vertexColor = color;
            vh.AddVert(new Vector3(left, bottom), vertexColor, ToUv(xMin, yMin));
            vh.AddVert(new Vector3(left, top), vertexColor, ToUv(xMin, yMax));
            vh.AddVert(new Vector3(right, top), vertexColor, ToUv(xMax, yMax));
            vh.AddVert(new Vector3(right, bottom), vertexColor, ToUv(xMax, yMin));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        private Vector4 ToUv(float pixelX, float pixelY)
        {
            return _uvOrigin + _uvPerPixelX * pixelX + _uvPerPixelY * pixelY;
        }

        /// <summary>
        /// 스프라이트 메시의 정점과 UV에서 좌표 변환 값을 구함 (스프라이트가 바뀔 때만 계산)
        /// </summary>
        private bool EnsureUvMapping()
        {
            if (_mappedSprite == _sprite) return true;

            Vector2[] vertices = _sprite.vertices;
            Vector2[] uvs = _sprite.uv;
            if (vertices.Length < 3) return false;

            float pixelsPerUnit = _sprite.pixelsPerUnit;
            Vector2 pivot = _sprite.pivot;
            Vector2 min = vertices[0];
            Vector2 max = vertices[0];
            for (int i = 1; i < vertices.Length; i++)
            {
                min = Vector2.Min(min, vertices[i]);
                max = Vector2.Max(max, vertices[i]);
            }

            // 오차를 줄이기 위해 첫 정점에서 가장 먼 정점과, 그 둘이 이루는 넓이가 가장 큰 정점을 사용
            int second = 0;
            float farthest = 0f;
            for (int i = 1; i < vertices.Length; i++)
            {
                float distance = (vertices[i] - vertices[0]).sqrMagnitude;
                if (distance <= farthest) continue;
                farthest = distance;
                second = i;
            }

            Vector2 a = (vertices[second] - vertices[0]) * pixelsPerUnit;
            int third = 0;
            float determinant = 0f;
            for (int i = 1; i < vertices.Length; i++)
            {
                Vector2 candidate = (vertices[i] - vertices[0]) * pixelsPerUnit;
                float cross = a.x * candidate.y - a.y * candidate.x;
                if (Mathf.Abs(cross) <= Mathf.Abs(determinant)) continue;
                determinant = cross;
                third = i;
            }
            if (Mathf.Approximately(determinant, 0f)) return false;

            Vector2 b = (vertices[third] - vertices[0]) * pixelsPerUnit;
            Vector2 uvA = uvs[second] - uvs[0];
            Vector2 uvB = uvs[third] - uvs[0];
            _uvPerPixelX = (uvA * b.y - uvB * a.y) / determinant;
            _uvPerPixelY = (uvB * a.x - uvA * b.x) / determinant;

            Vector2 firstPixel = vertices[0] * pixelsPerUnit + pivot;
            _uvOrigin = uvs[0] - _uvPerPixelX * firstPixel.x - _uvPerPixelY * firstPixel.y;
            _drawablePixels = Rect.MinMaxRect(
                min.x * pixelsPerUnit + pivot.x,
                min.y * pixelsPerUnit + pivot.y,
                max.x * pixelsPerUnit + pivot.x,
                max.y * pixelsPerUnit + pivot.y);
            _mappedSprite = _sprite;
            return true;
        }
    }
}
