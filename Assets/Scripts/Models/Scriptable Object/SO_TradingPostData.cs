using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    /// <summary>
    /// 교역소(경매/흥정) 전용 상점 정보 에셋. 테스트 편의를 위한 타이머 배율을 추가로 제공합니다.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_TradingPostData_", menuName = "Scriptable Objects/Shop/SO_TradingPostData")]
    public class SO_TradingPostData : SO_ShopData
    {
        [Header("교역소 타이머 배율 (테스트용)")]
        [Tooltip("경매 마감, 입찰 쿨다운, 흥정 방문/체류 시간에 곱해지는 배율 (1 = 정상, 0.01 = 100배속)")]
        [Range(0.005f, 10f)]
        [SerializeField] private float _timerScale = 1f;

        public float TimerScale
        {
            get
            {
#if UNITY_EDITOR
                return _timerScale > 0f ? _timerScale : 1f;
#else
                return 1f;
#endif
            }
        }
    }
}
