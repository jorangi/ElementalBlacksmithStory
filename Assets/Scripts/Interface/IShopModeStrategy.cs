using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Data;

namespace ElementalBlacksmithStory.UI.Strategy
{
    public interface IShopModeStrategy
    {
        /// <summary>
        /// 상점 모드에 맞는 진열 아이템 목록을 반환
        /// </summary>
        /// <param name="isSellMode"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        UniTask GetDisplayItemAsync(List<IShopItem> results, bool isSellMode, CancellationToken ct = default);
        /// <summary>
        /// 해당 아이템의 그리드 표시 가격(상점 원가, 경매 시작가/최고가 등)을 반환
        /// </summary>
        /// <param name="item"></param>
        /// <returns></returns>
        public ulong GetPrice(IShopItem item);

        /// <summary>
        /// 해당 아이템을 상호작용(클릭) 가능한 상태인지
        /// </summary>
        /// <param name="item"></param>
        /// <returns></returns>
        public bool CanInteract(IShopItem item);
        /// <summary>
        /// 해당 아이템을 클릭 했을 때
        /// </summary>
        /// <param name="item"></param>
        public void OnItemClicked(IShopItem item);
        /// <summary>
        /// 흥정(Bargain) 전용 카드 프리팹을 사용할지 여부
        /// </summary>
        public bool IsBargainCard => false;

        /// <summary>
        /// 카드에 표시할 수량을 반환합니다. 일반 상점은 재고(0: 품절, -1: 무한), 경매와 흥정은 묶음 수량입니다.
        /// 플레이어 소지량은 포함하지 않으며, 표시할 수량이 없으면 1을 반환합니다.
        /// </summary>
        public int GetBundleCount(IShopItem item) => 1;
    }
}