using System;
using System.Collections.Generic;
using Alchemy.Inspector;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MercenaryPerkSelectView : MonoBehaviour
    {
        private const string FLIP_TEXT = "상세 설명";
        private const string SELECT_TEXT = "특성 선택";

        [BoxGroup("패널"), LabelText("패널 배경"), SerializeField]
        private Image _panel;
        [BoxGroup("패널"), LabelText("패널 색상"), SerializeField]
        private Color _panelColor;
        [BoxGroup("패널"), LabelText("열려 있는 동안 그리지 않을 뒤 화면"), SerializeField]
        private Canvas[] _coveredCanvases = Array.Empty<Canvas>();

        [BoxGroup("카드 캐러셀"), LabelText("카드 컨테이너"), SerializeField]
        private RectTransform _cardContainer;
        [BoxGroup("카드 캐러셀"), LabelText("특성 카드 프리팹"), SerializeField]
        private MercenaryPerkCardView _cardPrefab;
        [BoxGroup("카드 캐러셀"), LabelText("카드 사이 간격"), SerializeField]
        private float _cardGap = 10f;
        [BoxGroup("카드 캐러셀"), LabelText("옆 카드 크기"), Range(0.3f, 1f), SerializeField]
        private float _sideScale = 0.75f;
        [BoxGroup("카드 캐러셀"), LabelText("옆 카드 어둡기"), Range(0f, 1f), SerializeField]
        private float _sideDim = 0.5f;
        [BoxGroup("카드 캐러셀"), LabelText("옆 카드 기울기(도)"), Range(0f, 60f), SerializeField]
        private float _sideTilt = 25f;
        [BoxGroup("카드 캐러셀"), LabelText("넘기기 시간"), SerializeField]
        private float _snapDuration = 0.4f;
        [BoxGroup("카드 캐러셀"), LabelText("왼쪽 버튼"), SerializeField]
        private Button _leftButton;
        [BoxGroup("카드 캐러셀"), LabelText("오른쪽 버튼"), SerializeField]
        private Button _rightButton;

        [BoxGroup("다시 뽑기"), LabelText("한 장을 걷어 올리는 시간"), Min(0.01f), SerializeField]
        private float _collectDuration = 0.22f;
        [BoxGroup("다시 뽑기"), LabelText("다음 장을 걷는 간격"), Min(0f), SerializeField]
        private float _collectInterval = 0.14f;
        [BoxGroup("다시 뽑기"), LabelText("다 걷고 던지기까지 쉬는 시간"), Min(0f), SerializeField]
        private float _dealDelay = 0.15f;
        [BoxGroup("다시 뽑기"), LabelText("한 장이 날아오는 시간"), Min(0.01f), SerializeField]
        private float _dealDuration = 0.25f;
        [BoxGroup("다시 뽑기"), LabelText("다음 장을 던지는 간격"), Min(0f), SerializeField]
        private float _dealInterval = 0.18f;

        [BoxGroup("하단 버튼"), LabelText("다시 뽑기 버튼"), SerializeField]
        private Button _rerollButton;
        [BoxGroup("하단 버튼"), LabelText("선택하기 버튼"), SerializeField]
        private Button _selectButton;
        [BoxGroup("하단 버튼"), LabelText("선택하기 버튼 텍스트"), SerializeField]
        private TextMeshProUGUI _selectButtonText;

        private MercenaryPerkCardView[] _cards = Array.Empty<MercenaryPerkCardView>();
        private MotionHandle _snapHandle;
        private MotionHandle _shuffleHandle;
        private IReadOnlyList<SO_PerkData> _pendingPerks;
        private int _cardCount;
        private float _position;
        private float _deckHeight;
        private float _collectEndTime;
        private int _collectedCount;
        private int _dealtCount;
        private readonly Subject<int> _onCardCollected = new();
        private readonly Subject<int> _onCardDealt = new();

        /// <summary>
        /// 가운데에 놓인 카드 번호
        /// </summary>
        public int SelectedIndex { get; private set; } = -1;

        /// <summary>
        /// 다시 뽑기 애니메이션이 진행 중인지 여부
        /// </summary>
        public bool IsShuffling { get; private set; }

        public Observable<Unit> OnRerollClickAsObservable() => _rerollButton.OnClickAsObservable();
        public Observable<Unit> OnSelectClickAsObservable() => _selectButton.OnClickAsObservable();

        /// <summary>
        /// 다시 뽑기에서 카드를 한 장 걷어 올릴 때마다 카드 번호를 알림
        /// </summary>
        public Observable<int> OnCardCollectedAsObservable => _onCardCollected;
        /// <summary>
        /// 다시 뽑기에서 카드를 한 장 던질 때마다 카드 번호를 알림
        /// </summary>
        public Observable<int> OnCardDealtAsObservable => _onCardDealt;

        // 가운데 카드와 바로 옆 카드 중심 사이의 거리. 크기가 선형으로 변하므로 넘기는 중에도 카드가 겹치지 않음
        private float CardSpacing => _cardPrefab.Rect.rect.width * (1f + _sideScale) * 0.5f + _cardGap;

        private void Awake()
        {
            _onCardCollected.AddTo(this);
            _onCardDealt.AddTo(this);

            _leftButton.OnClickAsObservable()
                .Subscribe(this, static (_, self) => self.SnapTo(self.SelectedIndex - 1))
                .AddTo(this);
            _rightButton.OnClickAsObservable()
                .Subscribe(this, static (_, self) => self.SnapTo(self.SelectedIndex + 1))
                .AddTo(this);
        }

        public void Show()
        {
            _panel.color = _panelColor;
            gameObject.SetActive(true);
            SetCoveredRendering(false);
        }

        public void Hide()
        {
            CancelSnap();
            CancelShuffle();
            ResetFlips();
            gameObject.SetActive(false);
            SetCoveredRendering(true);
        }
        /// <summary>
        /// 후보 카드 표시. 가운데 카드부터 보여줌
        /// </summary>
        public void SetCards(IReadOnlyList<SO_PerkData> perks)
        {
            CancelSnap();
            CancelShuffle();
            ApplyCards(perks);
            ApplyLayout(_position);
        }

        /// <summary>
        /// 카드를 화면 위로 한 장씩 걷어 올린 뒤, 새 후보를 위에서 한 장씩 던져 놓음
        /// </summary>
        /// <param name="perks">새 후보. 카드를 다 걷은 순간에 읽으므로 끝날 때까지 바꾸면 안 됨</param>
        public void ShuffleCards(IReadOnlyList<SO_PerkData> perks)
        {
            if (_cardCount == 0 || perks.Count == 0)
            {
                SetCards(perks);
                return;
            }

            CancelSnap();
            CancelShuffle();
            IsShuffling = true;
            _pendingPerks = perks;
            _collectedCount = 0;
            _dealtCount = 0;
            _collectEndTime = _collectInterval * (_cardCount - 1) + _collectDuration;
            RefreshFlippable();
            _deckHeight = GetDeckHeight();
            float duration = _collectEndTime + _dealDelay + _dealInterval * (perks.Count - 1) + _dealDuration;
            _shuffleHandle = LMotion.Create(0f, duration, duration)
                .Bind(this, static (elapsed, self) => self.ApplyShuffle(elapsed))
                .AddTo(this);
        }

        /// <summary>
        /// 모든 카드에 같은 용병 그림 적용
        /// </summary>
        public void SetCharacter(Sprite sprite, in SpriteFocus focus)
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i].SetCharacter(sprite, focus);
            }
        }

        /// <summary>
        /// 가운데 카드의 뒷면 보여주기. 앞면이면 뒤집기 시작
        /// </summary>
        /// <returns>뒷면이 이미 다 보이면 true</returns>
        public bool RevealSelectedCard()
        {
            if (IsShuffling || (uint)SelectedIndex >= (uint)_cardCount) return false;
            MercenaryPerkCardView card = _cards[SelectedIndex];
            if (!card.IsFlipped)
            {
                card.SetFlipped(true);
                return false;
            }
            return card.IsBackRevealed;
        }

        private void SnapTo(int index)
        {
            if (IsShuffling || (uint)index >= (uint)_cardCount) return;
            CancelSnap();
            _cards[SelectedIndex].SetFlipped(false);
            SelectedIndex = index;
            RefreshMoveButtons();
            RefreshFlippable();
            RefreshSelectButton();
            _snapHandle = LMotion.Create(_position, SelectedIndex, _snapDuration)
                .WithEase(Ease.OutBack)
                .Bind(this, static (position, self) => self.ApplyLayout(position))
                .AddTo(this);
        }

        private void ApplyShuffle(float elapsed)
        {
            if (elapsed < _collectEndTime)
            {
                while (_collectedCount < _cardCount && elapsed >= _collectInterval * _collectedCount)
                {
                    _onCardCollected.OnNext(_collectedCount++);
                }

                for (int i = 0; i < _cardCount; i++)
                {
                    // 점점 빨라지며 올라감
                    float collect = Mathf.Clamp01((elapsed - _collectInterval * i) / _collectDuration);
                    PlaceCard(i, collect * collect);
                }
                return;
            }

            if (_pendingPerks != null)
            {
                ApplyCards(_pendingPerks);
                _pendingPerks = null;
            }

            // 쉬는 동안에는 음수라 모든 카드가 화면 밖에서 기다림
            float dealElapsed = elapsed - _collectEndTime - _dealDelay;
            while (_dealtCount < _cardCount && dealElapsed >= _dealInterval * _dealtCount)
            {
                _onCardDealt.OnNext(_dealtCount++);
            }

            bool isFinished = true;
            for (int i = 0; i < _cardCount; i++)
            {
                // 빠르게 날아와 제자리에서 미끄러지듯 멈춤
                float remaining = 1f - Mathf.Clamp01((dealElapsed - _dealInterval * i) / _dealDuration);
                // 나눗셈 오차로 마지막 프레임에 끝나지 않은 것으로 판단하지 않도록 함
                if (remaining < 0.0001f) remaining = 0f;
                isFinished &= remaining <= 0f;
                remaining *= remaining * remaining;
                PlaceCard(i, remaining);
            }

            if (!isFinished) return;
            IsShuffling = false;
            RefreshFlippable();
        }

        // 카드가 화면 위로 완전히 벗어나는 높이
        private float GetDeckHeight()
        {
            RectTransform panelRect = _panel.rectTransform;
            float panelTop = _cardContainer.InverseTransformPoint(
                panelRect.TransformPoint(new Vector3(0f, panelRect.rect.yMax, 0f))).y;
            return panelTop + _cardPrefab.Rect.rect.height * 0.5f;
        }

        // 카드 내용과 선택 상태만 바꾸고 배치는 하지 않음
        private void ApplyCards(IReadOnlyList<SO_PerkData> perks)
        {
            ResetFlips();
            _cardCount = perks.Count;
            EnsureCards(_cardCount);
            for (int i = 0; i < _cards.Length; i++)
            {
                bool isUsed = i < _cardCount;
                _cards[i].gameObject.SetActive(isUsed);
                if (isUsed)
                {
                    _cards[i].SetPerk(perks[i], _panelColor);
                }
            }

            SelectedIndex = _cardCount > 0 ? _cardCount / 2 : -1;
            _position = Mathf.Max(0, SelectedIndex);
            RefreshMoveButtons();
            RefreshFlippable();
            RefreshSelectButton();
        }

        private void ApplyLayout(float position)
        {
            _position = position;
            for (int i = 0; i < _cardCount; i++)
            {
                PlaceCard(i, 0f);
            }
        }

        /// <param name="index">카드 번호</param>
        /// <param name="lift">제자리에서 화면 위 카드 더미 쪽으로 떨어진 정도. 0이면 제자리, 1이면 화면 밖</param>
        private void PlaceCard(int index, float lift)
        {
            float offset = index - _position;
            float direction = Mathf.Clamp(offset, -1f, 1f);
            float side = Mathf.Abs(direction);
            _cards[index].SetPlacement(
                new Vector2(offset * CardSpacing * (1f - lift), _deckHeight * lift),
                Mathf.Lerp(1f, _sideScale, side),
                side * _sideDim,
                direction * _sideTilt);
        }

        // 더 넘길 카드가 없는 쪽 버튼은 누를 수 없게 함
        private void RefreshMoveButtons()
        {
            _leftButton.interactable = SelectedIndex > 0;
            _rightButton.interactable = SelectedIndex < _cardCount - 1;
        }

        // 가운데 카드의 내용을 보기 전에는 뒤집기 버튼으로 표시
        private void RefreshSelectButton()
        {
            bool isFlipped = (uint)SelectedIndex < (uint)_cardCount && _cards[SelectedIndex].IsFlipped;
            _selectButtonText.SetText(isFlipped ? SELECT_TEXT : FLIP_TEXT);
        }

        // 가운데 카드만 뒤집을 수 있음
        private void RefreshFlippable()
        {
            for (int i = 0; i < _cardCount; i++)
            {
                _cards[i].SetFlippable(!IsShuffling && i == SelectedIndex);
            }
        }

        // 카드가 꺼지기 전에 앞면으로 되돌림. 꺼지는 도중에는 앞뒷면 오브젝트를 켜고 끌 수 없음
        private void ResetFlips()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i].SetFlipped(false, true);
            }
        }

        private void EnsureCards(int count)
        {
            int previousCount = _cards.Length;
            if (count <= previousCount) return;

            Array.Resize(ref _cards, count);
            for (int i = previousCount; i < count; i++)
            {
                _cards[i] = Instantiate(_cardPrefab, _cardContainer);
                _cards[i].IsFlippedAsObservable
                    .Skip(1)
                    .Subscribe(this, static (_, self) => self.RefreshSelectButton())
                    .AddTo(this);
            }
        }

        // 뒤 화면의 상태는 유지한 채 그리기만 켜고 끔
        private void SetCoveredRendering(bool isRendering)
        {
            for (int i = 0; i < _coveredCanvases.Length; i++)
            {
                _coveredCanvases[i].enabled = isRendering;
            }
        }

        private void CancelSnap()
        {
            if (_snapHandle.IsActive()) _snapHandle.Cancel();
        }

        private void CancelShuffle()
        {
            if (_shuffleHandle.IsActive()) _shuffleHandle.Cancel();
            _pendingPerks = null;
            IsShuffling = false;
        }
    }
}
