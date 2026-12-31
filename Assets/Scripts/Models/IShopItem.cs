using ElementalBlacksmithStory.Inventory;

namespace ElementalBlacksmithStory.Data
{
    public enum ShopItemCategory
    {
        Sword,
        Bow,
        Material,
        Rune,
        Consumable
    }
    /// <summary>
    /// 상점에서 판매/구매 가능한 아이템 인터페이스
    /// </summary>
    public interface IShopItem : IIdentifiable, IValuable
    {
        /// <summary>
        /// 화면에 표시될 아이템 이름
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// 화면에 표시될 아이템 설명
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// 스프라이트 아틀라스 로드에 사용되는 원본 데이터 ID
        /// </summary>
        public uint ItemId { get; }

        /// <summary>
        /// 아이템 수량. 상점 재고일 때 0은 품절, -1은 무한 재고
        /// </summary>
        public int Count { get; }

        /// <summary>
        /// 아이템 카테고리
        /// </summary>
        public ShopItemCategory Category { get; }

        /// <summary>
        /// 구매 완료 시 플레이어 인벤토리에 지급
        /// </summary>
        void OnPurchased(IInventoryContext context, uint amount);

        /// <summary>
        /// 판매 검증 시 플레이어의 현재 소지량 조회
        /// </summary>
        uint GetOwnedCount(IInventoryContext context);

        /// <summary>
        /// 판매 완료 시 플레이어 인벤토리에서 차감
        /// </summary>
        void OnSold(IInventoryContext context, uint amount);
    }
}
