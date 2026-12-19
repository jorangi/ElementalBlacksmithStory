namespace ElementalBlacksmithStory.Core
{
    public enum SessionType
    {
        Forge,
        Dungeon,
        Tavern,
        Market,
        Codex,
        Inventory,
        GeneralShop,
        EquipmentShop,
        TradingPost,
        QuickSellPanel,
        WeaponCodex,
        WeaponCodexDetail
    }
    public interface ISession
    {
        public SessionType SessionType { get; }
        public bool CanGoBack { get; }
        /// <summary>
        /// 뒤로가기 처리
        /// </summary>
        public bool OnBack();
    }
}