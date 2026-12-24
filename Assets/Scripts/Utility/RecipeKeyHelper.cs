using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Inventory;
using VContainer;

namespace ElementalBlacksmithStory.Core
{
    public class RecipeKeyHelper
    {
        private readonly EquipmentInventory _equipmentInventory;
        [Inject]
        public RecipeKeyHelper(EquipmentInventory equipmentInventory)
        {
            _equipmentInventory = equipmentInventory;
        }
        /// <summary>
        /// 해당 id가 무기인지
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public static bool IsWeaponId(uint id) => id >= 10000 && id < 20000;
        /// <summary>
        /// 해당 id가 재료인지
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public static bool IsMaterialId(uint id) => id >= 30000 && id < 40000;

        /// <summary>
        /// 레시피(SO_CraftRecipe)의 고유 키를 생성
        /// 형식: {baseWeaponId}|{재료Id}:{개수}|... (재료Id 오름차순 정렬), 재료에는 무기가 들어갈 수도 있음.
        /// 예: 10004|10001:3|30001:1|30002:2
        /// </summary>
        public string GenerateKey(uint baseWeaponId, List<RecipeMaterial> materials)
        {
            using var sb = ZString.CreateStringBuilder();
            sb.Append(baseWeaponId);
            if (materials != null && materials.Count > 0)
            {
                //오름차순 정렬
                sb.Append('|');
                var sorted = new List<RecipeMaterial>(materials.Count);
                for (int i = 0; i < materials.Count; i++)
                {
                    var m = materials[i];
                    if (m.material != null && m.count > 0)
                    {
                        sorted.Add(m);
                    }
                }
                sorted.Sort((a, b) => a.material.Id.CompareTo(b.material.Id));

                for (int i = 0; i < sorted.Count; i++)
                {
                    var m = sorted[i];
                    sb.Append(m.material.Id);
                    sb.Append(':');
                    sb.Append(m.count);
                    sb.Append('|');
                }
            }
            return sb.ToString();
        }

        public string GenerateKey(uint baseWeaponId, SO_CraftRecipe recipe)
        {
            if (recipe == null) return baseWeaponId.ToString();
            return GenerateKey(baseWeaponId, recipe.recipeMaterials);
        }

        /// <summary>
        /// 사용자가 선택/투입한 재료 딕셔너리를 기반으로 키 문자열을 생성합니다.
        /// 형식: {baseWeaponId}|{재료Id}:{개수}|... (재료Id 오름차순 정렬)
        /// </summary>
        public string GenerateKey(uint baseWeaponId, IReadOnlyDictionary<uint, uint> currentInputs)
        {
            using var sb = ZString.CreateStringBuilder();
            sb.Append(baseWeaponId);
            if (currentInputs != null && currentInputs.Count > 0)
            {
                sb.Append('|');
                var sorted = new List<KeyValuePair<uint, uint>>(currentInputs.Count);
                foreach (var kv in currentInputs)
                {
                    if (kv.Value > 0)
                    {
                        sorted.Add(kv);
                    }
                }
                sorted.Sort((a, b) => a.Key.CompareTo(b.Key));

                for (int i = 0; i < sorted.Count; i++)
                {
                    var kv = sorted[i];
                    sb.Append(kv.Key);
                    sb.Append(':');
                    sb.Append(kv.Value);
                    sb.Append('|');
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// 현재 모루 위 무기를 제외한 추가 필요 무기 재료 수량을 계산합니다.
        /// </summary>
        public static uint GetRequiredAdditionalWeaponCount(uint weaponId, uint recipeCount, Weapon currentWeapon)
        {
            if (currentWeapon != null && currentWeapon.WeaponId == weaponId)
            {
                return recipeCount > 1 ? recipeCount - 1 : 0;
            }
            return recipeCount;
        }

        /// <summary>
        /// 베이스 무기와 사용자가 선택한 재료데이터(BaseMaterialData)를 기반으로 레시피를 후보레시피로부터 탐색
        /// </summary>
        public SO_CraftRecipe FindMatchingRecipe(
            IReadOnlyDictionary<BaseMaterialData, uint> selectedMaterials,
            IEnumerable<SO_CraftRecipe> candidateRecipes,
            Weapon currentWeapon = null)
        {
            if (candidateRecipes == null) return null;

            foreach (var recipe in candidateRecipes)
            {
                if (recipe == null || recipe.recipeMaterials == null) continue;

                if (IsMatch(recipe, selectedMaterials, currentWeapon))
                {
                    return recipe;
                }
            }

            return null;
        }
        /// <summary>
        /// 베이스 무기와 사용자가 선택한 재료(3xxxx), 그리고 무기 인벤토리에 보유 중인 무기(1xxxx)를 검사하여
        /// 후보 레시피 중 완벽히 일치(Exact Match)하는 레시피를 탐색
        /// - 1xxxx 무기 재료: 현재 모루 위 무기는 1개 자동 충족, 나머지는 무기 인벤토리에 요구 수량 이상 보유하고 있으면 충족
        /// - 3xxxx 일반 재료: 사용자가 선택한 재료와 종류 및 수량이 정확히 일치해야 충족
        /// </summary>
        public SO_CraftRecipe FindMatchingRecipe(
            IReadOnlyDictionary<uint, uint> selectedMaterials,
            IEnumerable<SO_CraftRecipe> candidateRecipes,
            Weapon currentWeapon = null)
        {
            if (candidateRecipes == null) return null;

            foreach (var recipe in candidateRecipes)
            {
                if (recipe == null || recipe.recipeMaterials == null) continue;

                if (IsMatch(recipe, selectedMaterials, currentWeapon))
                {
                    return recipe;
                }
            }

            return null;
        }
        /// <summary>
        /// 선택된 재료들 레시피 매칭 여부 판단
        /// </summary>
        private bool IsMatch(SO_CraftRecipe recipe, IReadOnlyDictionary<BaseMaterialData, uint> selectedMaterials, Weapon currentWeapon)
        {
            if (recipe == null || recipe.recipeMaterials == null) return false;

            int requiredMaterialCount = 0;

            for (int i = 0; i < recipe.recipeMaterials.Count; i++)
            {
                var req = recipe.recipeMaterials[i];
                if (req.material == null || req.count == 0) continue;
                uint id = req.material.Id;

                // 무기 재료 (현재 모루 위 무기는 1개 자동 충족)
                if (IsWeaponId(id))
                {
                    uint requiredCount = GetRequiredAdditionalWeaponCount(id, req.count, currentWeapon);
                    if (requiredCount > 0)
                    {
                        int ownedCount = _equipmentInventory.GetCountByWeaponId(id, currentWeapon);
                        if (ownedCount < requiredCount)
                        {
                            return false;
                        }
                    }
                }
                // 일반 재료
                else
                {
                    requiredMaterialCount++;
                    if (selectedMaterials == null ||
                        !selectedMaterials.TryGetValue(req.material, out uint count) ||
                        count != req.count)
                    {
                        return false;
                    }
                }
            }

            int selectedMaterialCount = 0;
            if (selectedMaterials != null)
            {
                foreach (var kv in selectedMaterials)
                {
                    if (kv.Value > 0) selectedMaterialCount++;
                }
            }

            // 플레이어가 레시피에 필요하지 않은 추가 일반 재료를 선택한 경우 불일치
            return selectedMaterialCount == requiredMaterialCount;
        }
        /// <summary>
        /// 선택된 재료들 레시피 매칭 여부 판단
        /// </summary>
        private bool IsMatch(SO_CraftRecipe recipe, IReadOnlyDictionary<uint, uint> selectedMaterials, Weapon currentWeapon)
        {
            if (recipe == null || recipe.recipeMaterials == null) return false;

            int requiredMaterialCount = 0;

            for (int i = 0; i < recipe.recipeMaterials.Count; i++)
            {
                var req = recipe.recipeMaterials[i];
                if (req.material == null || req.count == 0) continue;
                uint id = req.material.Id;

                // 무기 재료 (현재 모루 위 무기는 1개 자동 충족)
                if (IsWeaponId(id))
                {
                    uint requiredCount = GetRequiredAdditionalWeaponCount(id, req.count, currentWeapon);
                    if (requiredCount > 0)
                    {
                        int ownedCount = _equipmentInventory.GetCountByWeaponId(id, currentWeapon);
                        if (ownedCount < requiredCount)
                        {
                            return false;
                        }
                    }
                }
                // 일반 재료
                else
                {
                    requiredMaterialCount++;
                    if (selectedMaterials == null ||
                        !selectedMaterials.TryGetValue(id, out uint count) ||
                        count != req.count)
                    {
                        return false;
                    }
                }
            }

            int selectedMaterialCount = 0;
            if (selectedMaterials != null)
            {
                foreach (var kv in selectedMaterials)
                {
                    if (kv.Value > 0) selectedMaterialCount++;
                }
            }

            // 플레이어가 레시피에 필요하지 않은 추가 일반 재료를 선택한 경우 불일치
            return selectedMaterialCount == requiredMaterialCount;
        }
    }
}