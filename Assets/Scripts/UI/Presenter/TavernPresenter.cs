using System;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 선술집의 진입 버튼과 하위 화면 사이의 흐름을 잇는 Presenter
    /// </summary>
    public class TavernPresenter : IStartable, IDisposable
    {
        private readonly TavernView _view;
        private readonly MercenaryListPresenter _mercenaryListPresenter;
        private readonly MercenaryInfoPresenter _mercenaryInfoPresenter;
        private readonly CompositeDisposable _disposables = new();

        public TavernPresenter(
            TavernView view,
            MercenaryListPresenter mercenaryListPresenter,
            MercenaryInfoPresenter mercenaryInfoPresenter
        )
        {
            _view = view;
            _mercenaryListPresenter = mercenaryListPresenter;
            _mercenaryInfoPresenter = mercenaryInfoPresenter;
        }

        public void Start()
        {
            _view.OnMercenaryButtonAsObservable()
                .Subscribe(this, static (_, self) => self._mercenaryListPresenter.Open())
                .AddTo(_disposables);
            _mercenaryListPresenter.OnMercenarySelectedAsObservable
                .Subscribe(this, static (mercenary, self) => self._mercenaryInfoPresenter.Open(mercenary))
                .AddTo(_disposables);
            _mercenaryInfoPresenter.OnNavigateRequestedAsObservable
                .Subscribe(this, static (direction, self) => self._mercenaryListPresenter.SelectAdjacent(direction))
                .AddTo(_disposables);
            _view.OnQuestBoardButtonAsObservable()
                .Subscribe(this, static (_, self) => self.OpenQuestBoard())
                .AddTo(_disposables);
            _view.OnRumorButtonAsObservable()
                .Subscribe(this, static (_, self) => self.OpenRumor())
                .AddTo(_disposables);
        }

        // TODO: 게시판 화면이 만들어지면 연결
        private void OpenQuestBoard()
        {
        }

        // TODO: 소문 화면이 만들어지면 연결
        private void OpenRumor()
        {
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
