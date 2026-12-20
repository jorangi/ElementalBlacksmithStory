using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class EvolutionSlideBoxPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly CompositeDisposable _weaponDisposables = new();
        private readonly EvolutionSlideBoxView _view;
        private readonly ForgeManager _forgeManager;
        private readonly EnhancementService _enhancementService;
        private readonly MaterialInventory _materialInventory;
        private readonly EquipmentInventory _equipmentInventory;
        private readonly MaterialSpriteLoader _materialSpriteLoader;
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private ForgeMaterialDisplayData[] _materialBuffer = new ForgeMaterialDisplayData[3];
        private CancellationTokenSource _loadCts;
        private bool _isShown;

        [Inject]
        public EvolutionSlideBoxPresenter(
            EvolutionSlideBoxView view,
            ForgeManager forgeManager,
            EnhancementService enhancementService,
            MaterialInventory materialInventory,
            EquipmentInventory equipmentInventory,
            MaterialSpriteLoader materialSpriteLoader,
            WeaponSpriteLoader weaponSpriteLoader
        )
        {
            _view = view;
            _forgeManager = forgeManager;
            _enhancementService = enhancementService;
            _materialInventory = materialInventory;
            _equipmentInventory = equipmentInventory;
            _materialSpriteLoader = materialSpriteLoader;
            _weaponSpriteLoader = weaponSpriteLoader;

            _forgeManager.CurrentWeaponObservable
                .Subscribe(this, static (weapon, self) => self.BindWeapon(weapon))
                .AddTo(_disposables);

            _materialInventory.OnItemCountChangedAsObservable
                .Subscribe(this, static (changed, self) => self.OnMaterialCountChanged(changed.item))
                .AddTo(_disposables);

            _equipmentInventory.OnAddWeapon
                .Subscribe(this, static (addedWeapon, self) => self.OnWeaponAdded(addedWeapon))
                .AddTo(_disposables);

            _equipmentInventory.OnRemoveWeapon
                .Subscribe(this, static (_, self) => self.OnWeaponRemoved())
                .AddTo(_disposables);

            _view.OnBoxClickAsObservable()
                .Subscribe(this, static (_, self) => self.OnClickBox())
                .AddTo(_disposables);
        }

        public void Start() { }

        private void OnClickBox()
        {
            if (!_isShown) return;

            if (!_view.IsExpanded)
            {
                _view.Expand();
                return;
            }

            Debug.Log("진화 모달");
            // TODO: 진화 모달창 열기 연결
        }

        private void BindWeapon(Weapon weapon)
        {
            _weaponDisposables.Clear();

            if (weapon == null)
            {
                SetVisible(false, null);
                _view.SetWeaponSprite(null);
                _view.SetMaterials(_materialBuffer, 0);
                _view.SetEvolutionStatus(false);
                return;
            }

            bool wasShown = _isShown;

            weapon.EnhanceLevelProperty
                .Subscribe(this, static (_, self) => self.RefreshVisibility())
                .AddTo(_weaponDisposables);

            weapon.OnEvolutionSelected
                .Subscribe(this, static (_, self) => self.RefreshVisibility())
                .AddTo(_weaponDisposables);

            if (wasShown && _isShown)
            {
                RefreshEvolutionDisplayAsync(weapon, showAfterLoad: false).Forget();
            }
        }

        private void RefreshVisibility()
        {
            Weapon weapon = _forgeManager.CurrentWeapon;
            bool canEvolve = weapon != null && weapon.CanEvolve;
            SetVisible(canEvolve, weapon);
        }

        private void SetVisible(bool visible, Weapon weapon)
        {
            if (_isShown == visible) return;
            _isShown = visible;

            if (visible)
            {
                RefreshEvolutionDisplayAsync(weapon, showAfterLoad: true).Forget();
            }
            else
            {
                _loadCts?.Cancel();
                _view.Hide();
            }
        }

        private void OnMaterialCountChanged(SO_MaterialData changedMaterial)
        {
            if (changedMaterial == null) return;
            Weapon currentWeapon = _forgeManager.CurrentWeapon;
            SO_CraftRecipe recipe = currentWeapon != null ? currentWeapon.GetSelectedEvolutionRecipe() : null;
            if (recipe == null || recipe.recipeMaterials == null) return;

            var recipeMats = recipe.recipeMaterials;
            for (int i = 0; i < recipeMats.Count; i++)
            {
                var mat = recipeMats[i].material;
                if (mat != null && mat.Id == changedMaterial.Id)
                {
                    RefreshEvolutionDisplayAsync(currentWeapon).Forget();
                    return;
                }
            }
        }

        private void OnWeaponAdded(Weapon addedWeapon)
        {
            if (addedWeapon == null) return;
            Weapon currentWeapon = _forgeManager.CurrentWeapon;
            SO_CraftRecipe recipe = currentWeapon != null ? currentWeapon.GetSelectedEvolutionRecipe() : null;
            if (recipe == null || recipe.recipeMaterials == null) return;

            var recipeMats = recipe.recipeMaterials;
            for (int i = 0; i < recipeMats.Count; i++)
            {
                var mat = recipeMats[i].material;
                if (mat != null && mat.Id == addedWeapon.WeaponId)
                {
                    RefreshEvolutionDisplayAsync(currentWeapon).Forget();
                    return;
                }
            }
        }

        private void OnWeaponRemoved()
        {
            Weapon currentWeapon = _forgeManager.CurrentWeapon;
            SO_CraftRecipe recipe = currentWeapon != null ? currentWeapon.GetSelectedEvolutionRecipe() : null;
            if (recipe == null || recipe.recipeMaterials == null) return;

            var recipeMats = recipe.recipeMaterials;
            for (int i = 0; i < recipeMats.Count; i++)
            {
                var mat = recipeMats[i].material;
                if (mat != null && RecipeKeyHelper.IsWeaponId(mat.Id))
                {
                    RefreshEvolutionDisplayAsync(currentWeapon).Forget();
                    return;
                }
            }
        }

        private async UniTaskVoid RefreshEvolutionDisplayAsync(Weapon weapon, bool showAfterLoad = false, CancellationToken externalCt = default)
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = externalCt.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(externalCt)
                : new CancellationTokenSource();
            CancellationToken ct = _loadCts.Token;

            SO_CraftRecipe recipe = weapon != null ? weapon.GetSelectedEvolutionRecipe() : null;
            if (recipe == null)
            {
                _view.SetWeaponSprite(null);
                _view.SetMaterials(_materialBuffer, 0);
                _view.SetEvolutionStatus(false);
                return;
            }

            try
            {
                SO_WeaponData resultWeapon = recipe.recipeOutcome.resultWeapon;
                Sprite resultSprite = resultWeapon != null
                    ? await _weaponSpriteLoader.GetSprite(resultWeapon.Id, ct)
                    : null;

                if (ct.IsCancellationRequested) return;
                _view.SetWeaponSprite(resultSprite);

                var recipeMats = recipe.recipeMaterials;
                int validCount = 0;
                bool allFulfilled = true;

                if (recipeMats != null)
                {
                    for (int i = 0; i < recipeMats.Count; i++)
                    {
                        var rm = recipeMats[i];
                        if (rm.material == null || rm.count == 0) continue;

                        uint id = rm.material.Id;
                        uint requiredCount;
                        uint ownedCount;
                        Sprite sprite;

                        if (RecipeKeyHelper.IsWeaponId(id))
                        {
                            requiredCount = RecipeKeyHelper.GetRequiredAdditionalWeaponCount(id, rm.count, weapon);
                            if (requiredCount == 0) continue;

                            int owned = _equipmentInventory.GetCountByWeaponId(id, weapon);
                            ownedCount = owned > 0 ? (uint)owned : 0u;
                            sprite = await _weaponSpriteLoader.GetSprite(id, ct);
                        }
                        else if (rm.material is SO_MaterialData matData)
                        {
                            requiredCount = rm.count;
                            ownedCount = _materialInventory.GetCount(matData);
                            sprite = await _materialSpriteLoader.GetSprite(id, ct);
                        }
                        else
                        {
                            continue;
                        }

                        if (ct.IsCancellationRequested) return;

                        if (validCount >= _materialBuffer.Length)
                        {
                            Array.Resize(ref _materialBuffer, validCount + 1);
                        }

                        bool isFulfilled = ownedCount >= requiredCount;
                        if (!isFulfilled) allFulfilled = false;
                        _materialBuffer[validCount++] = new ForgeMaterialDisplayData(sprite, ownedCount, requiredCount, isFulfilled);
                    }
                }

                if (ct.IsCancellationRequested) return;
                _view.SetMaterials(_materialBuffer, validCount);
                _view.SetEvolutionStatus(allFulfilled);

                if (showAfterLoad && _isShown && _forgeManager.CurrentWeapon == weapon && weapon.CanEvolve)
                {
                    _view.Show();
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        public void Dispose()
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
            _weaponDisposables.Dispose();
            _weaponDisposables.Clear();
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}
