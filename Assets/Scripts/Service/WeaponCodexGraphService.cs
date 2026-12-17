using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using VContainer;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 도감 로컬 트리 배치 유형
    /// </summary>
    public enum CodexTreeLayoutType
    {
        Isolated,
        Root,
        Branch,
        Leaf
    }

    /// <summary>
    /// 특정 무기를 기준으로 한 직계 부모, 본인, 직계 자식 및 유입 레시피 정보
    /// </summary>
    public readonly struct WeaponLocalRelation
    {
        public readonly SO_WeaponData Self;
        public readonly IReadOnlyList<SO_WeaponData> Parents;
        public readonly IReadOnlyList<SO_WeaponData> Children;
        public readonly IReadOnlyList<SO_CraftRecipe> IncomingRecipes;
        public readonly CodexTreeLayoutType LayoutType;

        public WeaponLocalRelation(
            SO_WeaponData self,
            IReadOnlyList<SO_WeaponData> parents,
            IReadOnlyList<SO_WeaponData> children,
            IReadOnlyList<SO_CraftRecipe> incomingRecipes,
            CodexTreeLayoutType layoutType)
        {
            Self = self;
            Parents = parents ?? Array.Empty<SO_WeaponData>();
            Children = children ?? Array.Empty<SO_WeaponData>();
            IncomingRecipes = incomingRecipes ?? Array.Empty<SO_CraftRecipe>();
            LayoutType = layoutType;
        }
    }

    /// <summary>
    /// 전체 무기 데이터베이스를 1회 인덱싱하여 각 무기의 직계 부모-본인-자식 관계를 조회하는 서비스
    /// </summary>
    public class WeaponCodexGraphService
    {
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly Dictionary<uint, List<SO_WeaponData>> _parentsMap = new(64);
        private readonly Dictionary<uint, List<SO_WeaponData>> _childrenMap = new(64);
        private readonly Dictionary<uint, List<SO_CraftRecipe>> _incomingRecipesMap = new(64);
        private bool _isBuilt;

        [Inject]
        public WeaponCodexGraphService(SO_WeaponDatabase weaponDatabase)
        {
            _weaponDatabase = weaponDatabase;
        }

        /// <summary>
        /// 무기 데이터베이스를 순회하여 부모/자식/유입 레시피 인덱스를 재구성합니다.
        /// </summary>
        public void Rebuild()
        {
            ClearWeaponMap(_parentsMap);
            ClearWeaponMap(_childrenMap);
            ClearRecipeMap(_incomingRecipesMap);

            if (_weaponDatabase != null && _weaponDatabase.Items != null)
            {
                var items = _weaponDatabase.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    SO_WeaponData weapon = items[i];
                    if (weapon == null || weapon.recipes == null) continue;

                    for (int r = 0; r < weapon.recipes.Count; r++)
                    {
                        SO_CraftRecipe recipe = weapon.recipes[r];
                        if (recipe == null || recipe.recipeOutcome.resultWeapon == null) continue;

                        SO_WeaponData resultWeapon = recipe.recipeOutcome.resultWeapon;
                        if (weapon.Id != resultWeapon.Id)
                        {
                            AddUniqueWeapon(_childrenMap, weapon.Id, resultWeapon);
                            AddUniqueWeapon(_parentsMap, resultWeapon.Id, weapon);
                        }
                        AddUniqueRecipe(_incomingRecipesMap, resultWeapon.Id, recipe);

                        if (recipe.recipeMaterials != null)
                        {
                            for (int m = 0; m < recipe.recipeMaterials.Count; m++)
                            {
                                var rm = recipe.recipeMaterials[m];
                                if (rm.material is SO_WeaponData matWeapon && matWeapon.Id != resultWeapon.Id)
                                {
                                    AddUniqueWeapon(_parentsMap, resultWeapon.Id, matWeapon);
                                    AddUniqueWeapon(_childrenMap, matWeapon.Id, resultWeapon);
                                }
                            }
                        }
                    }
                }
            }

            _isBuilt = true;
        }

        public WeaponLocalRelation GetLocalRelation(uint weaponId)
        {
            EnsureBuilt();

            SO_WeaponData self = _weaponDatabase != null ? _weaponDatabase.Get(weaponId) : null;
            IReadOnlyList<SO_WeaponData> parents = _parentsMap.TryGetValue(weaponId, out var pList)
                ? pList
                : Array.Empty<SO_WeaponData>();
            IReadOnlyList<SO_WeaponData> children = _childrenMap.TryGetValue(weaponId, out var cList)
                ? cList
                : Array.Empty<SO_WeaponData>();
            IReadOnlyList<SO_CraftRecipe> incoming = _incomingRecipesMap.TryGetValue(weaponId, out var rList)
                ? rList
                : Array.Empty<SO_CraftRecipe>();

            CodexTreeLayoutType layoutType;
            if (parents.Count == 0 && children.Count > 0)
            {
                layoutType = CodexTreeLayoutType.Root;
            }
            else if (parents.Count > 0 && children.Count > 0)
            {
                layoutType = CodexTreeLayoutType.Branch;
            }
            else if (parents.Count > 0 && children.Count == 0)
            {
                layoutType = CodexTreeLayoutType.Leaf;
            }
            else
            {
                layoutType = CodexTreeLayoutType.Isolated;
            }

            return new WeaponLocalRelation(self, parents, children, incoming, layoutType);
        }

        public IReadOnlyList<SO_WeaponData> GetParents(uint weaponId)
        {
            EnsureBuilt();
            return _parentsMap.TryGetValue(weaponId, out var list) ? list : Array.Empty<SO_WeaponData>();
        }

        public IReadOnlyList<SO_WeaponData> GetChildren(uint weaponId)
        {
            EnsureBuilt();
            return _childrenMap.TryGetValue(weaponId, out var list) ? list : Array.Empty<SO_WeaponData>();
        }

        public IReadOnlyList<SO_CraftRecipe> GetIncomingRecipes(uint weaponId)
        {
            EnsureBuilt();
            return _incomingRecipesMap.TryGetValue(weaponId, out var list) ? list : Array.Empty<SO_CraftRecipe>();
        }

        private void EnsureBuilt()
        {
            if (!_isBuilt)
            {
                Rebuild();
            }
        }

        private static void ClearWeaponMap(Dictionary<uint, List<SO_WeaponData>> map)
        {
            foreach (var kv in map)
            {
                kv.Value.Clear();
            }
        }

        private static void ClearRecipeMap(Dictionary<uint, List<SO_CraftRecipe>> map)
        {
            foreach (var kv in map)
            {
                kv.Value.Clear();
            }
        }

        private static void AddUniqueWeapon(Dictionary<uint, List<SO_WeaponData>> map, uint key, SO_WeaponData weapon)
        {
            if (weapon == null) return;

            if (!map.TryGetValue(key, out var list))
            {
                list = new List<SO_WeaponData>(4);
                map[key] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Id == weapon.Id)
                {
                    return;
                }
            }

            list.Add(weapon);
        }

        private static void AddUniqueRecipe(Dictionary<uint, List<SO_CraftRecipe>> map, uint key, SO_CraftRecipe recipe)
        {
            if (recipe == null) return;

            if (!map.TryGetValue(key, out var list))
            {
                list = new List<SO_CraftRecipe>(2);
                map[key] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Id == recipe.Id)
                {
                    return;
                }
            }

            list.Add(recipe);
        }
    }
}
