namespace ElementalBlacksmithStory.Core
{
    public enum SessionType
    {
        Forge,
        Dungeon,
        Tavern,
        Market,
        Codex,
        CodexDetail,
        Inventory,
        GeneralShop,
        EquipmentShop,
        TradingPost,
        QuickSellPanel,
        RuneEquip,
        RuneSynthesis,
        Bid,
        CustomerList,
        BargainRegister,
        MercenaryInfo,
        Bargain,
        MercenaryPerkSelect,
        MercenaryList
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