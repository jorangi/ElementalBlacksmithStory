using System;
using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class SettingsPresenter : IStartable, IDisposable
    {
        private readonly struct SelectableOptionBinding
        {
            public readonly OptionSelectable Option;
            public readonly string[] Labels;
            public readonly Func<SettingsService, int> GetIndex;
            public readonly Action<SettingsService, int> SetIndex;

            public SelectableOptionBinding(
                OptionSelectable option,
                string[] labels,
                Func<SettingsService, int> getIndex,
                Action<SettingsService, int> setIndex)
            {
                Option = option;
                Labels = labels;
                GetIndex = getIndex;
                SetIndex = setIndex;
            }
        }

        private static readonly string[] EnhanceFXLabels =
        {
            "모두 켜기",
            "끄기",
            "음향 효과만",
            "시각 효과만"
        };

        private static readonly string[] RunedWeaponQuickSellLabels =
        {
            "경고 켜기",
            "판매 보너스 룬 제외",
            "경고 끄기"
        };

        private readonly SettingsView _view;
        private readonly SettingsService _service;
        public bool IsActivated => _view.IsActivated;
        private readonly CompositeDisposable _disposables = new();
        private SelectableOptionBinding[] _selectableBindings;
        private int _activeBindingIndex = -1;

        [Inject]
        public SettingsPresenter(SettingsView view, SettingsService service)
        {
            _view = view;
            _service = service;
        }
        public void Start()
        {
            _view.SetBGMVolume(_service.BGMVolume);
            _view.SetSFXVolume(_service.SFXVolume);
            _view.SetVibration(_service.IsVibrationEnabled);
            _view.SetScreenShake(_service.IsScreenShake);
            _view.SetQuickSellResult(_service.IsQuickSellResult);
            _view.SetRefreshNotice(_service.IsRefreshNotice);
            _view.SetHigherBidNotice(_service.IsHigherBidNotice);
            _view.SetAuctionEndNotice(_service.IsAuctionEndNotice);
            _view.SetCustomerFullNotice(_service.IsCustomerFullNotice);
#if UNITY_EDITOR
            _view.SetVersion(ZString.Format("v{0}.{1}-dev", Application.version, BuildInfo.BuildNumber));
#else
            _view.SetVersion(ZString.Format("v{0}.{1}", Application.version, BuildInfo.BuildNumber));
#endif

            // Toggle/Slider 스트림은 구독 즉시 현재 값을 발행하므로, 값을 먼저 넣고 첫 발행은 건너뜀
            _view.OnBGMValueChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetBGMVolume(val)).AddTo(_disposables);
            _view.OnSFXValueChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetSFXVolume(val)).AddTo(_disposables);
            _view.OnVibrationChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetVibration(val)).AddTo(_disposables);
            _view.OnScreenShakeChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetScreenShake(val)).AddTo(_disposables);
            _view.OnQuickSellResultChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetQuickSellResult(val)).AddTo(_disposables);
            _view.OnRefreshNoticeChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetRefreshNotice(val)).AddTo(_disposables);
            _view.OnHigherBidNoticeChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetHigherBidNotice(val)).AddTo(_disposables);
            _view.OnAuctionEndNoticeChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetAuctionEndNotice(val)).AddTo(_disposables);
            _view.OnCustomerFullNoticeChanged.Skip(1).Subscribe(this, static (val, self) => self._service.SetCustomerFullNotice(val)).AddTo(_disposables);

            InitSelectableOptions();

            _view.OnAccountLinkClick.Subscribe(this, static (_, self) => self._service.ExecuteAccountLink()).AddTo(_disposables);
            _view.OnTermsOfUseClick.Subscribe(this, static (_, self) => self._service.ExecuteTermsOfUse()).AddTo(_disposables);
            _view.OnSettingButtonClickAsObservable().Subscribe(this, static (_, self) => self._view.Show()).AddTo(_disposables);
            _view.OnCloseButtonClickAsObservable().Subscribe(this, static (_, self) => self.Hide()).AddTo(_disposables);
        }

        private void InitSelectableOptions()
        {
            _selectableBindings = new[]
            {
                new SelectableOptionBinding(
                    _view.EnhanceFX,
                    EnhanceFXLabels,
                    static s => (int)s.EnhanceFXMode,
                    static (s, i) => s.SetEnhanceFXMode((EnhanceFXMode)i)
                ),
                new SelectableOptionBinding(
                    _view.RunedWeaponQuickSell,
                    RunedWeaponQuickSellLabels,
                    static s => (int)s.RunedWeaponQuickSellMode,
                    static (s, i) => s.SetRunedWeaponQuickSellMode((RunedWeaponQuickSellMode)i)
                )
            };

            for (int i = 0; i < _selectableBindings.Length; i++)
            {
                ref readonly var binding = ref _selectableBindings[i];
                if (binding.Option == null)
                {
                    Debug.LogErrorFormat("[SettingsPresenter] Selectable option at index {0} is null", i);
                    continue;
                }

                int savedIndex = binding.GetIndex(_service);
                if ((uint)savedIndex < (uint)binding.Labels.Length)
                {
                    binding.Option.SetOptionName(binding.Labels[savedIndex]);
                }

                binding.Option.OnButtonClickAsObservable()
                    .Subscribe((self: this, bindingIndex: i), static (_, state) =>
                    {
                        state.self.OpenSelectablePanel(state.bindingIndex);
                    })
                    .AddTo(_disposables);
            }

            if (_view.OptionSelectablePanel == null)
            {
                Debug.LogError("[SettingsPresenter] OptionSelectablePanel is null");
                return;
            }

            _view.OptionSelectablePanel.OnSelectOptionNumberAsObservable
                .Subscribe(this, static (selectedIndex, self) =>
                {
                    self.ApplySelectableOption(selectedIndex);
                })
                .AddTo(_disposables);

            _view.OptionSelectablePanel.OnClosedAsObservable
                .Subscribe(this, static (_, self) =>
                {
                    self._activeBindingIndex = -1;
                })
                .AddTo(_disposables);
        }

        private void OpenSelectablePanel(int bindingIndex)
        {
            if (_view.OptionSelectablePanel == null)
            {
                Debug.LogError("[SettingsPresenter] OptionSelectablePanel is null");
                return;
            }

            if ((uint)bindingIndex >= (uint)_selectableBindings.Length) return;

            _activeBindingIndex = bindingIndex;
            ref readonly var binding = ref _selectableBindings[bindingIndex];
            _view.OptionSelectablePanel.Open(binding.Labels, binding.GetIndex(_service));
        }

        private void ApplySelectableOption(int selectedIndex)
        {
            if ((uint)_activeBindingIndex >= (uint)_selectableBindings.Length) return;

            ref readonly var binding = ref _selectableBindings[_activeBindingIndex];
            if ((uint)selectedIndex >= (uint)binding.Labels.Length) return;

            binding.SetIndex(_service, selectedIndex);
            binding.Option.SetOptionName(binding.Labels[selectedIndex]);

            CloseSelectablePanel();
        }

        private void CloseSelectablePanel(bool immediate = false)
        {
            _activeBindingIndex = -1;
            if (_view.OptionSelectablePanel != null)
            {
                _view.OptionSelectablePanel.Close(immediate);
            }
        }

        public void Show()
        {
            _view.Show();
        }
        public void Hide()
        {
            CloseSelectablePanel(true);
            _view.Hide();
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
