using System;
using ElementalBlacksmithStory.Data;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryStatTabPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly MercenaryStatTabView _view;
        private MercenaryData _data;
        public MercenaryStatTabPresenter(
            MercenaryStatTabView view
        )
        {
            _view = view;
        }
        public void Start() { }
        public void SetData(MercenaryData data)
        {
            _disposables.Clear();
            _data = data;
            if (_data == null) return;
            BindDataToView();
        }
        public void BindDataToView()
        {
            _view.SetWeaponType(_data.WeaponType);
            for (int i = 0; i < _data.Stats.Count; i++)
            {
                _data.Stats[i].ValueProperty.Subscribe(
                    (self: this, type: (StatType)i), static (value, state) =>
                    {
                        state.self._view.SetStat(state.type, value);
                    }
                ).AddTo(_disposables);
            }
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}