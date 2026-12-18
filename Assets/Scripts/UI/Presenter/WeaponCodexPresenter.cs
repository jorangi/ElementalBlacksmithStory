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
    /// 무기 도감 상세 패널의 표시 제어 및 하단 로컬 트리 연동
    /// </summary>
    public class WeaponCodexPresenter : IDisposable, ISession
    {
        private readonly WeaponCodexView _view;
        private readonly WeaponCodexGridPresenter _gridPresenter;
        private readonly WeaponCodexTreePresenter _treePresenter;
        private readonly WeaponCodexGraphService _graphService;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly RecipeUnlockService _recipeUnlockService;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly ForgeManager _forgeManager;
        private readonly WeaponSpriteLoader _spriteLoader;

        private readonly CompositeDisposable _disposables = new();
        private uint _currentWeaponId;

        public bool IsVisible => _view != null && _view.IsVisible;
        public uint CurrentWeaponId => _currentWeaponId;

        public SessionType SessionType => SessionType.Codex;
        public bool CanGoBack => true;

        private readonly SessionNavigationService _sessionNavigationService;
        [Inject]
        public WeaponCodexPresenter(
            WeaponCodexView view,
            WeaponCodexGridPresenter gridPresenter,
            WeaponCodexTreePresenter treePresenter,
            WeaponCodexGraphService graphService,
            SO_WeaponDatabase weaponDatabase,
            RecipeUnlockService recipeUnlockService,
            EquipmentInventory equipmentInventory,
            ForgeManager forgeManager,
            WeaponSpriteLoader spriteLoader,
            SessionNavigationService sessionNavigationService
            )
        {
            _view = view;
            _gridPresenter = gridPresenter;
            _treePresenter = treePresenter;
            _graphService = graphService;
            _weaponDatabase = weaponDatabase;
            _recipeUnlockService = recipeUnlockService;
            _equipmentInventory = equipmentInventory;
            _forgeManager = forgeManager;
            _spriteLoader = spriteLoader;
            _sessionNavigationService = sessionNavigationService;

            _gridPresenter?.OnWeaponSelected
                    .Subscribe(this, static (weaponId, self) => self.ShowWeapon(weaponId))
                    .AddTo(_disposables);

            _treePresenter?.OnWeaponSelected
                    .Subscribe(this, static (weaponId, self) => self.ShowWeapon(weaponId))
                    .AddTo(_disposables);

            if (_view != null)
            {
                _view.OnCloseClicked
                    .Subscribe(this, static (_, self) => self.OnBackOrCloseClicked())
                    .AddTo(_disposables);
            }
        }

        public void Show(uint weaponId = 0)
        {
            if (_view == null) return;

            bool wasVisible = IsVisible;
            _view.Show();
            if (!wasVisible)
            {
                _sessionNavigationService.PushSession(this);
            }

            if (weaponId != 0)
            {
                ShowWeapon(weaponId);
            }
            else if (_gridPresenter != null)
            {
                ShowGrid();
            }
            else
            {
                uint defaultId = ResolveDefaultWeaponId();
                if (defaultId != 0)
                {
                    ShowWeapon(defaultId);
                }
            }
        }

        public void ShowGrid()
        {
            if (_view == null) return;

            bool wasVisible = IsVisible;
            _view.Show();
            if (!wasVisible)
            {
                _sessionNavigationService.PushSession(this);
            }
            _view.HideDetail();
            _view.ApplyDefaultTheme();
            _gridPresenter?.Show();
        }

        public void Hide()
        {
            _gridPresenter?.Hide();
            if (_view != null)
            {
                _view.HideDetail();
                _view.Hide();
            }
        }

        public void Toggle(uint weaponId = 0)
        {
            if (IsVisible) OnBackOrCloseClicked();
            else Show(weaponId);
        }

        public void ShowWeapon(uint weaponId)
        {
            if (_view == null || _weaponDatabase == null) return;

            SO_WeaponData weaponData = _weaponDatabase.Get(weaponId);
            if (weaponData == null) return;

            _currentWeaponId = weaponId;

            _gridPresenter?.Hide();
            _view.ShowDetail();

            bool isUnlocked = IsWeaponUnlocked(weaponId);
            int numbering = GetWeaponNumbering(weaponId);

            _view.ApplyElementTheme(weaponData.elementTypes);
            _treePresenter?.ShowWeapon(weaponId);

            LoadAndSetWeaponInfoAsync(weaponId, numbering, weaponData.weaponName, isUnlocked, _view.destroyCancellationToken).Forget();
        }

        private async UniTaskVoid LoadAndSetWeaponInfoAsync(
            uint weaponId,
            int numbering,
            string displayName,
            bool isUnlocked,
            CancellationToken ct)
        {
            Sprite sprite = _spriteLoader != null
                ? await _spriteLoader.GetSprite(weaponId, ct)
                : null;
            if (ct.IsCancellationRequested || _currentWeaponId != weaponId || _view == null) return;

            _view.SetWeaponInfo(numbering, displayName, isUnlocked, sprite);
        }

        public bool OnBack()
        {
            if (_view != null && _view.IsDetailVisible && _gridPresenter != null)
            {
                ShowGrid();
                return false;
            }

            Hide();
            return true;
        }

        private void OnBackOrCloseClicked()
        {
            if (!_sessionNavigationService.TryPopSession())
            {
                OnBack();
            }
        }

        private uint ResolveDefaultWeaponId()
        {
            if (_forgeManager != null && _forgeManager.CurrentWeapon != null && _forgeManager.CurrentWeapon.WeaponId != 0)
            {
                return _forgeManager.CurrentWeapon.WeaponId;
            }

            if (_weaponDatabase != null && _weaponDatabase.Items != null)
            {
                var items = _weaponDatabase.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] != null)
                    {
                        return items[i].Id;
                    }
                }
            }

            return 0u;
        }

        private int GetWeaponNumbering(uint weaponId)
        {
            if (_weaponDatabase != null && _weaponDatabase.Items != null)
            {
                var items = _weaponDatabase.Items;
                int index = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] == null) continue;
                    index++;
                    if (items[i].Id == weaponId)
                    {
                        return index;
                    }
                }
            }

            return (int)(weaponId % 1000u);
        }

        private bool IsWeaponUnlocked(uint weaponId)
        {
            if (_forgeManager != null && _forgeManager.CurrentWeapon != null && _forgeManager.CurrentWeapon.WeaponId == weaponId)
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
        }
    }
}
