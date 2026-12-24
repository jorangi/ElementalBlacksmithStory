using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public class MoneyView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _moneyText;
        private ulong _currentMoney;
        private CancellationTokenSource _cts;


        public async UniTaskVoid SetMoney(ulong targetMoney)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            double startMoney = _currentMoney;
            double endMoney = targetMoney;
            float duration = 0.5f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (token.IsCancellationRequested) return;

                elapsed += Time.deltaTime;
                double t = Mathf.Clamp01(elapsed / duration);

                _currentMoney = (ulong)(startMoney + (endMoney - startMoney) * t);
                _moneyText.SetText(CurrencyFormatHelper.FormatGoldWithIcon(_currentMoney, CurrencyFormatHelper.COMPACT_COIN_ICON_PREFIX));

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            _currentMoney = targetMoney;
            _moneyText.SetText(CurrencyFormatHelper.FormatGoldWithIcon(_currentMoney, CurrencyFormatHelper.COMPACT_COIN_ICON_PREFIX));
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}
