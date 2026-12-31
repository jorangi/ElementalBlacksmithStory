using System;
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkTabPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _viewDisposables = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly MercenaryPerkTabView _view;
        private readonly MercenaryPerkSelectPresenter _selectPresenter;
        private MercenaryData _data;
        private int _expandedIndex = -1;

        public MercenaryPerkTabPresenter(
            MercenaryPerkTabView view,
            MercenaryPerkSelectPresenter selectPresenter
        )
        {
            _view = view;
            _selectPresenter = selectPresenter;
        }

        public void Start()
        {
            if (_view == null) return;

            _view.OnNodeClickAsObservable
                .Subscribe(this, static (slotIndex, self) => self.HandleNodeClick(slotIndex))
                .AddTo(_viewDisposables);

            _view.OnResetClickAsObservable
                .Subscribe(this, static (_, self) => self.HandleResetClick())
                .AddTo(_viewDisposables);

            _selectPresenter.OnPerkSelectedAsObservable
                .Subscribe(this, static (_, self) => self.RefreshPerks())
                .AddTo(_viewDisposables);
        }

        /// <summary>
        /// 용병 데이터 바인딩
        /// </summary>
        public void SetData(MercenaryData data)
        {
            _disposables.Clear();
            _data = data;
            _expandedIndex = -1;

            if (_data == null)
            {
                if (_view != null)
                {
                    _view.Clear();
                }
                return;
            }

            RefreshPerks();
        }

        private void RefreshPerks()
        {
            if (_data == null || _view == null) return;

            _expandedIndex = -1;
            IReadOnlyList<PerkSlotData> slots = _data.PerkSlots;
            _view.SetPerks(slots, CanResetPerks(slots));
        }

        private void HandleNodeClick(int slotIndex)
        {
            if (_data == null) return;

            IReadOnlyList<PerkSlotData> slots = _data.PerkSlots;
            if (slots == null || (uint)slotIndex >= (uint)slots.Count) return;

            PerkSlotState state = slots[slotIndex].State;
            if (state == PerkSlotState.Selected)
            {
                _expandedIndex = _expandedIndex == slotIndex ? -1 : slotIndex;
                if (_view != null)
                {
                    _view.SetExpandedIndex(_expandedIndex);
                }
            }
            else if (state == PerkSlotState.Selectable)
            {
                OnSelectPerkRequested(slotIndex);
            }
        }

        private void OnSelectPerkRequested(int slotIndex)
        {
            _selectPresenter.Open(_data, slotIndex);
        }

        private void HandleResetClick()
        {
            if (_data == null || !CanResetPerks(_data.PerkSlots)) return;
        }

        private static bool CanResetPerks(IReadOnlyList<PerkSlotData> slots)
        {
            if (slots == null || slots.Count == 0) return false;

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].State != PerkSlotState.Selected)
                {
                    return false;
                }
            }

            return true;
        }

        public void Dispose()
        {
            _viewDisposables.Dispose();
            _disposables.Dispose();
        }
    }
}
