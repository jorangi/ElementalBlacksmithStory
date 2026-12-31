#ifndef CARD_PERSPECTIVE_INCLUDED
#define CARD_PERSPECTIVE_INCLUDED

#include "UnityCG.cginc"

float _ViewDistance;

// 직교 카메라에서도 회전한 UI가 원근감 있게 보이도록 변환. 소실점은 화면 중앙
// UI 정점은 캔버스 좌표로 들어오므로 z가 캔버스 평면에서 떨어진 깊이가 됨
// 깊이는 w에만 반영하고 위치는 평면에 두어, 회전한 카드가 카메라 근평면에 잘리지 않음
float4 CardObjectToClipPos(float4 vertex)
{
    float perspective = max(0.1, 1.0 + vertex.z / _ViewDistance);
    float4 clipPos = UnityObjectToClipPos(float4(vertex.xy, 0.0, 1.0));
    clipPos.zw *= perspective;
    return clipPos;
}

#endif
