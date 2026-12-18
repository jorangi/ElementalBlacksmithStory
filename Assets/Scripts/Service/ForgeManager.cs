using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using ElementalBlacksmithStory.Inventory;
using MessagePipe;
using R3;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.Core
{
    public class ForgeManager : IDisposable
    {
        private readonly SO_WeaponDatabase _weaponDatabase;
        private readonly ISubscriber<ChangeWeaponEvent> _weaponChangeSubscriber;
        private readonly EquipmentInventory _inventory;
        private readonly ReactiveProperty<Weapon> _currentWeapon = new();
        private CompositeDisposable _disposables = new();
        public Weapon CurrentWeapon => _currentWeapon.CurrentValue;
        public ReadOnlyReactiveProperty<Weapon> CurrentWeaponObservable => _currentWeapon;
        [Inject]
        public ForgeManager(
            SO_WeaponDatabase weaponDatabase,
            ISubscriber<ChangeWeaponEvent> weaponChangeSubscriber,
            EquipmentInventory inventory,
            ISubscriber<ChangeRecipeFlagEvent> changeRecipeFlagSubscriber
            )
        {
            _weaponDatabase = weaponDatabase;
            _weaponChangeSubscriber = weaponChangeSubscriber;
            _inventory = inventory;

            _weaponChangeSubscriber.Subscribe(e =>
            {
                UnityEngine.Debug.Log($"[ForgeManager] ChangeWeaponEvent 수신됨 -> [Id]Sprite: [{e.WeaponId}]{_weaponDatabase.Get(e.WeaponId).weaponName}");
                if (e.Weapon != null)
                {
                    if (e.Weapon.Data == null || e.Weapon.WeaponId != e.WeaponId)
                    {
                        e.Weapon.SetData(_weaponDatabase.Get(e.WeaponId));
                    }
                    if (e.Weapon.Cost == 0)
                        e.Weapon.SetCost(weaponDatabase.Get(e.WeaponId).cost);
                }
                SetCurrentWeapon(e.Weapon);
            }).AddTo(_disposables);
        }
        public void SetCurrentWeapon(uint weaponId)
        {
            _currentWeapon.Value = new Weapon(_weaponDatabase.Get(weaponId));
        }
        public void SetCurrentWeapon(Weapon weapon)
        {
            _currentWeapon.Value = weapon;
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _currentWeapon.Dispose();
        }
    }
}