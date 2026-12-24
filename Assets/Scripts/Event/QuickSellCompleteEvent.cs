namespace ElementalBlacksmithStory.Events
{
    public struct QuickSellCompleteEvent
    {
        public string DisplayName;
        public uint WeaponId;
        public uint[] RuneIds;
        public ulong SellPrice;
        public ulong AccumulatedCost;
        public readonly long Profit
        {
            get
            {
                if (SellPrice >= AccumulatedCost)
                {
                    ulong diff = SellPrice - AccumulatedCost;
                    return diff > (ulong)long.MaxValue ? long.MaxValue : (long)diff;
                }
                else
                {
                    ulong diff = AccumulatedCost - SellPrice;
                    return diff > (ulong)long.MaxValue ? long.MinValue : -(long)diff;
                }
            }
        }
        public uint BestProfitTime;
        public long BestProfit;
    }
}