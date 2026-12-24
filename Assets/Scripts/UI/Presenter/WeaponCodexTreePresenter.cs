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
    /// 도감 하단 로컬 무기 트리 뷰의 데이터 바인딩 및 노드 선택
    /// </summary>
    public class WeaponCodexTreePresenter : IDisposable
    {
        private readonly WeaponCodexTreeView _view;
        private readonly WeaponCodexGraphService _graphService;
        private readonly RecipeUnlockService _recipeUnlockService;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly ForgeManager _forgeManager;
        private readonly WeaponSpriteLoader _spriteLoader;

        private readonly List<CodexNodeRenderInfo> _parentBuffer = new(4);
        private readonly List<CodexNodeRenderInfo> _childBuffer = new(8);
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<uint> _onWeaponSelected = new();

        private uint _currentWeaponId;

        public Observable<uint> OnWeaponSelected => _onWeaponSelected;
        public uint CurrentWeaponId => _currentWeaponId;

        [Inject]
        public WeaponCodexTreePresenter(
            WeaponCodexTreeView view,
            WeaponCodexGraphService graphService,
            RecipeUnlockService recipeUnlockService,
            EquipmentInventory equipmentInventory,
            ForgeManager forgeManager,
            WeaponSpriteLoader spriteLoader)
        {
            _view = view;
            _graphService = graphService;
            _recipeUnlockService = recipeUnlockService;
            _equipmentInventory = equipmentInventory;
            _forgeManager = forgeManager;
            _spriteLoader = spriteLoader;

            if (_view != null)
            {
                _view.OnNodeClicked
                    .Subscribe(this, static (weaponId, self) =>
                    {
                        if (weaponId != 0 && weaponId != self._currentWeaponId)
                        {
                            self._onWeaponSelected.OnNext(weaponId);
                        }
                    })
                    .AddTo(_disposables);
            }
        }

        public void ShowWeapon(uint weaponId)
        {
            _currentWeaponId = weaponId;
            if (_view == null || _graphService == null) return;

            ShowWeaponAsync(weaponId, _view.destroyCancellationToken).Forget();
        }

        private async UniTaskVoid ShowWeaponAsync(uint weaponId, CancellationToken ct)
        {
            WeaponLocalRelation relation = _graphService.GetLocalRelation(weaponId);
            if (relation.Self == null)
            {
                _view.Clear();
                return;
            }

            Sprite selfSprite = _spriteLoader != null
                ? await _spriteLoader.GetSprite(relation.Self.Id, ct)
                : null;
            if (ct.IsCancellationRequested || _currentWeaponId != weaponId) return;

            bool selfUnlocked = IsWeaponOwned(weaponId) || IsWeaponUnlocked(weaponId);
            CodexNodeRenderInfo selfInfo = new CodexNodeRenderInfo(relation.Self, selfSprite, selfUnlocked, isSelected: true);

            _parentBuffer.Clear();
            for (int i = 0; i < relation.Parents.Count; i++)
            {
                SO_WeaponData parent = relation.Parents[i];
                if (parent == null) continue;

                Sprite parentSprite = _spriteLoader != null
                    ? await _spriteLoader.GetSprite(parent.Id, ct)
                    : null;
                if (ct.IsCancellationRequested || _currentWeaponId != weaponId) return;

                _parentBuffer.Add(CreateNodeInfo(parent, parentSprite));
            }

            _childBuffer.Clear();
            for (int i = 0; i < relation.Children.Count; i++)
            {
                SO_WeaponData child = relation.Children[i];
                if (child == null) continue;

                Sprite childSprite = _spriteLoader != null
                    ? await _spriteLoader.GetSprite(child.Id, ct)
                    : null;
                if (ct.IsCancellationRequested || _currentWeaponId != weaponId) return;

                _childBuffer.Add(CreateNodeInfo(child, childSprite));
            }

            _view.Render(relation.LayoutType, selfInfo, _parentBuffer, _childBuffer);
        }

        public void Refresh()
        {
            if (_currentWeaponId != 0)
            {
                ShowWeapon(_currentWeaponId);
            }
        }

        public void Clear()
        {
            _currentWeaponId = 0;
            if (_view != null)
            {
                _view.Clear();
            }
        }

        private CodexNodeRenderInfo CreateNodeInfo(SO_WeaponData weapon, Sprite sprite)
        {
            bool unlocked = IsWeaponOwned(weapon.Id) || IsWeaponUnlocked(weapon.Id);
            return new CodexNodeRenderInfo(weapon, sprite, unlocked, isSelected: false);
        }

        private bool IsWeaponOwned(uint weaponId)
        {
            if (_forgeManager != null && _forgeManager.CurrentWeapon != null && _forgeManager.CurrentWeapon.WeaponId == weaponId)
            {
                return true;
            }

            return _equipmentInventory != null && _equipmentInventory.GetCountByWeaponId(weaponId) > 0;
        }

        private bool IsWeaponUnlocked(uint weaponId)
        {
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
