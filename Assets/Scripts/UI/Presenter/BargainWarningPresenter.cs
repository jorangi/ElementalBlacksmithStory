using System;
using R3;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 흥정 중 내가 더 낮은 금액을 제시했을 때 뜨는 경고 프레젠터
    /// </summary>
    public class BargainWarningPresenter : IDisposable
    {
        private readonly BargainWarningView _view;
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<Unit> _onAcceptSubject = new();

        public Observable<Unit> OnAcceptAsObservable => _onAcceptSubject;

        [Inject]
        public BargainWarningPresenter(BargainWarningView view)
        {
            _view = view;

            _view.OnAcceptButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.Hide();
                    self._onAcceptSubject.OnNext(Unit.Default);
                })
                .AddTo(_disposables);

            _view.OnCancelButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.Hide();
                })
                .AddTo(_disposables);
        }

        public bool IsShown { get; private set; }

        public void Show(ulong opponentPrice, ulong minePrice)
        {
            IsShown = true;
            _view.SetPrices(opponentPrice, minePrice);
            _view.Show();
        }

        public void Hide()
        {
            IsShown = false;
            _view.Hide();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _onAcceptSubject.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
