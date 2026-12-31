using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class QuickSellPanelPresenter : IStartable, IDisposable, ISession, IMessageHandler<QuickSellCompleteEvent>
    {
        SessionType ISession.SessionType => SessionType.QuickSellPanel;
        bool ISession.CanGoBack => true;
        private readonly QuickSellPanelView _view;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly CompositeDisposable _disposables = new();
        private readonly ISubscriber<QuickSellCompleteEvent> _quickSellCompleteSubscriber;
        private readonly Sprite[] _runeSpriteBuffer = new Sprite[Weapon.MaxRuneSlotCount];
        private readonly SessionNavigationService _sessionNavigationService;
        private CancellationTokenSource _loadCts;
        [Inject]
        public QuickSellPanelPresenter(
            QuickSellPanelView view,
            WeaponSpriteLoader weaponSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            ISubscriber<QuickSellCompleteEvent> quickSellCompleteSubscriber,
            SessionNavigationService sessionNavigationService
        )
        {
            _view = view;
            _weaponSpriteLoader = weaponSpriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _quickSellCompleteSubscriber = quickSellCompleteSubscriber;
            _sessionNavigationService = sessionNavigationService;

            _quickSellCompleteSubscriber.Subscribe(this).AddTo(_disposables);
            _view.OnConfirmClickAsObservable().Subscribe
            (
                this, static (_, self) =>
                {
                    if (self._sessionNavigationService.TryPopSession()) self.OnBack();
                }
            ).AddTo(_disposables);
        }

        public void Start() { }
        public bool OnBack()
        {
            _view.Hide();
            return true;
        }
        public void Dispose()
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
            _disposables.Dispose();
            _disposables.Clear();
        }

        public void Handle(QuickSellCompleteEvent e)
        {
            _sessionNavigationService.PushSession(this);
            _view.Show();
            HandleAsync(e).Forget();
        }

        private async UniTaskVoid HandleAsync(QuickSellCompleteEvent e)
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = new CancellationTokenSource();
            CancellationToken ct = _loadCts.Token;

            try
            {
                Sprite weaponSprite = e.WeaponId != 0u
                    ? await _weaponSpriteLoader.GetSprite(e.WeaponId, ct)
                    : null;

                int validRuneCount = 0;
                if (e.RuneIds != null)
                {
                    int maxCount = Mathf.Min(e.RuneIds.Length, _runeSpriteBuffer.Length);
                    for (int i = 0; i < maxCount; i++)
                    {
                        uint runeId = e.RuneIds[i];
                        if (runeId == 0u) continue;

                        Sprite runeSprite = await _runeSpriteLoader.GetSprite(runeId, ct);
                        if (ct.IsCancellationRequested) return;
                        _runeSpriteBuffer[validRuneCount++] = runeSprite;
                    }
                }

                if (ct.IsCancellationRequested) return;

                _view.SetData(
                    weaponName: e.DisplayName,
                    weaponImage: weaponSprite,
                    runeImages: _runeSpriteBuffer,
                    sellPrice: e.SellPrice,
                    accumulatedCost: e.AccumulatedCost,
                    benefit: e.Profit,
                    bestEnhance: e.BestProfitTime,
                    bestBenefit: e.BestProfit,
                    runeCount: validRuneCount
                );
                _view.Show();
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}