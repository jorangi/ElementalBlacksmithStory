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
    public class WeaponCodexGridPresenter : IDisposable
    {
        private readonly WeaponCodexGridView _view;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly WeaponCodexGraphService _graphService;
        private readonly RecipeUnlockService _recipeUnlockService;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly ForgeManager _forgeManager;
        private readonly WeaponSpriteLoader _spriteLoader;

        private readonly List<CodexGridSlotEntry> _entryBuffer = new(80);
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<uint> _onWeaponSelected = new();

        public bool IsVisible => _view != null && _view.IsVisible;
        public Observable<uint> OnWeaponSelected => _onWeaponSelected;

        [Inject]
        public WeaponCodexGridPresenter(
            WeaponCodexGridView view,
            SO_WeaponDatabase weaponDatabase,
            WeaponCodexGraphService graphService,
            RecipeUnlockService recipeUnlockService,
            EquipmentInventory equipmentInventory,
            ForgeManager forgeManager,
            WeaponSpriteLoader spriteLoader)
        {
            _view = view;
            _weaponDatabase = weaponDatabase;
            _graphService = graphService;
            _recipeUnlockService = recipeUnlockService;
            _equipmentInventory = equipmentInventory;
            _forgeManager = forgeManager;
            _spriteLoader = spriteLoader;

            if (_view != null)
            {
                _view.OnSlotClicked
                    .Subscribe(this, static (weaponId, self) =>
                    {
                        if (weaponId != 0)
                        {
                            self._onWeaponSelected.OnNext(weaponId);
                        }
                    })
                    .AddTo(_disposables);
            }
        }

        public void Show()
        {
            if (_view == null) return;

            _view.Show();
            Refresh();
        }

        public void Hide()
        {
            if (_view != null)
            {
                _view.Hide();
            }
        }

        public void Refresh()
        {
            if (_view == null || _weaponDatabase == null || _weaponDatabase.Items == null) return;

            RefreshAsync(_view.destroyCancellationToken).Forget();
        }

        private async UniTaskVoid RefreshAsync(CancellationToken ct)
        {
            var items = _weaponDatabase.Items;
            uint currentAnvilWeaponId = _forgeManager != null && _forgeManager.CurrentWeapon != null
                ? _forgeManager.CurrentWeapon.WeaponId
                : 0u;

            _entryBuffer.Clear();
            int numbering = 0;
            int unlockedCount = 0;

            for (int i = 0; i < items.Count; i++)
            {
                SO_WeaponData weapon = items[i];
                if (weapon == null) continue;

                Sprite sprite = _spriteLoader != null
                    ? await _spriteLoader.GetSprite(weapon.Id, ct)
                    : null;

                if (ct.IsCancellationRequested) return;

                numbering++;
                bool isUnlocked = IsWeaponUnlocked(weapon.Id, currentAnvilWeaponId);
                if (isUnlocked)
                {
                    unlockedCount++;
                }

                bool isSelected = currentAnvilWeaponId != 0 && weapon.Id == currentAnvilWeaponId;
                CodexNodeRenderInfo nodeInfo = new CodexNodeRenderInfo(weapon, sprite, isUnlocked, isSelected);
                _entryBuffer.Add(new CodexGridSlotEntry(nodeInfo, numbering));
            }

            _view.Render(_entryBuffer, unlockedCount, numbering);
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
            _disposables.Dispose();
            _onWeaponSelected.Dispose();
        }
    }
}
