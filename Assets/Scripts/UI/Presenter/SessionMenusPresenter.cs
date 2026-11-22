using System;
using R3;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class SessionMenusPresenter : IStartable, IDisposable
    {
        private static readonly string[] SessionNames = { "대장간", "던전", "선술집", "상점가" };
        private readonly SessionMenusView _view;
        private readonly CompositeDisposable _disposables = new();
        [Inject]
        public SessionMenusPresenter(
            SessionMenusView view
        )
        {
            _view = view;
            _view.OnChangeButtonIndexAsObservable()
                .Subscribe(this, static (i, self) =>
                {
                    self._view.ChangeHighLight(i);
                    self._view.SetSessionName(SessionNames[i]);
                }).AddTo(_disposables);
        }
        public void Start() { }

        public void Dispose()
        {
            _disposables.Dispose();
            _disposables.Clear();
        }

    }
}