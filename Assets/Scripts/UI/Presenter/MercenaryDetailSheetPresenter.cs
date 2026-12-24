using System;
using ElementalBlacksmithStory.Data;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryDetailSheetPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _viewDisposables = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly MercenaryDetailSheetView _view;
        private MercenaryData _data;
        private int _selectedTabIndex = -1;

        public int SelectedTabIndex => _selectedTabIndex;

        public MercenaryDetailSheetPresenter(
            MercenaryDetailSheetView view
        )
        {
            _view = view;
        }

        public void Start()
        {
            if (_view == null) return;

            SelectTab(0);

            _view.OnTabClickAsObservable
                .Subscribe(this, static (tabIndex, self) => self.SelectTab(tabIndex))
                .AddTo(_viewDisposables);
        }

        public void SelectTab(int tabIndex)
        {
            if (_selectedTabIndex == tabIndex) return;

            _selectedTabIndex = tabIndex;
            if (_view != null)
            {
                _view.SetTabVisual(_selectedTabIndex);
            }
        }

        public void SetData(MercenaryData data)
        {
            _disposables.Clear();
            _data = data;
            if (_data == null) return;
        }

        public void Dispose()
        {
            _viewDisposables.Dispose();
            _disposables.Dispose();
        }
    }
}
