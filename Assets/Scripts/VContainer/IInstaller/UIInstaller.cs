using ElementalBlacksmithStory.UI;
using ElementalBlacksmithStory.UI.Strategy;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.Core
{
    public class UIInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            // view 등록
            builder.RegisterComponentInHierarchy<SessionView>();
            builder.RegisterComponentInHierarchy<SessionMenusView>();
            builder.RegisterComponentInHierarchy<MoneyView>();
            builder.RegisterComponentInHierarchy<AnvilWeaponView>();

            builder.RegisterComponentInHierarchy<ForgeView>();
            builder.RegisterComponentInHierarchy<InventoryView>();

            // builder.RegisterComponentInHierarchy<EnhanceButtonView>();
            // builder.RegisterComponentInHierarchy<MaterialsView>();
            // builder.RegisterComponentInHierarchy<SelectMaterialAmountView>();
            builder.RegisterComponentInHierarchy<GameExitView>();
            builder.RegisterComponentInHierarchy<SettingsView>();
            builder.RegisterComponentInHierarchy<NPCDialogueView>();
            builder.RegisterComponentInHierarchy<ShopCartView>();
            builder.RegisterComponentInHierarchy<SelectShopAmountView>();
            builder.RegisterComponentInHierarchy<ShopItemGridView>();
            builder.RegisterComponentInHierarchy<ShopKeeperView>();
            builder.RegisterComponentInHierarchy<ShopTabView>();
            builder.RegisterComponentInHierarchy<ShopCategoriesView>();
            builder.RegisterComponentInHierarchy<MarketView>();
            builder.RegisterComponentInHierarchy<UIBackPanelView>();
            builder.RegisterComponentInHierarchy<RuneInventoryView>();
            builder.RegisterComponentInHierarchy<RuneEquipView>();
            builder.RegisterComponentInHierarchy<RuneSynthesisView>();
            builder.RegisterComponentInHierarchy<BidView>();
            builder.RegisterComponentInHierarchy<BargainView>();
            builder.RegisterComponentInHierarchy<BargainWarningView>();
            builder.RegisterComponentInHierarchy<CustomerListView>();
            builder.RegisterComponentInHierarchy<BargainItemGridView>();
            builder.RegisterComponentInHierarchy<BargainRegisterItemDetailView>();
            builder.RegisterComponentInHierarchy<MercenaryInfoView>();
            builder.RegisterComponentInHierarchy<WeaponCodexDetailView>();
            builder.RegisterComponentInHierarchy<WeaponCodexGridView>();
            builder.RegisterComponentInHierarchy<WeaponCodexTreeView>();
            builder.RegisterComponentInHierarchy<QuickSellPanelView>();
            builder.RegisterComponentInHierarchy<EvolutionPanelView>();
            builder.RegisterComponentInHierarchy<EvolutionSlideBoxView>();


            // Presenter 등록
            builder.RegisterEntryPoint<SessionPresenter>();
            builder.RegisterEntryPoint<SessionMenusPresenter>();
            builder.RegisterEntryPoint<MoneyPresenter>();
            builder.RegisterEntryPoint<AnvilWeaponPresenter>();

            builder.RegisterEntryPoint<ForgePresenter>();
            builder.RegisterEntryPoint<InventoryPresenter>().AsSelf();

            // builder.RegisterEntryPoint<EnhanceButtonPresenter>();
            // builder.RegisterEntryPoint<MaterialsPresenter>();
            builder.RegisterEntryPoint<WeaponTreePresenter>().AsSelf();
            builder.RegisterEntryPoint<GameExitPresenter>().AsSelf();
            builder.RegisterEntryPoint<SettingsPresenter>().AsSelf();
            builder.RegisterEntryPoint<NPCDialoguePresenter>().AsSelf();
            builder.RegisterEntryPoint<ShopCartPresenter>().AsSelf();
            builder.RegisterEntryPoint<ShopItemGridPresenter>().AsSelf();
            builder.RegisterEntryPoint<ShopKeeperPresenter>().AsSelf();
            builder.RegisterEntryPoint<ShopTabPresenter>().AsSelf();
            builder.RegisterEntryPoint<ShopCategoriesPresenter>().AsSelf();
            builder.RegisterEntryPoint<MarketPresenter>().AsSelf();
            builder.RegisterEntryPoint<UIBackPanelPresenter>().AsSelf();
            builder.RegisterEntryPoint<RuneInventoryPresenter>().AsSelf();
            builder.RegisterEntryPoint<RuneEquipPresenter>().AsSelf();
            builder.RegisterEntryPoint<RuneSynthesisPresenter>().AsSelf();
            builder.RegisterEntryPoint<MercenaryInfoPresenter>().AsSelf();
            builder.RegisterEntryPoint<QuickSellPanelPresenter>().AsSelf();
            builder.RegisterEntryPoint<EvolutionPanelPresenter>().AsSelf();
            builder.RegisterEntryPoint<EvolutionSlideBoxPresenter>().AsSelf();
            builder.Register<BidPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<BargainPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<BargainWarningPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<CustomerListPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<BargainItemGridPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<BargainRegisterItemDetailPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<WeaponCodexDetailPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<WeaponCodexGridPresenter>(Lifetime.Singleton).AsSelf();
            builder.Register<WeaponCodexTreePresenter>(Lifetime.Singleton).AsSelf();


            //Strategy 등록
            builder.Register<StandardShopModeStrategy>(Lifetime.Singleton);
            builder.Register<BidModeStrategy>(Lifetime.Singleton);
            builder.Register<BargainModeStrategy>(Lifetime.Singleton);

            // Service 등록
            builder.Register<SessionNavigationService>(Lifetime.Singleton);
        }
    }
}