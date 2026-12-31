using UnityEngine;
using Screen = UnityEngine.Device.Screen;

/// <summary>
/// 노치, 아일랜드 등 화면 상단의 가려지는 영역만큼 자신을 아래로 내리는 컴포넌트.
/// 상단에 고정된 UI를 묶은 부모에 붙이며, 부모는 세로로 늘어나는(stretch) 앵커여야 화면 크기 변화를 감지함
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaTopOffset : MonoBehaviour
{
    private RectTransform _rect;
    private RectTransform _canvasRect;
    private float _baseY;

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _baseY = _rect.anchoredPosition.y;
    }

    private void OnEnable()
    {
        Canvas canvas = GetComponentInParent<Canvas>(true);
        _canvasRect = canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
        Apply();
    }

    // 해상도 변경, 폴드 접기/펼치기, 캔버스 배율 변경 시 자동 호출
    private void OnRectTransformDimensionsChange()
    {
        Apply();
    }

    private void Apply()
    {
        // Awake 이전에도 호출될 수 있음
        if (_rect == null || _canvasRect == null) return;

        float inset = CalculateTopInset(Screen.safeArea, Screen.height, _canvasRect.rect.height);
        Vector2 position = _rect.anchoredPosition;
        float targetY = _baseY - inset;
        if (Mathf.Approximately(position.y, targetY)) return;

        position.y = targetY;
        _rect.anchoredPosition = position;
    }

    /// <summary>
    /// 상단의 가려지는 높이를 캔버스 단위로 계산
    /// </summary>
    /// <param name="safeArea">안전 영역 (픽셀)</param>
    /// <param name="screenHeight">화면 높이 (픽셀)</param>
    /// <param name="canvasHeight">캔버스 높이 (캔버스 단위)</param>
    public static float CalculateTopInset(in Rect safeArea, int screenHeight, float canvasHeight)
    {
        if (screenHeight <= 0) return 0f;
        return Mathf.Max(0f, screenHeight - safeArea.yMax) / screenHeight * canvasHeight;
    }
}
