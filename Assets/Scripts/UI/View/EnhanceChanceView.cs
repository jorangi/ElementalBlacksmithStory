using System;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    [Obsolete("ForgeView로 통합됨")]
    public class EnhanceChanceView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI chanceText;
        private CancellationTokenSource _cts;
        private float _defaultY = 0f;
        private const float TARGET_SHOW_Y = 429.1f;

        private void Awake()
        {
            if (chanceText != null)
            {
                _defaultY = chanceText.rectTransform.anchoredPosition.y;
            }
        }

        public void SetChance(float chance, ulong cost)
        {
            if (chance < 0f)
            {
                chanceText.SetText(
                    ZString.Format("??% <size=\"40%\">(-{0} <sprite name=\"CoinSack\">)</size>",
                    CurrencyFormatHelper.FormatKoreanUnit(cost)));
                return;
            }

            chanceText.SetText(
                ZString.Format("{0:F2}% <size=\"40%\">(-{1} <sprite name=\"CoinSack\">)</size>",
                chance * 100.0f,
                CurrencyFormatHelper.FormatKoreanUnit(cost)));
        }

        private const float ANIM_DURATION = 0.25f;

        /// <summary>
        /// 확률 텍스트 보이게/올라가게 하는 애니메이션 (목표 Y: 429.1)
        /// </summary>
        public async UniTaskVoid ShowingChanceAnimation()
        {
            if (chanceText == null) return;

            _cts?.Cancel();
            _cts?.Dispose();

            _cts = new();
            var token = _cts.Token;
            var rect = chanceText.rectTransform;

            float startY = rect.anchoredPosition.y;
            float elapsed = 0f;

            while (elapsed < ANIM_DURATION)
            {
                if (token.IsCancellationRequested) return;
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ANIM_DURATION);
                float ease = 1f - Mathf.Pow(1f - t, 3);
                float currentY = Mathf.LerpUnclamped(startY, TARGET_SHOW_Y, ease);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, currentY);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, TARGET_SHOW_Y);
        }

        /// <summary>
        /// 확률 텍스트 숨기게/원위치로 내리는 애니메이션
        /// </summary>
        public async UniTaskVoid HidingChanceAnimation()
        {
            if (chanceText == null) return;

            _cts?.Cancel();
            _cts?.Dispose();

            _cts = new();
            var token = _cts.Token;
            var rect = chanceText.rectTransform;

            float startY = rect.anchoredPosition.y;
            float elapsed = 0f;

            while (elapsed < ANIM_DURATION)
            {
                if (token.IsCancellationRequested) return;
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ANIM_DURATION);
                float ease = 1f - Mathf.Pow(1f - t, 3);
                float currentY = Mathf.LerpUnclamped(startY, _defaultY, ease);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, currentY);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, _defaultY);
        }

        /// <summary>
        /// 드래그 등으로 Y 위치를 실시간 동기화
        /// </summary>
        public void SyncYPosition(float y)
        {
            if (chanceText != null)
            {
                chanceText.rectTransform.anchoredPosition = new Vector2(chanceText.rectTransform.anchoredPosition.x, y);
            }
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}