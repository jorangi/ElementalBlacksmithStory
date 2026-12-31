using System;
using R3;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    public class UIBackPanelPresenter : IDisposable
    {
        private readonly CompositeDisposable _disposables = new();
        private readonly UIBackPanelView _backPanelView;

        [Inject]
        public UIBackPanelPresenter(UIBackPanelView backPanelView)
        {
            _backPanelView = backPanelView;
        }

        public void Show()
        {
            _backPanelView.Show();
        }

        public void Hide()
        {
            _backPanelView.Hide();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}