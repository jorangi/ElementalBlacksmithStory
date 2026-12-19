using System;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class EvolutionPanelPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly SerialDisposable _weaponSubscription = new();
        private readonly EvolutionPanelView _view;
        private readonly EnhancementService _enhancementService;
        private readonly ForgeManager _forgeManager;

        [Inject]
        public EvolutionPanelPresenter(
            EvolutionPanelView view,
            ForgeManager forgeManager,
            EnhancementService enhancementService
        )
        {
            _view = view;
            _forgeManager = forgeManager;
            _enhancementService = enhancementService;

            int buttonCount = _view.ChoiceButtonCount;
            for (int i = 0; i < buttonCount; i++)
            {
                _view.OnChoiceClickAsObservable(i)
                    .Subscribe((self: this, index: i), static (_, state) =>
                    {
                        state.self.OnClickChoice(state.index);
                    })
                    .AddTo(_disposables);
            }

            _forgeManager.CurrentWeaponObservable
                .Subscribe(this, static (weapon, self) => self.BindWeapon(weapon))
                .AddTo(_disposables);
        }

        public void Start() { }

        private void BindWeapon(Weapon weapon)
        {
            _weaponSubscription.Disposable = null;

            if (weapon == null)
            {
                _view.Hide();
                return;
            }

            _weaponSubscription.Disposable = weapon.NeedsEvolutionChoiceProperty
                .Subscribe(this, static (needsChoice, self) =>
                {
                    if (needsChoice)
                    {
                        Weapon currentWeapon = self._forgeManager.CurrentWeapon;
                        self._view.SetButtons(
                            GetCandidateWeaponName(currentWeapon, 0),
                            GetCandidateWeaponName(currentWeapon, 1));
                        self._view.Show();
                    }
                    else
                    {
                        self._view.Hide();
                    }
                });
        }

        private static string GetCandidateWeaponName(Weapon weapon, int candidateIndex)
        {
            if (weapon == null) return string.Empty;
            SO_CraftRecipe recipe = weapon.GetEvolutionCandidateRecipe(candidateIndex);
            if (recipe == null || recipe.recipeOutcome.resultWeapon == null) return string.Empty;
            return recipe.recipeOutcome.resultWeapon.weaponName ?? string.Empty;
        }

        private void OnClickChoice(int candidateIndex)
        {
            Weapon weapon = _forgeManager.CurrentWeapon;
            if (weapon == null) return;
            if (candidateIndex < 0 || candidateIndex >= weapon.EvolutionCandidateCount) return;

            uint recipeId = weapon.EvolutionCandidateRecipeIds[candidateIndex];
            _enhancementService.TrySelectEvolution(weapon, recipeId);
        }

        public void Dispose()
        {
            _weaponSubscription.Dispose();
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}
