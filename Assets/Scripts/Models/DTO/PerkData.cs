namespace ElementalBlacksmithStory.Data
{
    public enum PerkSlotState
    {
        Locked,
        Selectable,
        Selected
    }

    public readonly struct PerkSlotData
    {
        public int UnlockLevel { get; }
        public PerkSlotState State { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>
        /// 고른 특성의 아이디. 고르기 전에는 0
        /// </summary>
        public uint PerkId { get; }

        public PerkSlotData(
            int unlockLevel,
            PerkSlotState state,
            string name = null,
            string description = null,
            uint perkId = 0u
        )
        {
            UnlockLevel = unlockLevel;
            State = state;
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            PerkId = perkId;
        }
    }
}
