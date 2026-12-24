using Cysharp.Text;

namespace ElementalBlacksmithStory.UI
{
    public class BargainEquipmentItemView : ShopItemView
    {
        public override void SetPrice(ulong price)
        {
            if (_priceText != null)
            {
                _priceText.SetTextFormat("<color=grey>거래 신청인:</color> {0:N0}", price);
            }
        }
    }
}