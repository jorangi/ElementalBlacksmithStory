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
    public class WeaponCodexDetailPresenter : IDisposable, ISession
    {
        private readonly WeaponCodexDetailView _view;
        private readonly WeaponCodexTreePresenter _treePresenter;
        private readonly WeaponCodexGraphService _graphService;
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly RecipeUnlockService _recipeUnlockService;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly ForgeManager _forgeManager;
        private readonly WeaponSpriteLoader _spriteLoader;
        private readonly SessionNavigationService _sessionNavigationService;

        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<Unit> _onClosed = new();
        private uint _currentWeaponId;

        public bool IsVisible => _view != null && _view.IsDetailVisible;
        public uint CurrentWeaponId => _currentWeaponId;
        public Observable<Unit> OnClosed => _onClosed;

        public SessionType SessionType => SessionType.CodexDetail;
        public bool CanGoBack => true;

        [Inject]
        public WeaponCodexDetailPresenter(
            WeaponCodexDetailView view,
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
            _treePresenter = treePresenter;
            _graphService = graphService;
            _weaponDatabase = weaponDatabase;
            _recipeUnlockService = recipeUnlockService;
            _equipmentInventory = equipmentInventory;
            _forgeManager = forgeManager;
            _spriteLoader = spriteLoader;
            _sessionNavigationService = sessionNavigationService;

            _treePresenter?.OnWeaponSelected
                    .Subscribe(this, static (weaponId, self) => self.Show(weaponId))
                    .AddTo(_disposables);
        }

        public void Show(uint weaponId)
        {
            if (_view == null || _weaponDatabase == null || weaponId == 0) return;

            SO_WeaponData weaponData = _weaponDatabase.Get(weaponId);
            if (weaponData == null) return;

            bool wasDetailVisible = _view.IsDetailVisible;
            _currentWeaponId = weaponId;

            _view.ShowDetail();
            if (!wasDetailVisible)
            {
                _sessionNavigationService.PushSession(this);
            }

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
            if (_view != null)
            {
                _view.HideDetail();
                _view.ApplyDefaultTheme();
            }
            _onClosed.OnNext(Unit.Default);
            return true;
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
            _onClosed.Dispose();
        }
    }
}
