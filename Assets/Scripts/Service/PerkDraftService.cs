using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using VContainer;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 특성 후보를 뽑는 서비스
    /// </summary>
    // TODO: 확률과 다시 뽑기 비용은 기획 미정. 지금은 이미 고른 특성만 빼고 같은 확률로 뽑는 임시 규칙
    public class PerkDraftService
    {
        private readonly IReadOnlyList<SO_PerkData> _perks;
        private readonly Random _random;
        private readonly List<SO_PerkData> _pool = new();

        [Inject]
        public PerkDraftService(SO_PerkDatabase database) : this(database.Items, new Random()) { }

        public PerkDraftService(IReadOnlyList<SO_PerkData> perks, Random random)
        {
            _perks = perks;
            _random = random;
        }

        /// <summary>
        /// 서로 겹치지 않는 후보를 뽑아 results에 채움
        /// </summary>
        /// <param name="slots">용병의 특성 칸 (이미 고른 특성을 제외하는 데 사용)</param>
        /// <param name="count">뽑을 최대 개수</param>
        /// <param name="results">결과를 담을 재사용 목록</param>
        public void Draw(IReadOnlyList<PerkSlotData> slots, int count, List<SO_PerkData> results)
        {
            results.Clear();
            _pool.Clear();
            for (int i = 0; i < _perks.Count; i++)
            {
                SO_PerkData perk = _perks[i];
                if (perk != null && !IsOwned(slots, perk.Id))
                {
                    _pool.Add(perk);
                }
            }

            int drawCount = Math.Min(count, _pool.Count);
            for (int i = 0; i < drawCount; i++)
            {
                int pick = _random.Next(i, _pool.Count);
                (_pool[i], _pool[pick]) = (_pool[pick], _pool[i]);
                results.Add(_pool[i]);
            }
        }

        private static bool IsOwned(IReadOnlyList<PerkSlotData> slots, uint perkId)
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].State == PerkSlotState.Selected && slots[i].PerkId == perkId) return true;
            }
            return false;
        }
    }
}
