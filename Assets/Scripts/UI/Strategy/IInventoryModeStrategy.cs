using System;
using ElementalBlacksmithStory.Data;

namespace ElementalBlacksmithStory.UI
{
    [Flags]
    public enum InventoryTabMask
    {
        None = 0,
        Equipment = 1 << 0,
        Material = 1 << 1,
        Rune = 1 << 2,
        Consumable = 1 << 3,
        All = Equipment | Material | Rune | Consumable
    }

    public interface IInventoryModeStrategy
    {
        InventoryTabMask AllowedTabs { get; }
        bool ShowStarterWeapons { get; }
        bool ShowActionButton(InventoryType tab, IIdentifiable item);
        string GetActionButtonLabel(InventoryType tab);
        bool OnActionConfirmed(InventoryType tab, IIdentifiable item);
    }

    public sealed class BrowseInventoryStrategy : IInventoryModeStrategy
    {
        public static readonly BrowseInventoryStrategy Instance = new();

        private BrowseInventoryStrategy() { }

        public InventoryTabMask AllowedTabs => InventoryTabMask.All;
        public bool ShowStarterWeapons => true;

        public bool ShowActionButton(InventoryType tab, IIdentifiable item) => false;

        public string GetActionButtonLabel(InventoryType tab) => string.Empty;

        public bool OnActionConfirmed(InventoryType tab, IIdentifiable item) => false;
    }

    public sealed class ItemSelectInventoryStrategy : IInventoryModeStrategy
    {
        private readonly Action<IIdentifiable> _onItemSelected;
        private readonly Func<IIdentifiable, bool> _canSelectPredicate;
        private readonly string _actionLabel;
        private readonly InventoryTabMask _allowedTabs;
        private readonly bool _closeOnSelect;
        private readonly bool _showStarterWeapons;

        public ItemSelectInventoryStrategy(
            Action<IIdentifiable> onItemSelected,
            InventoryTabMask allowedTabs = InventoryTabMask.All,
            string actionLabel = "선택",
            bool closeOnSelect = true,
            Func<IIdentifiable, bool> canSelectPredicate = null,
            bool showStarterWeapons = false)
        {
            _onItemSelected = onItemSelected;
            _allowedTabs = allowedTabs;
            _actionLabel = actionLabel;
            _closeOnSelect = closeOnSelect;
            _canSelectPredicate = canSelectPredicate;
            _showStarterWeapons = showStarterWeapons;
        }

        public InventoryTabMask AllowedTabs => _allowedTabs;
        public bool ShowStarterWeapons => _showStarterWeapons;

        public bool ShowActionButton(InventoryType tab, IIdentifiable item)
        {
            if (item == null || !IsTabAllowed(tab)) return false;
            return _canSelectPredicate == null || _canSelectPredicate(item);
        }

        public string GetActionButtonLabel(InventoryType tab) => _actionLabel;

        public bool OnActionConfirmed(InventoryType tab, IIdentifiable item)
        {
            if (!ShowActionButton(tab, item)) return false;
            _onItemSelected?.Invoke(item);
            return _closeOnSelect;
        }

        private bool IsTabAllowed(InventoryType tab)
        {
            return tab switch
            {
                InventoryType.EQUIPMENT => (_allowedTabs & InventoryTabMask.Equipment) != 0,
                InventoryType.MATERIAL => (_allowedTabs & InventoryTabMask.Material) != 0,
                InventoryType.RUNE => (_allowedTabs & InventoryTabMask.Rune) != 0,
                InventoryType.CONSUMABLE => (_allowedTabs & InventoryTabMask.Consumable) != 0,
                _ => false
            };
        }
    }
}
