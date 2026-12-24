using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public class BargainItemView : ShopItemView
    {
        [SerializeField] private TextMeshProUGUI _customerCount;
        public void SetCustomerCount(int count)
        {
            if (_customerCount != null)
            {
                _customerCount.SetTextFormat("제안:{0:N0}건", count);
            }
        }
        public override void SetPrice(ulong price)
        {
            Price = price;
            if (_priceText != null)
            {
                _priceText.SetTextFormat("최고 {0}", CurrencyFormatHelper.FormatGold(price));
            }
        }
    }
}