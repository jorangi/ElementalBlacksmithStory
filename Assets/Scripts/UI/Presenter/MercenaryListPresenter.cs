using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    /// <summary>
    /// 보유 용병 목록 Presenter. 카드 Presenter를 소유하고, 선택된 용병을 하나의 통로로 알림
    /// </summary>
    public class MercenaryListPresenter : IStartable, IDisposable, ISession, IVirtualScrollAdapter
    {
        private readonly MercenaryListView _view;
        private readonly PlayerData _playerData;
        private readonly NPCStandingSpriteLoader _spriteLoader;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<MercenaryData> _onMercenarySelected = new();
        private readonly List<MercenaryData> _mercenaries = new(32);
        private readonly List<MercenaryCardPresenter> _cards = new(16);
        private MercenaryData _selected;
        private bool _isOpen;

        public SessionType SessionType => SessionType.MercenaryList;
        public bool CanGoBack => true;
        public int ItemCount => _mercenaries.Count;
        /// <summary>
        /// 카드나 좌우 이동으로 선택한 용병을 알림
        /// </summary>
        public Observable<MercenaryData> OnMercenarySelectedAsObservable => _onMercenarySelected;

        public MercenaryListPresenter(
            MercenaryListView view,
            PlayerData playerData,
            NPCStandingSpriteLoader spriteLoader,
            SessionNavigationService sessionNavigationService
        )
        {
            _view = view;
            _playerData = playerData;
            _spriteLoader = spriteLoader;
            _sessionNavigationService = sessionNavigationService;
        }

        public void Start()
        {
            _view.Hide();

            // 위에 열린 화면을 닫고 돌아왔을 때 바뀐 내용을 반영
            _sessionNavigationService.CurrentSessionName
                .Subscribe(this, static (sessionType, self) =>
                {
                    if (self._isOpen && sessionType == self.SessionType) self.Refresh(false);
                })
                .AddTo(_disposables);
        }

        /// <summary>
        /// 용병 리스트 화면 열기
        /// </summary>
        public void Open()
        {
            if (_isOpen) return;

            // 화면을 켠 뒤에 초기화해야 스크롤 영역의 크기를 알 수 있음
            _view.Show();
            _view.InitializeGrid(this);
            Refresh(true);
            _sessionNavigationService.PushSession(this);
            // 세션 변경 알림으로 한 번 더 갱신되지 않도록 마지막에 설정
            _isOpen = true;
        }

        public bool OnBack()
        {
            _isOpen = false;
            _view.Hide();
            return true;
        }

        public void OnSlotCreated(int slotIndex, GameObject slotObject)
        {
            while (_cards.Count <= slotIndex) _cards.Add(null);

            if (!slotObject.TryGetComponent(out MercenaryCardView cardView))
            {
                Debug.LogError("[MercenaryListPresenter] 카드 프리팹에 MercenaryCardView가 없습니다.");
                return;
            }

            var card = new MercenaryCardPresenter(cardView, _spriteLoader);
            _cards[slotIndex] = card;
            cardView.OnClickAsObservable()
                .Subscribe((self: this, card), static (_, state) => state.self.Select(state.card.Data))
                .AddTo(_disposables);
        }

        public void OnSlotBind(int slotIndex, int dataIndex)
        {
            if ((uint)slotIndex >= (uint)_cards.Count || (uint)dataIndex >= (uint)_mercenaries.Count) return;
            _cards[slotIndex]?.SetData(_mercenaries[dataIndex]);
        }

        /// <summary>
        /// 현재 정렬 순서에서 옆에 있는 용병을 선택, 양 끝에서는 반대쪽으로 순환
        /// </summary>
        /// <param name="direction">이동 방향 (-1: 이전, 1: 다음)</param>
        public void SelectAdjacent(int direction)
        {
            int count = _mercenaries.Count;
            int current = _mercenaries.IndexOf(_selected);
            if (current < 0 || count <= 1) return;

            Select(_mercenaries[(current + direction + count) % count]);
        }

        private void Select(MercenaryData data)
        {
            if (data == null) return;
            _selected = data;
            _onMercenarySelected.OnNext(data);
        }

        private void Refresh(bool resetScroll)
        {
            _mercenaries.Clear();
            IReadOnlyList<MercenaryData> owned = _playerData.OwnedMercenaries;
            for (int i = 0; i < owned.Count; i++)
            {
                _mercenaries.Add(owned[i]);
            }
            _mercenaries.Sort(static (a, b) =>
            {
                int byLevel = b.Level.CompareTo(a.Level);
                return byLevel != 0 ? byLevel : a.Id.CompareTo(b.Id);
            });
            _view.RefreshGrid(resetScroll);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i]?.Dispose();
            }
            _cards.Clear();
            _onMercenarySelected.Dispose();
        }
    }
}
