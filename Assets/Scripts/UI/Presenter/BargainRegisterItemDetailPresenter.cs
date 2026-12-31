using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    public class BargainRegisterItemDetailPresenter : IDisposable
    {
        private readonly BargainRegisterItemDetailView _view;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoade;
        private readonly IPublisher<RegisterBargainItemEvent> _registerEventPublisher;
        private readonly CompositeDisposable _disposables = new();
        private IShopItem _cachedItem = null;
        private uint _registerAmount = 0;

        [Inject]
        public BargainRegisterItemDetailPresenter(
            BargainRegisterItemDetailView view,
            WeaponSpriteLoader weaponSpriteLoader,
            MaterialSpriteLoader materialSpriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            IPublisher<RegisterBargainItemEvent> registerEventPublisher
            )
        {
            _view = view;
            _weaponSpriteLoader = weaponSpriteLoader;
            _materialSpriteLoader = materialSpriteLoader;
            _runeSpriteLoade = runeSpriteLoader;
            _registerEventPublisher = registerEventPublisher;
            _view.OnIncreaseButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._cachedItem == null) return;
                    self._registerAmount = self._registerAmount + 1 > (uint)self._cachedItem.Count
                        ? 1u
                        : Math.Clamp(self._registerAmount + 1, 0u, (uint)self._cachedItem.Count);
                    self._view.SetRegisterAmount(self._registerAmount);
                    self._registerEventPublisher.Publish(new RegisterBargainItemEvent
                    {
                        _itemId = self._cachedItem.Id,
                        _amount = self._registerAmount
                    });
                }).AddTo(_disposables);
            _view.OnDecreaseButtonAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(20))
                .Subscribe(this, static (_, self) =>
                {
                    if (self._cachedItem == null) return;
                    self._registerAmount = self._registerAmount > 0
                        ? Math.Clamp(self._registerAmount - 1, 0u, (uint)self._cachedItem.Count)
                        : 0u;
                    self._view.SetRegisterAmount(self._registerAmount);
                    self._registerEventPublisher.Publish(new RegisterBargainItemEvent
                    {
                        _itemId = self._cachedItem.Id,
                        _amount = self._registerAmount
                    });
                }).AddTo(_disposables);
            _view.OnAmountChangedAsObservable()
                .Subscribe(this, static (amount, self) =>
                {
                    if (self._cachedItem == null) return;
                    self._registerAmount = Math.Clamp(amount, 0u, (uint)self._cachedItem.Count);
                    self._view.SetRegisterAmount(self._registerAmount);
                    self._registerEventPublisher.Publish(new RegisterBargainItemEvent
                    {
                        _itemId = self._cachedItem.Id,
                        _amount = self._registerAmount
                    });
                }).AddTo(_disposables);
        }
        public async UniTask SetData(IShopItem item, CancellationToken ct = default)
        {
            if (item == null) return;
            _cachedItem = item;
            _registerAmount = item.Count > 0 ? 1u : 0u;
            _view.SetRegisterAmount(_registerAmount);
            Sprite sprite = null;
            try
            {
                switch (ItemIdHelper.GetCategory(item.ItemId))
                {
                    case ItemCategory.Weapon:
                        sprite = await _weaponSpriteLoader.GetSprite(item.ItemId);
                        break;
                    case ItemCategory.Material:
                        sprite = await _materialSpriteLoader.GetSprite(item.ItemId);
                        break;
                    case ItemCategory.Rune:
                        sprite = await _runeSpriteLoade.GetSprite(item.ItemId);
                        break;
                    default:
                        Debug.LogWarning($"[BargainRegisterItemDetailPresenter] 해당 카테고리에 대한 스프라이트가 존재하지 않습니다. {ItemIdHelper.GetCategory(item.ItemId)}");
                        break;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Debug.LogError($"[BargainRegisterItemDetailPresenter] {e.Message}");
            }
            _view.SetData(item.Name, sprite);
        }
        public void Clear()
        {
            _cachedItem = null;
            _registerAmount = 0;
            _view.SetEmptyState(true);
        }
        public void ClearIfSelected(uint itemId)
        {
            if (_cachedItem != null && _cachedItem.Id == itemId)
            {
                Clear();
            }
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}