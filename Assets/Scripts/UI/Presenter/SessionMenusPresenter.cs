using System;
using ElementalBlacksmithStory.Core;
using R3;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class SessionMenusPresenter : IStartable, IDisposable
    {
        private static readonly SessionType[] RootSessions =
        {
            SessionType.Forge,
            SessionType.Dungeon,
            SessionType.Tavern,
            SessionType.Market,
        };
        private readonly SessionMenusView _view;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly CompositeDisposable _disposables = new();
        [Inject]
        public SessionMenusPresenter(
            SessionMenusView view,
            SessionNavigationService sessionNavigationService
        )
        {
            _view = view;
            _sessionNavigationService = sessionNavigationService;
            _view.OnChangeButtonIndexAsObservable()
                .Subscribe(this, static (i, self) =>
                {
                    self._view.ChangeHighlight(i);
                    if ((uint)i < (uint)RootSessions.Length)
                    {
                        self._sessionNavigationService.PushSession(RootSessions[i], false);
                    }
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