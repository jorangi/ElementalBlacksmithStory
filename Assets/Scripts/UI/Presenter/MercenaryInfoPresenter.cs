using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryInfoPresenter : IDisposable, ISession
    {
        private readonly MercenaryInfoView _view;
        private readonly MercenaryStatTabPresenter _statTabPresenter;
        private readonly MercenarySkillTabPresenter _skillTabPresenter;
        private readonly MercenaryPerkTabPresenter _perkTabPresenter;
        private readonly CompositeDisposable _disposables = new();
        private readonly Subject<int> _onNavigateRequested = new();
        private readonly WeaponSpriteLoader _weaponSpriteLoader;
        private readonly NPCStandingSpriteLoader _npcSpriteLoader;
        private readonly WeaponSpriteLoader _accessorySpriteLoader;
        private const int ACCESSORY_SLOT_COUNT = 4;
        private int _standingImageRequestVersion;
        private bool _isOpen;
        private int _weaponIconRequestVersion;
        private readonly int[] _accessoryIconRequestVersions = new int[ACCESSORY_SLOT_COUNT];

        SessionNavigationService _sessionNavigationService;
        public SessionType SessionType => SessionType.MercenaryInfo;

        public bool CanGoBack => true;
        /// <summary>
        /// 좌우 버튼으로 요청한 이동 방향을 알림 (-1: 이전, 1: 다음)
        /// </summary>
        public Observable<int> OnNavigateRequestedAsObservable => _onNavigateRequested;

        [Inject]
        public MercenaryInfoPresenter(
            MercenaryInfoView view,
            MercenaryStatTabPresenter statTabPresenter,
            MercenarySkillTabPresenter skillTabPresenter,
            MercenaryPerkTabPresenter perkTabPresenter,
            WeaponSpriteLoader weaponSpriteLoader,
            WeaponSpriteLoader accessorySpriteLoader,
            NPCStandingSpriteLoader npcSpriteLoader,
            SessionNavigationService sessionNavigationService
        )
        {
            _sessionNavigationService = sessionNavigationService;
            _view = view;
            _statTabPresenter = statTabPresenter;
            _skillTabPresenter = skillTabPresenter;
            _perkTabPresenter = perkTabPresenter;
            _weaponSpriteLoader = weaponSpriteLoader;
            _accessorySpriteLoader = accessorySpriteLoader;
            _npcSpriteLoader = npcSpriteLoader;

            _view.OnLeftButtonClick()
                .Subscribe(this, static (_, self) => self.RequestNavigate(-1))
                .AddTo(_disposables);
            _view.OnRightButtonClick()
                .Subscribe(this, static (_, self) => self.RequestNavigate(1))
                .AddTo(_disposables);
            _view.OnWeaponButtonClick()
                .Subscribe(this, static (_, self) =>
                {
                }).AddTo(_disposables);
            _view.OnAccessory3ButtonClick()
                .Subscribe(this, static (_, self) =>
                {
                }).AddTo(_disposables);
            _view.OnAccessory1ButtonClick()
                .Subscribe(this, static (_, self) =>
                {
                }).AddTo(_disposables);
            _view.OnAccessory2ButtonClick()
                .Subscribe(this, static (_, self) =>
                {
                }).AddTo(_disposables);
            _view.OnAccessory4ButtonClick()
                .Subscribe(this, static (_, self) =>
                {
                }).AddTo(_disposables);
        }
        private void RequestNavigate(int direction)
        {
            // 닫히는 애니메이션 중에 눌려 화면이 다시 열리는 것을 방지
            if (!_isOpen) return;
            _onNavigateRequested.OnNext(direction);
        }
        /// <summary>
        /// 용병 정보 화면 열기, 이미 열려 있으면 표시할 용병만 교체
        /// </summary>
        /// <param name="data">용병 데이터</param>
        public void Open(MercenaryData data)
        {
            if (data == null) return;

            SetData(data);
            if (_isOpen) return;

            Show();
            _isOpen = true;
            _sessionNavigationService.PushSession(this);
        }
        /// <summary>
        /// 데이터 세팅 및 초기화
        /// </summary>
        /// <param name="data">용병 데이터</param>
        public void SetData(MercenaryData data)
        {
            _view.SetTitle(data.Title);
            _view.SetNameText(data.Name);
            _view.SetLevelText(data.Level);
            float exp = data.MaxExp == 0 ? 1f : Mathf.Clamp01((float)data.Exp / data.MaxExp);
            _view.SetExpBar(exp);

            SetWeaponIcon(data.WeaponId);
            SetStandingImage(data.Id);
            _statTabPresenter.SetData(data);
            _skillTabPresenter.SetData(data);
            _perkTabPresenter.SetData(data);
        }
        /// <summary>
        /// 용병 정보 표시
        /// </summary>
        public void Show()
        {
            _view.Show();
        }
        /// <summary>
        /// 용병 정보 숨김
        /// </summary>
        public void Hide()
        {
            _view.Hide();
        }
        /// <summary>
        /// 용병 이미지 세팅
        /// </summary>
        /// <param name="id">용병 아이디</param>
        public void SetStandingImage(uint id)
        {
            int requestVersion = ++_standingImageRequestVersion;
            if (_npcSpriteLoader.TryGetCachedSprite(id, out Sprite cachedSprite))
            {
                _view.SetStandingImage(cachedSprite);
                return;
            }

            LoadStandingImageAsync(id, requestVersion, _view.destroyCancellationToken).Forget();
        }
        /// <summary>
        /// SetStandingImage에서 이미지 캐시 타이밍 폴백 함수
        /// </summary>
        /// <param name="id">용병 아이디</param>
        /// <param name="requestVersion">요청 버전</param>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTaskVoid LoadStandingImageAsync(uint id, int requestVersion, CancellationToken ct = default)
        {
            try
            {
                Sprite sprite = await _npcSpriteLoader.GetSprite(id, ct);
                ct.ThrowIfCancellationRequested();
                if (requestVersion != _standingImageRequestVersion) return;
                _view.SetStandingImage(sprite);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogError($"[MercenaryInfoPresenter] {e.Message}");
            }
        }
        /// <summary>
        /// 무기 이미지 세팅
        /// </summary>
        /// <param name="id">무기 아이디, 0이면 빈 칸</param>
        public void SetWeaponIcon(uint id)
        {
            int requestVersion = ++_weaponIconRequestVersion;
            if (id == 0)
            {
                _view.SetWeaponIcon(null);
                return;
            }
            if (_weaponSpriteLoader.TryGetCachedSprite(id, out Sprite cachedSprite))
            {
                _view.SetWeaponIcon(cachedSprite);
                return;
            }

            LoadWeaponIconAsync(id, requestVersion, _view.destroyCancellationToken).Forget();
        }

        /// <summary>
        /// SetWeaponIcon에서 캐시 타이밍 폴백 함수
        /// </summary>
        /// <param name="id">무기 아이디</param>
        /// <param name="requestVersion">요청 버전</param>
        /// <param name="ct"></param>
        private async UniTaskVoid LoadWeaponIconAsync(uint id, int requestVersion, CancellationToken ct = default)
        {
            try
            {
                Sprite sprite = await _weaponSpriteLoader.GetSprite(id, ct);
                ct.ThrowIfCancellationRequested();
                if (requestVersion != _weaponIconRequestVersion) return;
                _view.SetWeaponIcon(sprite);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogError($"[MercenaryInfoPresenter] {e.Message}");
            }
        }

        /// <summary>
        /// 액세서리 슬롯 이미지 세팅
        /// </summary>
        /// <param name="idx">액세서리 슬롯 번호</param>
        /// <param name="id">액세서리 아이디</param>
        public void SetAccessoryIcon(int idx, uint id)
        {
            int slotIndex = idx - 1;
            if ((uint)slotIndex >= ACCESSORY_SLOT_COUNT) return;

            int requestVersion = ++_accessoryIconRequestVersions[slotIndex];
            if (_accessorySpriteLoader.TryGetCachedSprite(id, out Sprite cachedSprite))
            {
                ApplyAccessoryIcon(idx, cachedSprite);
                return;
            }

            LoadAccessoryIconAsync(idx, slotIndex, id, requestVersion, _view.destroyCancellationToken).Forget();
        }

        /// <summary>
        /// SetAccessoryIcon에서 캐시 타이밍 폴백 함수
        /// </summary>
        /// <param name="idx">액세서리 번호</param>
        /// <param name="slotIndex">내부 슬롯 번호</param>
        /// <param name="id">액세서리 아이디</param>
        /// <param name="requestVersion">요청 버전</param>
        /// <param name="ct"></param>
        private async UniTaskVoid LoadAccessoryIconAsync(int idx, int slotIndex, uint id, int requestVersion, CancellationToken ct = default)
        {
            try
            {
                Sprite sprite = await _accessorySpriteLoader.GetSprite(id, ct);
                ct.ThrowIfCancellationRequested();
                if (requestVersion != _accessoryIconRequestVersions[slotIndex]) return;
                ApplyAccessoryIcon(idx, sprite);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogError($"[MercenaryInfoPresenter] {e.Message}");
            }
        }

        /// <summary>
        /// 액세사리 아이콘 적용
        /// </summary>
        /// <param name="idx">액세서리 슬롯 번호</param>
        /// <param name="sprite">적용할 스프라이트</param>
        private void ApplyAccessoryIcon(int idx, Sprite sprite)
        {
            switch (idx)
            {
                case 1:
                    _view.SetAccessory1Icon(sprite);
                    break;
                case 2:
                    _view.SetAccessory2Icon(sprite);
                    break;
                case 3:
                    _view.SetAccessory3Icon(sprite);
                    break;
                case 4:
                    _view.SetAccessory4Icon(sprite);
                    break;
            }
        }

        public void Dispose()
        {
            _standingImageRequestVersion++;
            _weaponIconRequestVersion++;
            for (int i = 0; i < _accessoryIconRequestVersions.Length; i++)
            {
                _accessoryIconRequestVersions[i]++;
            }
            _disposables.Dispose();
            _disposables.Clear();
            _onNavigateRequested.Dispose();
        }

        public bool OnBack()
        {
            _isOpen = false;
            Hide();
            return true;
        }
    }
}