using System;
using System.Collections.Generic;

namespace ElementalBlacksmithStory.Data
{
    public readonly struct SkillSourceData
    {
        public string SourceName { get; }
        public int BonusLevel { get; }

        public SkillSourceData(string sourceName, int bonusLevel)
        {
            SourceName = sourceName;
            BonusLevel = bonusLevel;
        }
    }

    public class SkillData
    {
        public string Name { get; }
        public int Level { get; }
        public int MaxLevel { get; }
        public string Description { get; }
        public IReadOnlyList<SkillSourceData> Sources { get; }

        public SkillData(
            string name,
            int level,
            int maxLevel,
            string description,
            IReadOnlyList<SkillSourceData> sources = null
        )
        {
            Name = name ?? string.Empty;
            Level = level;
            MaxLevel = maxLevel;
            Description = description ?? string.Empty;
            Sources = sources ?? Array.Empty<SkillSourceData>();
        }
    }
}