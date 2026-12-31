using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkSelectPresenter : IStartable, IDisposable, ISession
    {
        private const int CANDIDATE_COUNT = 3;
        private const uint CARD_COLLECT_SOUND_ID = 40109;
        private const uint CARD_DEAL_SOUND_ID = 40110;

        private readonly MercenaryPerkSelectView _view;
        private readonly SessionNavigationService _sessionNavigationService;
        private readonly PerkDraftService _draftService;
        private readonly NPCStandingSpriteLoader _spriteLoader;
        private readonly IPublisher<PlaySoundEvent> _soundPublisher;
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<int> _onPerkSelected = new();
        private readonly List<SO_PerkData> _candidates = new(CANDIDATE_COUNT);
        private MercenaryData _data;
        private int _slotIndex;
        private int _spriteRequestVersion;
        private bool _isOpen;

        public SessionType SessionType => SessionType.MercenaryPerkSelect;
        public bool CanGoBack => true;
        /// <summary>
        /// 특성이 확정된 칸의 번호를 알림
        /// </summary>
        public Observable<int> OnPerkSelectedAsObservable => _onPerkSelected;

        public MercenaryPerkSelectPresenter(
            MercenaryPerkSelectView view,
            SessionNavigationService sessionNavigationService,
            PerkDraftService draftService,
            NPCStandingSpriteLoader spriteLoader,
            IPublisher<PlaySoundEvent> soundPublisher
        )
        {
            _view = view;
            _sessionNavigationService = sessionNavigationService;
            _draftService = draftService;
            _spriteLoader = spriteLoader;
            _soundPublisher = soundPublisher;
        }

        public void Start()
        {
            _view.Hide();

            _view.OnSelectClickAsObservable()
                .Subscribe(this, static (_, self) => self.ConfirmSelection())
                .AddTo(_disposables);
            _view.OnRerollClickAsObservable()
                .Subscribe(this, static (_, self) => self.Reroll())
                .AddTo(_disposables);
            _view.OnCardCollectedAsObservable
                .Subscribe(this, static (_, self) =>
                    self._soundPublisher.Publish(new PlaySoundEvent(CARD_COLLECT_SOUND_ID)))
                .AddTo(_disposables);
            _view.OnCardDealtAsObservable
                .Subscribe(this, static (_, self) =>
                    self._soundPublisher.Publish(new PlaySoundEvent(CARD_DEAL_SOUND_ID)))
                .AddTo(_disposables);
        }

        /// <summary>
        /// 특성 고르기 화면 열기
        /// </summary>
        /// <param name="data">용병 데이터</param>
        /// <param name="slotIndex">특성을 고를 칸 번호</param>
        public void Open(MercenaryData data, int slotIndex)
        {
            if (_isOpen || data == null || (uint)slotIndex >= (uint)data.PerkSlots.Count) return;
            if (data.PerkSlots[slotIndex].State != PerkSlotState.Selectable) return;

            _draftService.Draw(data.PerkSlots, CANDIDATE_COUNT, _candidates);
            if (_candidates.Count == 0)
            {
                Debug.LogWarning("[MercenaryPerkSelectPresenter] 고를 수 있는 특성이 없습니다.");
                return;
            }

            _isOpen = true;
            _data = data;
            _slotIndex = slotIndex;
            _view.Show();
            _view.SetCards(_candidates);
            SetCharacter(data);
            _sessionNavigationService.PushSession(this);
        }

        public bool OnBack()
        {
            Close();
            return true;
        }

        private void Reroll()
        {
            // 화면이 도는 중에 후보 목록을 읽으므로 끝날 때까지 다시 뽑지 않음
            if (!_isOpen || _view.IsShuffling) return;
            _draftService.Draw(_data.PerkSlots, CANDIDATE_COUNT, _candidates);
            _view.ShuffleCards(_candidates);
        }

        private void ConfirmSelection()
        {
            int selected = _view.SelectedIndex;
            if (!_isOpen || (uint)selected >= (uint)_candidates.Count) return;
            // 카드 내용을 본 뒤에만 확정할 수 있음
            if (!_view.RevealSelectedCard()) return;
            if (!_data.TrySelectPerk(_slotIndex, _candidates[selected])) return;

            int slotIndex = _slotIndex;
            _sessionNavigationService.PopSession();
            _onPerkSelected.OnNext(slotIndex);
        }

        private void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _spriteRequestVersion++;
            _data = null;
            _view.Hide();
        }

        private void SetCharacter(MercenaryData data)
        {
            int requestVersion = ++_spriteRequestVersion;
            if (_spriteLoader.TryGetCachedSprite(data.Id, out Sprite cachedSprite))
            {
                _view.SetCharacter(cachedSprite, data.CardFocus);
                return;
            }

            _view.SetCharacter(null, data.CardFocus);
            LoadCharacterAsync(data, requestVersion, _view.destroyCancellationToken).Forget();
        }

        private async UniTaskVoid LoadCharacterAsync(MercenaryData data, int requestVersion, CancellationToken ct = default)
        {
            try
            {
                Sprite sprite = await _spriteLoader.GetSprite(data.Id, ct);
                ct.ThrowIfCancellationRequested();
                if (requestVersion != _spriteRequestVersion) return;
                _view.SetCharacter(sprite, data.CardFocus);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogError($"[MercenaryPerkSelectPresenter] {e.Message}");
            }
        }

        public void Dispose()
        {
            _spriteRequestVersion++;
            _disposables.Dispose();
            _onPerkSelected.Dispose();
        }
    }
}
