using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer;
using VContainer.Unity;
namespace ElementalBlacksmithStory.UI
{
    public class RuneEquipPresenter : IDisposable, IRuneUIState, ISession
    {
        private readonly CompositeDisposable _weaponDisposable = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly UIBackPanelPresenter _uiBackPanelPresenter;
        private readonly RuneEquipView _runeEquipView;
        private Weapon _currentWeapon;

        private readonly WeaponSpriteLoader _weaponspriteLoader;
        private readonly RuneSpriteLoader _runeSpriteLoader;
        private readonly RuneInventoryPresenter _runeInventoryPresenter;
        private readonly InventoryPresenter _inventoryPresenter;
        private readonly ItemSelectInventoryStrategy _weaponSelectStrategy;
        private readonly RuneService _runeService;
        private readonly ForgeManager _forgeManager;
        private readonly IPublisher<PlaySoundEvent> _soundPublisher;
        [SerializeField] private readonly uint[] runes = new uint[3];
        private readonly uint[] _originalRunes = new uint[3];
        private readonly Dictionary<uint, SO_DialogueData> _dialogueCache = new();
        private readonly Dictionary<string, DialogueValue> _dialogueParams = new(4);
        private SO_NPCData _npcData;
        private readonly CancellationTokenSource _cts = new();
        private readonly SessionNavigationService _sessionNavigationService;

        public SessionType SessionType => SessionType.RuneEquip;
        public bool CanGoBack => true;

        [Inject]
        public RuneEquipPresenter(
            UIBackPanelPresenter uiBackPanelPresenter,
            RuneEquipView runeEquipView,
            RuneInventoryPresenter runeInventoryPresenter,
            WeaponSpriteLoader weaponspriteLoader,
            RuneSpriteLoader runeSpriteLoader,
            IPublisher<PlaySoundEvent> soundPublisher,
            SessionNavigationService sessionNavigationService,
            RuneService runeService = null,
            ForgeManager forgeManager = null,
            InventoryPresenter inventoryPresenter = null
        )
        {
            _uiBackPanelPresenter = uiBackPanelPresenter;
            _runeEquipView = runeEquipView;
            _runeInventoryPresenter = runeInventoryPresenter;
            _weaponspriteLoader = weaponspriteLoader;
            _runeSpriteLoader = runeSpriteLoader;
            _runeService = runeService;
            _forgeManager = forgeManager;
            _soundPublisher = soundPublisher;
            _inventoryPresenter = inventoryPresenter;
            _sessionNavigationService = sessionNavigationService;
            _weaponSelectStrategy = new ItemSelectInventoryStrategy(
                OnItemSelectedFromInventory,
                InventoryTabMask.Equipment,
                "변경");

            for (int i = 0; i < runes.Length; i++)
            {
                int index = i;
                _runeEquipView.OnRuneSlotButtonAsObservable(index)
                    .Subscribe((this, index), static (_, state) =>
                    {
                        if (state.index >= state.Item1.ActiveSocketCount) return;
                        state.Item1.selectedSocketIndex = state.index;
                        state.Item1._runeEquipView.SelectSocket(state.index);
                    })
                    .AddTo(_disposables);

                _runeEquipView.OnRuneSlotRightClickAsObservable(index)
                    .Subscribe((this, index), static (_, state) => state.Item1.UnequipRune(state.index))
                    .AddTo(_disposables);
            }
            selectedSocketIndex = -1;
            _runeEquipView.SelectSocket(-1);

            _runeEquipView.OnCancelButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.CancelDraftRunes();
                    self.CloseSession();
                })
                .AddTo(_disposables);

            _runeEquipView.OnApplyButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self.ApplyRunes();
                    self._soundPublisher.Publish(new PlaySoundEvent(40108));
                })
                .AddTo(_disposables);

            _runeEquipView.OnChangeWeaponButtonAsObservable()
                .Subscribe(this, static (_, self) =>
                {
                    self._inventoryPresenter?.Show(self._weaponSelectStrategy);
                })
                .AddTo(_disposables);
        }

        private void OnItemSelectedFromInventory(IIdentifiable item)
        {
            if (item is Weapon weapon)
            {
                SetWeapon(weapon);
            }
        }
        private int ActiveSocketCount => _currentWeapon != null
            ? Mathf.Clamp(_currentWeapon.ActiveRuneSlotCount, 0, runes.Length)
            : 0;

        public void SetWeapon(Weapon weapon)
        {
            this._currentWeapon = weapon;

            _weaponDisposable.Clear();
            if (_currentWeapon != null)
            {
                int activeCount = ActiveSocketCount;
                _runeEquipView.SetSocketCount(activeCount);
                SelectDefaultSocket(activeCount);
                UpdateWeaponViewAsync(_currentWeapon).Forget();

                _currentWeapon.OnRuneSlotChanged.Subscribe(this, static (e, self) =>
                {
                    int clamped = Mathf.Clamp(e, 0, self.runes.Length);
                    self._runeEquipView.SetSocketCount(clamped);
                    if (self.selectedSocketIndex < 0 || self.selectedSocketIndex >= clamped)
                    {
                        self.SelectDefaultSocket(clamped);
                    }
                    self.RefreshRuneSpritesAsync().Forget();
                }).AddTo(_weaponDisposable);

                _currentWeapon.OnRuneChanged.Subscribe(this, static (e, self) => self.RuneChanged(e.socketIndex, e.rune).Forget())
                                            .AddTo(_weaponDisposable);

                SyncRunesFromWeapon();
            }
        }

        private void SelectDefaultSocket(int activeCount)
        {
            selectedSocketIndex = activeCount > 0 ? 0 : -1;
            _runeEquipView.SelectSocket(selectedSocketIndex);
        }
        private async UniTaskVoid UpdateWeaponViewAsync(Weapon weapon)
        {
            if (weapon == null || weapon.Data == null) return;
            Sprite sprite = await _weaponspriteLoader.GetSprite(weapon.WeaponId);
            _runeEquipView.SetWeapon(sprite, weapon.DisplayName);
            _runeEquipView.SetWeaponAttribute(ElementTypeHelper.FormatAttributes(weapon.Data.elementTypes));
        }
        public void Show()
        {
            if (_forgeManager != null && _forgeManager.CurrentWeapon != null)
            {
                SetWeapon(_forgeManager.CurrentWeapon);
            }
            else
            {
                SyncRunesFromWeapon();
            }
            _sessionNavigationService.PushSession(this);
            _uiBackPanelPresenter.Show();
            _runeEquipView.Show().Forget();
            _runeInventoryPresenter.SetRuneUIState(this);
            PublishDialogue(DialogueType.Open);
        }
        /// <summary>
        /// 세션 기록을 되돌리며 창을 닫습니다. 되돌릴 세션이 없으면 창만 닫습니다.
        /// </summary>
        private void CloseSession()
        {
            if (!_sessionNavigationService.TryPopSession())
            {
                Hide();
            }
        }
        public void Hide()
        {
            _uiBackPanelPresenter.Hide();
            _runeEquipView.Hide().Forget();
        }
        /// <summary>
        /// 무기로부터 룬 동기화하는 함수
        /// </summary>
        private void SyncRunesFromWeapon()
        {
            for (int i = 0; i < runes.Length; i++)
            {
                uint orig = GetOriginalRuneId(i);
                _originalRunes[i] = orig;
                runes[i] = orig;
            }
            RefreshRuneSpritesAsync().Forget();
            _runeInventoryPresenter.SyncDraftRunes(runes, _originalRunes);
        }

        private uint GetOriginalRuneId(int socketIndex)
        {
            if (_currentWeapon == null || socketIndex < 0 || socketIndex >= ActiveSocketCount)
            {
                return 0;
            }

            Rune rune = _currentWeapon.GetRune(socketIndex);
            return (rune != null && rune.Data != null) ? rune.ItemId : 0;
        }
        /// <summary>
        /// 룬 스프라이트 갱신 함수
        /// </summary>
        /// <returns></returns>
        private async UniTaskVoid RefreshRuneSpritesAsync()
        {
            for (int i = 0; i < runes.Length; i++)
            {
                uint id = runes[i];
                if (id != 0)
                {
                    Sprite sprite = await _runeSpriteLoader.GetSprite(id);
                    _runeEquipView.SetRuneSprite(i, sprite);
                }
                else
                {
                    _runeEquipView.SetRuneSprite(i, null);
                }
            }
        }

        /// <summary>
        /// 현재 무기의 룬 상태와 동기화
        /// </summary>
        /// <param name="socketIndex"></param>
        /// <param name="e"></param>
        /// <returns></returns>
        private async UniTask RuneChanged(int socketIndex, Rune e)
        {
            if (e != null && e.Data != null)
            {
                Sprite sprite = await _runeSpriteLoader.GetSprite(e.Data.Id);
                _runeEquipView.SetRuneSprite(socketIndex, sprite);
            }
            else
            {
                _runeEquipView.SetRuneSprite(socketIndex, null);
            }
        }
        private int selectedSocketIndex;
        /// <summary>
        /// 룬을 장착 UI에서 변경하는 함수(Apply 이전)
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        public async UniTask ChangeRune(uint runeId)
        {
            if (_currentWeapon == null || selectedSocketIndex < 0 || selectedSocketIndex >= ActiveSocketCount) return;

            runes[selectedSocketIndex] = runeId;
            _runeInventoryPresenter.SyncDraftRunes(runes, _originalRunes);

            Sprite sprite = await _runeSpriteLoader.GetSprite(runeId);
            _runeEquipView.SetRuneSprite(selectedSocketIndex, sprite);
            PublishDialogue(DialogueType.CostChanged);
        }
        /// <summary>
        /// 슬롯 우클릭 시 해당 슬롯의 룬을 임시 해제
        /// </summary>
        /// <param name="socketIndex"></param>
        public void UnequipRune(int socketIndex)
        {
            if (_currentWeapon == null || socketIndex < 0 || socketIndex >= ActiveSocketCount) return;

            uint currentRune = runes[socketIndex];
            if (currentRune == 0) return;

            selectedSocketIndex = socketIndex;
            _runeEquipView.SelectSocket(socketIndex);

            runes[socketIndex] = 0;
            _runeInventoryPresenter.SyncDraftRunes(runes, _originalRunes);

            _runeEquipView.SetRuneSprite(socketIndex, null);
            PublishDialogue(DialogueType.CostChanged);
            _soundPublisher.Publish(new PlaySoundEvent(40106));
        }

        /// <summary>
        /// 모든 임시 슬롯에 장착한 룬을 취소하고 원복
        /// </summary>
        public void CancelDraftRunes()
        {
            _runeInventoryPresenter.ClearDraft();
            SyncRunesFromWeapon();
            SelectDefaultSocket(ActiveSocketCount);
        }

        /// <summary>
        /// 임시 슬롯에 장착된 룬을 무기에 실제 장착 및 인벤토리 반영
        /// </summary>
        public void ApplyRunes()
        {
            if (_currentWeapon == null) return;

            if (_runeService != null)
            {
                if (!_runeService.TryApplyRunes(_currentWeapon, runes, out var result, out ulong spentCost))
                {
                    if (result == ApplyRuneResult.NotEnoughMoney)
                    {
                        PublishDialogue(DialogueType.NotEnoughMoney);
                    }
                    else if (result == ApplyRuneResult.NoChanges)
                    {
                        CloseSession();
                    }
                    return;
                }
                PublishDialogue(DialogueType.EquipSuccess);
            }

            _runeInventoryPresenter.ClearDraft();
            SyncRunesFromWeapon();
            SelectDefaultSocket(ActiveSocketCount);
            CloseSession();
        }

        private enum DialogueType : uint
        {
            Open = 600816,
            CostChanged = 600817,
            NotEnoughMoney = 600818,
            EquipSuccess = 600819
        }

        private void PublishDialogue(DialogueType type)
        {
            IReadOnlyDictionary<string, DialogueValue> parameters = null;

            switch (type)
            {
                case DialogueType.CostChanged:
                    if (_runeService != null && _currentWeapon != null)
                    {
                        ulong cost = _runeService.CalculateEquipCost(_currentWeapon, runes);
                        if (cost == 0)
                        {
                            SetDialogueByIdAsync((uint)DialogueType.Open, ct: _cts.Token).Forget();
                            return;
                        }
                        _dialogueParams.Clear();
                        _dialogueParams["cost"] = cost;
                        _dialogueParams["costText"] = CurrencyFormatHelper.FormatKoreanUnit(cost);
                        parameters = _dialogueParams;
                    }
                    else
                    {
                        SetDialogueByIdAsync((uint)DialogueType.Open, ct: _cts.Token).Forget();
                        return;
                    }
                    break;
            }

            SetDialogueByIdAsync((uint)type, parameters, ct: _cts.Token).Forget();
        }

        private async UniTask<SO_NPCData> GetNPCDataAsync(uint speakerId, CancellationToken ct = default)
        {
            if (speakerId == 0) return null;
            if (_npcData != null) return _npcData;

            try
            {
                var handle = Addressables.LoadAssetAsync<SO_NPCData>(speakerId.ToString());
                _npcData = await handle.ToUniTask(cancellationToken: ct);
                return _npcData;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RuneEquipPresenter] NPC 데이터({speakerId}) 로드 실패: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// 대사 ID로 SO_DialogueData를 로드하고 조건문, 플레이스홀더, 한국어 조사를 파싱하여 출력합니다.
        /// </summary>
        public async UniTask SetDialogueByIdAsync(uint dialogueId, IReadOnlyDictionary<string, DialogueValue> parameters = null, int lineIndex = 0, CancellationToken ct = default)
        {
            try
            {
                if (!_dialogueCache.TryGetValue(dialogueId, out var dialogueData) || dialogueData == null)
                {
                    var handle = Addressables.LoadAssetAsync<SO_DialogueData>(dialogueId.ToString());
                    dialogueData = await handle.ToUniTask(cancellationToken: ct);
                    if (dialogueData != null)
                    {
                        _dialogueCache[dialogueId] = dialogueData;
                    }
                }

                if (dialogueData != null && dialogueData.contents != null && dialogueData.contents.Count > 0)
                {
                    if (lineIndex < 0 || lineIndex >= dialogueData.contents.Count)
                    {
                        lineIndex = 0;
                    }

                    var line = dialogueData.contents[lineIndex];
                    if (line.speakerId != 0)
                    {
                        var npcData = await GetNPCDataAsync(line.speakerId, ct);
                        if (npcData != null)
                        {
                            _runeEquipView.SetNPCName(npcData.NpcName);
                        }
                    }

                    string formattedText = line.GetFormattedText(parameters);
                    _runeEquipView.SetDialogue(formattedText);
                }
                else
                {
                    Debug.LogWarning($"[RuneEquipPresenter] 대사 데이터({dialogueId})를 찾을 수 없습니다.");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RuneEquipPresenter] 대사 데이터({dialogueId}) 로드 실패: {ex.Message}");
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _disposables.Dispose();
            _weaponDisposable.Dispose();
            GC.SuppressFinalize(this);
        }

        public bool OnBack()
        {
            Hide();
            return true;
        }
    }
}