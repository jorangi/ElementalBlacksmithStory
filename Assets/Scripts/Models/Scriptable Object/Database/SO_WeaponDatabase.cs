using UnityEngine;
using System.Collections.Generic;

namespace ElementalBlacksmithStory.Data
{
    [CreateAssetMenu(fileName = "SO_WeaponDatabase", menuName = "Scriptable Objects/Database/SO_WeaponDatabase")]
    public class SO_WeaponDatabase : SO_BaseDatabase<SO_WeaponData>
    {
        [SerializeField] private List<SO_WeaponData> _starterWeapons = new();

        public IReadOnlyList<SO_WeaponData> StarterWeapons => _starterWeapons;

        public uint DefaultStarterWeaponId
        {
            get
            {
                if (_starterWeapons != null)
                {
                    for (int i = 0; i < _starterWeapons.Count; i++)
                    {
                        if (_starterWeapons[i] != null)
                        {
                            return _starterWeapons[i].Id;
                        }
                    }
                }

                if (_itemList != null)
                {
                    for (int i = 0; i < _itemList.Count; i++)
                    {
                        if (_itemList[i] != null)
                        {
                            return _itemList[i].Id;
                        }
                    }
                }

                return 0u;
            }
        }

        public bool IsStarterWeapon(uint weaponId)
        {
            if (weaponId == 0u || _starterWeapons == null)
            {
                return false;
            }

            for (int i = 0; i < _starterWeapons.Count; i++)
            {
                if (_starterWeapons[i] != null && _starterWeapons[i].Id == weaponId)
                {
                    return true;
                }
            }

            return false;
        }

        public SO_WeaponData GetStarterWeaponOrDefault(uint weaponId)
        {
            if (_starterWeapons != null)
            {
                if (weaponId != 0u)
                {
                    for (int i = 0; i < _starterWeapons.Count; i++)
                    {
                        if (_starterWeapons[i] != null && _starterWeapons[i].Id == weaponId)
                        {
                            return _starterWeapons[i];
                        }
                    }
                }

                for (int i = 0; i < _starterWeapons.Count; i++)
                {
                    if (_starterWeapons[i] != null)
                    {
                        return _starterWeapons[i];
                    }
                }
            }

            if (_itemList != null)
            {
                for (int i = 0; i < _itemList.Count; i++)
                {
                    if (_itemList[i] != null)
                    {
                        return _itemList[i];
                    }
                }
            }

            return null;
        }

#if UNITY_EDITOR
        [ContextMenu("데이터 자동 등록")]
        public override void AutoRegister() => base.AutoRegister();
#endif
    }
}
