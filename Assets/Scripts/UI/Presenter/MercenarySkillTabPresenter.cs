using System;
using ElementalBlacksmithStory.Data;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class MercenarySkillTabPresenter : IStartable, IDisposable
    {
        private readonly CompositeDisposable _viewDisposables = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly MercenarySkillTabView _view;
        private MercenaryData _data;
        private int _expandedIndex = -1;

        public MercenarySkillTabPresenter(
            MercenarySkillTabView view
        )
        {
            _view = view;
        }

        public void Start()
        {
            if (_view == null) return;

            _view.OnNodeClickAsObservable
                .Subscribe(this, static (dataIndex, self) => self.ToggleExpand(dataIndex))
                .AddTo(_viewDisposables);
        }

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

            if (_view != null)
            {
                _view.SetSkills(_data.Skills);
            }
        }

        public void ToggleExpand(int dataIndex)
        {
            _expandedIndex = _expandedIndex == dataIndex ? -1 : dataIndex;
            if (_view != null)
            {
                _view.SetExpandedIndex(_expandedIndex);
            }
        }

        public void Dispose()
        {
            _viewDisposables.Dispose();
            _disposables.Dispose();
        }
    }
}
