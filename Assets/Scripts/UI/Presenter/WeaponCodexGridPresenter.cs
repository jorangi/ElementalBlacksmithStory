using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using R3;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 무기 도감 목록 페이지
    /// </summary>
    public class WeaponCodexGridPresenter : IDisposable, ISession, IVirtualScrollAdapter
    {
        private readonly WeaponCodexGridView _view;
        private readonly WeaponCodexDetailView _codexView;
        private readonly WeaponCodexDetailPresenter _detailPresenter;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly WeaponCodexGraphService _graphService;
        private readonly RecipeUnlockService _recipeUnlockService;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly ForgeManager _forgeManager;
        private readonly WeaponSpriteLoader _spriteLoader;
        private readonly SessionNavigationService _sessionNavigationService;

        private readonly List<SO_WeaponData> _weapons = new(80);
        private readonly List<WeaponCodexGridSlotView> _slotViews = new(40);
        private readonly List<int> _slotBindVersions = new(40);
        private readonly CompositeDisposable _disposables = new();

        private uint _currentAnvilWeaponId;

        public bool IsVisible => _codexView != null && _codexView.IsVisible;
        public SessionType SessionType => SessionType.Codex;
        public bool CanGoBack => true;
        public int ItemCount => _weapons.Count;

        [Inject]
        public WeaponCodexGridPresenter(
            WeaponCodexGridView view,
            WeaponCodexDetailView codexView,
            WeaponCodexDetailPresenter detailPresenter,
            SO_WeaponDatabase weaponDatabase,
            WeaponCodexGraphService graphService,
            RecipeUnlockService recipeUnlockService,
            EquipmentInventory equipmentInventory,
            ForgeManager forgeManager,
            WeaponSpriteLoader spriteLoader,
            SessionNavigationService sessionNavigationService
        )
        {
            _view = view;
            _codexView = codexView;
            _detailPresenter = detailPresenter;
            _weaponDatabase = weaponDatabase;
            _graphService = graphService;
            _recipeUnlockService = recipeUnlockService;
            _equipmentInventory = equipmentInventory;
            _forgeManager = forgeManager;
            _spriteLoader = spriteLoader;
            _sessionNavigationService = sessionNavigationService;

            if (_detailPresenter != null)
            {
                _detailPresenter.OnClosed
                    .Subscribe(this, static (_, self) => self.OnDetailClosed())
                    .AddTo(_disposables);
            }
        }

        public void Toggle()
        {
            if (IsVisible) OnBackOrCloseClicked();
            else Show();
        }

        public void Show()
        {
            if (_view == null || _codexView == null) return;

            bool wasVisible = IsVisible;
            _codexView.Show();
            _codexView.HideDetail();
            _codexView.ApplyDefaultTheme();
            _view.Show();
            Refresh(resetScroll: !wasVisible);

            if (!wasVisible)
            {
                _sessionNavigationService.PushSession(this);
            }
        }

        public bool OnBack()
        {
            if (_view != null)
            {
                _view.Hide();
            }

            if (_codexView != null)
            {
                _codexView.Hide();
            }

            return true;
        }

        private void OpenDetail(uint weaponId)
        {
            if (weaponId == 0 || _detailPresenter == null) return;

            if (_view != null)
            {
                _view.Hide();
            }

            _detailPresenter.Show(weaponId);
        }

        private void OnDetailClosed()
        {
            if (_view == null || !IsVisible) return;

            _view.Show();
            Refresh(resetScroll: false);
        }

        private void OnBackOrCloseClicked()
        {
            if (!_sessionNavigationService.TryPopSession())
            {
                OnBack();
            }
        }

        public void Refresh(bool resetScroll = false)
        {
            if (_view == null || _weaponDatabase == null || _weaponDatabase.Items == null) return;

            var items = _weaponDatabase.Items;
            _currentAnvilWeaponId = _forgeManager != null && _forgeManager.CurrentWeapon != null
                ? _forgeManager.CurrentWeapon.WeaponId
                : 0u;

            _weapons.Clear();
            int unlockedCount = 0;

            for (int i = 0; i < items.Count; i++)
            {
                SO_WeaponData weapon = items[i];
                if (weapon == null) continue;

                _weapons.Add(weapon);
                if (IsWeaponUnlocked(weapon.Id, _currentAnvilWeaponId))
                {
                    unlockedCount++;
                }
            }

            _view.SetProgress(unlockedCount, _weapons.Count);
            if (!_view.IsVisible) return;

            _view.InitializeGrid(this);
            _view.RefreshGrid(resetScroll);
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            var slot = slotObject != null ? slotObject.GetComponent<WeaponCodexGridSlotView>() : null;
            if (slot != null)
            {
                slot.OnClicked
                    .Subscribe(this, static (weaponId, self) => self.OpenDetail(weaponId))
                    .AddTo(_disposables);
            }

            while (_slotViews.Count <= slotIndex)
            {
                _slotViews.Add(null);
                _slotBindVersions.Add(0);
            }

            _slotViews[slotIndex] = slot;
            _slotBindVersions[slotIndex] = 0;
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_slotViews.Count || (uint)dataIndex >= (uint)_weapons.Count) return;

            WeaponCodexGridSlotView slot = _slotViews[slotIndex];
            if (slot == null) return;

            SO_WeaponData weapon = _weapons[dataIndex];
            int numbering = dataIndex + 1;
            bool isUnlocked = IsWeaponUnlocked(weapon.Id, _currentAnvilWeaponId);
            bool isSelected = _currentAnvilWeaponId != 0 && weapon.Id == _currentAnvilWeaponId;
            int bindVersion = ++_slotBindVersions[slotIndex];

            Sprite sprite = null;
            bool cached = _spriteLoader == null || _spriteLoader.TryGetCachedSprite(weapon.Id, out sprite);

            var nodeInfo = new CodexNodeRenderInfo(weapon, sprite, isUnlocked, isSelected);
            slot.SetData(new CodexGridSlotEntry(nodeInfo, numbering));

            if (!cached)
            {
                LoadMissingSpriteAsync(slotIndex, slot, weapon, numbering, isUnlocked, isSelected, bindVersion, _view.destroyCancellationToken).Forget();
            }
        }

        private async UniTaskVoid LoadMissingSpriteAsync(
            int slotIndex,
            WeaponCodexGridSlotView slot,
            SO_WeaponData weapon,
            int numbering,
            bool isUnlocked,
            bool isSelected,
            int bindVersion,
            CancellationToken ct)
        {
            try
            {
                Sprite sprite = await _spriteLoader.GetSprite(weapon.Id, ct);
                if (ct.IsCancellationRequested || slot == null) return;
                if ((uint)slotIndex >= (uint)_slotBindVersions.Count || _slotBindVersions[slotIndex] != bindVersion) return;

                var nodeInfo = new CodexNodeRenderInfo(weapon, sprite, isUnlocked, isSelected);
                slot.SetData(new CodexGridSlotEntry(nodeInfo, numbering));
            }
            catch (OperationCanceledException) { }
        }

        private bool IsWeaponUnlocked(uint weaponId, uint currentAnvilWeaponId)
        {
            if (currentAnvilWeaponId != 0 && currentAnvilWeaponId == weaponId)
            {
                return true;
            }

            if (_equipmentInventory != null && _equipmentInventory.GetCountByWeaponId(weaponId) > 0)
            {
                return true;
            }

            if (_graphService == null)
            {
                return false;
            }

            IReadOnlyList<SO_CraftRecipe> incoming = _graphService.GetIncomingRecipes(weaponId);
            if (incoming == null || incoming.Count == 0)
            {
                return true;
            }

            if (_recipeUnlockService == null)
            {
                return false;
            }

            for (int i = 0; i < incoming.Count; i++)
            {
                SO_CraftRecipe recipe = incoming[i];
                if (recipe != null && _recipeUnlockService.IsUnlocked(recipe.Id))
                {
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            _slotViews.Clear();
            _slotBindVersions.Clear();
            _disposables.Dispose();
        }
    }
}
