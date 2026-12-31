using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 용병 카드 한 장을 담당하는 Presenter. 카드마다 하나씩 만들고, 카드가 재사용되면 SetData로 용병만 교체
    /// </summary>
    public class MercenaryCardPresenter : IDisposable
    {
        private readonly MercenaryCardView _view;
        private readonly NPCStandingSpriteLoader _spriteLoader;
        private int _spriteRequestVersion;

        /// <summary>
        /// 현재 카드에 표시 중인 용병
        /// </summary>
        public MercenaryData Data { get; private set; }

        public MercenaryCardPresenter(MercenaryCardView view, NPCStandingSpriteLoader spriteLoader)
        {
            _view = view;
            _spriteLoader = spriteLoader;
        }

        /// <summary>
        /// 카드에 표시할 용병 설정
        /// </summary>
        /// <param name="data">용병 데이터</param>
        public void SetData(MercenaryData data)
        {
            Data = data;
            int requestVersion = ++_spriteRequestVersion;
            if (data == null) return;

            _view.SetName(data.Name);
            _view.SetLevel(data.Level);
            if (_spriteLoader.TryGetCachedSprite(data.Id, out Sprite cachedSprite))
            {
                _view.SetPortrait(cachedSprite, data.CardFocus);
                return;
            }

            _view.SetPortrait(null, data.CardFocus);
            LoadPortraitAsync(data, requestVersion, _view.destroyCancellationToken).Forget();
        }

        private async UniTaskVoid LoadPortraitAsync(MercenaryData data, int requestVersion, CancellationToken ct = default)
        {
            try
            {
                Sprite sprite = await _spriteLoader.GetSprite(data.Id, ct);
                ct.ThrowIfCancellationRequested();
                if (requestVersion != _spriteRequestVersion) return;
                _view.SetPortrait(sprite, data.CardFocus);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogError($"[MercenaryCardPresenter] {e.Message}");
            }
        }

        public void Dispose()
        {
            _spriteRequestVersion++;
        }
    }
}
