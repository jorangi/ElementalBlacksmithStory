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

        public PerkSlotData(
            int unlockLevel,
            PerkSlotState state,
            string name = null,
            string description = null
        )
        {
            UnlockLevel = unlockLevel;
            State = state;
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
        }
    }
}
