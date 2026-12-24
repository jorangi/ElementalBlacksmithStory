using System;
using R3;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    public class RuneSellWarningPresenter : IDisposable
    {
        private readonly RuneSellWarningView _view;
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<Unit> _onConfirmSellSubject = new();

        public bool CanShow => _view != null;
        public Observable<Unit> OnConfirmSellAsObservable => _onConfirmSellSubject;

        [Inject]
        public RuneSellWarningPresenter(RuneSellWarningView view = null)
        {
            _view = view;
            if (_view == null) return;

            _view.OnSellButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.Hide();
                    self._onConfirmSellSubject.OnNext(Unit.Default);
                })
                .AddTo(_disposables);

            _view.OnCancelButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.Hide();
                })
                .AddTo(_disposables);
        }

        public void Show(string weaponName)
        {
            if (_view == null) return;
            _view.SetWarningMessage(weaponName);
            _view.Show();
        }

        public void Hide()
        {
            _view?.Hide();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _onConfirmSellSubject.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
