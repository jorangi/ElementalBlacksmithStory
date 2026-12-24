using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Core;
using MemoryPack;

namespace ElementalBlacksmithStory.Data.DTO
{
    [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 기존 세이브 호환을 위해 유지합니다.")]
    public partial class EnhanceStepSaveData
    {
        public uint WeaponId { get; set; }
        public ulong AddedBasePrice { get; set; }
        public ulong Cost { get; set; }
    }
    [MemoryPackable]
    public partial class WeaponSaveData
    {
        public uint InstanceId { get; set; }
        public uint WeaponDataId { get; set; }
        public uint BaseWeaponDataId { get; set; }
        public ulong Cost { get; set; }
        public ulong BasePrice { get; set; }
        public ulong Price { get; set; }
        [Obsolete("룬 슬롯 수는 무기 기본 슬롯과 현재 강화 수치(+50, +99)로 계산됩니다. 기존 세이브 호환을 위해 유지합니다.")]
        public int RuneSlot { get; set; }
        public uint[] SocketedRuneIds { get; set; }
        [Obsolete("진화 강등(롤백)이 폐기되어 더 이상 사용하지 않습니다. 기존 세이브 호환을 위해 유지합니다.")]
        public List<EnhanceStepSaveData> EnhanceHistory { get; set; }

        // 신규 +N 강화 / 진화 분기 데이터
        public int EnhanceLevel { get; set; }
        public uint[] EvolutionCandidateRecipeIds { get; set; }
        public uint SelectedEvolutionRecipeId { get; set; }
        public ulong TotalEnhanceCost { get; set; }
        public bool HasBestProfitRecord { get; set; }
        public uint BestProfitEnhanceLevel { get; set; }
        public long BestProfit { get; set; }
    }
}