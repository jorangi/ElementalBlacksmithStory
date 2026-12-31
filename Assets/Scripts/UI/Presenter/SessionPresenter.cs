using System;
using ElementalBlacksmithStory.Core;
using R3;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    public class SessionPresenter : IStartable, IDisposable
    {
        // TODO: 추후 Unity Localization 도입 시 String Table Key 배열로 교체
        private static readonly string[] SessionNames =
        {
            "대장간",
            "던전",
            "선술집",
            "상점가",
            "도감",
            "도감 상세",
            "인벤토리",
            "잡화점",
            "장비점",
            "거래소",
            "빠른 판매",
            "룬 장착",
            "룬 합성",
            "경매",
            "거래 신청 목록",
            "거래 등록",
            "용병 정보",
            "흥정",
            "특성 고르기",
            "용병"
        };

        private readonly SessionView _view;
        private readonly SessionNavigationService _service;
        private readonly CompositeDisposable _disposables = new();
        public SessionPresenter(
            SessionView sessionView,
            SessionNavigationService service
        )
        {
            _view = sessionView;
            _service = service;
        }
        public void Start()
        {
            Bind();
        }
        private void Bind()
        {
            _service.CurrentSessionName.Subscribe(this, static (sessionType, self) =>
            {
                self._view.SetSessionName(ResolveSessionName(sessionType));
            }).AddTo(_disposables);
            _service.CanGoBack.Subscribe(this, static (canGoBack, self) =>
            {
                self._view.SetSessionGoBack(canGoBack);
            }).AddTo(_disposables);
            _view.OnReturnButtonClickAsObservable()
                .ThrottleFirst(TimeSpan.FromMilliseconds(200))
                .Subscribe(_service, static (_, service) =>
                {
                    service.TryPopSession();
                }).AddTo(_disposables);
        }
        private static string ResolveSessionName(SessionType sessionType)
        {
            int index = (int)sessionType;
            return (uint)index < (uint)SessionNames.Length ? SessionNames[index] : string.Empty;
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _disposables.Clear();
        }
    }
}