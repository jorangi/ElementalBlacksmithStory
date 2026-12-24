using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class RuneInventoryView : MonoBehaviour, IDisposable
    {
        [SerializeField] private GameObject _runeInventory;
        [SerializeField] private Transform _runeContainer;
        [SerializeField] private TMP_InputField _searchField;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _searchButton;
        [SerializeField] private Button _clearButton;
        [SerializeField] private RuneCardView _runeCardPrefab;
        private const float SHOW_DURATION = 0.2f;

        private readonly Dictionary<uint, RuneCardView> _runeCardDic = new(32);
        private readonly List<RuneCardView> _runeCards = new(32);
        private readonly CompositeDisposable _disposables = new();

        private readonly Subject<uint> _onFavoriteClickedSubject = new();
        private readonly Subject<uint> _onCardClickedSubject = new();
        private readonly Subject<uint> _onCardRightClickedSubject = new();

        public Observable<uint> OnFavoriteClicked => _onFavoriteClickedSubject;
        public Observable<uint> OnCardClicked => _onCardClickedSubject;
        public Observable<uint> OnCardRightClicked => _onCardRightClickedSubject;
        public Observable<string> OnSearchInputChanged =>
            _searchField != null ? _searchField.onValueChanged.AsObservable() : Observable.Empty<string>();
        public Observable<Unit> OnCloseClicked =>
            _closeButton != null ? _closeButton.OnClickAsObservable() : Observable.Empty<Unit>();
        public Observable<Unit> OnSearchClicked =>
            _searchButton != null ? _searchButton.OnClickAsObservable() : Observable.Empty<Unit>();
        public Observable<Unit> OnClearClicked =>
            _clearButton != null ? _clearButton.OnClickAsObservable() : Observable.Empty<Unit>();

        private static readonly Comparison<RuneCardView> RuneSortComparer = CompareRuneCards;

        private void Awake()
        {
            SetSearchActive(false);
        }

        private static int CompareRuneCards(RuneCardView a, RuneCardView b)
        {
            if (a.IsFavorite != b.IsFavorite)
            {
                return a.IsFavorite ? -1 : 1;
            }
            if (a.Grade != b.Grade)
            {
                return b.Grade.CompareTo(a.Grade);
            }
            return a.RuneId.CompareTo(b.RuneId);
        }
        /// <summary>
        /// 룬 카드를 생성
        /// </summary>
        /// <param name="data"></param>
        /// <param name="sprite"></param>
        /// <param name="ea"></param>
        /// <param name="isFavorite"></param>
        public void Create(SO_RuneData data, Sprite sprite, uint ea, bool isFavorite = false)
        {
            if (_runeCardDic.TryGetValue(data.Id, out var existing))
            {
                existing.SetRuneEA(ea);
                existing.SetFavorite(isFavorite);
                return;
            }

            var newCard = Instantiate(_runeCardPrefab, _runeContainer);
            newCard.SetRune(data, sprite, ea, isFavorite);

            newCard.OnFavoriteButtonClickAsObservable()
                .Subscribe((this, data.Id), static (_, state) => state.Item1._onFavoriteClickedSubject.OnNext(state.Id))
                .AddTo(_disposables);

            newCard.OnCardButtonClickAsObservable()
                .Subscribe((this, data.Id), static (_, state) => state.Item1._onCardClickedSubject.OnNext(state.Id))
                .AddTo(_disposables);

            newCard.OnCardRightClickAsObservable()
                .Subscribe((this, data.Id), static (_, state) => state.Item1._onCardRightClickedSubject.OnNext(state.Id))
                .AddTo(_disposables);

            _runeCardDic.Add(data.Id, newCard);
            _runeCards.Add(newCard);
        }
        /// <summary>
        /// 룬 카드가 존재하는지 확인
        /// </summary>
        public bool HasCard(uint runeId) => _runeCardDic.ContainsKey(runeId);

        /// <summary>
        /// 룬 카드의 수량을 설정
        /// </summary>
        /// <param name="runeId"></param>
        /// <param name="ea"></param>
        public void SetRuneAmount(uint runeId, uint ea)
        {
            if (_runeCardDic.TryGetValue(runeId, out var instance))
            {
                instance.SetRuneEA(ea);
            }
            else
            {
                Debug.LogWarning($"[RuneInventoryView] {runeId}의 룬이 인벤토리에 없습니다.");
            }
        }

        /// <summary>
        /// 룬 카드의 즐겨찾기 상태를 설정
        /// </summary>
        /// <param name="runeId"></param>
        /// <param name="isFavorite"></param>
        public void SetFavorite(uint runeId, bool isFavorite)
        {
            if (_runeCardDic.TryGetValue(runeId, out var instance))
            {
                instance.SetFavorite(isFavorite);
            }
        }

        /// <summary>
        /// 룬 카드 보이기/숨기기
        /// </summary>
        /// <param name="runeId"></param>
        /// <param name="isVisible"></param>
        public void SetCardVisible(uint runeId, bool isVisible)
        {
            if (_runeCardDic.TryGetValue(runeId, out var instance))
            {
                instance.gameObject.SetActive(isVisible);
            }
        }

        /// <summary>
        /// 룬 카드의 정렬
        /// </summary>
        public void Sort()
        {
            _runeCards.Sort(RuneSortComparer);

            for (int i = 0; i < _runeCards.Count; i++)
            {
                _runeCards[i].transform.SetSiblingIndex(i);
            }
        }
        /// <summary>
        /// 검색 오브젝트 활성화/비활성화 (닫기 버튼 및 초기화 버튼 포함)
        /// </summary>
        /// <param name="isActive"></param>
        public void SetSearchActive(bool isActive)
        {
            ClearSearchInput();

            if (_searchField != null)
            {
                _searchField.gameObject.SetActive(isActive);
            }
            if (_searchButton != null)
            {
                _searchButton.gameObject.SetActive(!isActive);
            }
            if (_closeButton != null)
            {
                _closeButton.gameObject.SetActive(isActive);
            }
            if (_clearButton != null)
            {
                _clearButton.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 검색 입력창 내용 초기화
        /// </summary>
        public void ClearSearchInput()
        {
            if (_searchField != null && !string.IsNullOrEmpty(_searchField.text))
            {
                _searchField.text = string.Empty;
            }
            UpdateClearButtonVisibility(string.Empty);
            FilterByKeyword(string.Empty);
        }

        /// <summary>
        /// 검색 입력값 유무에 따라 초기화 버튼 표시 여부를 갱신
        /// </summary>
        public void UpdateClearButtonVisibility(string keyword)
        {
            if (_clearButton == null) return;
            bool isSearchOpen = _searchField != null && _searchField.gameObject.activeSelf;
            bool hasInput = !string.IsNullOrEmpty(keyword);
            _clearButton.gameObject.SetActive(isSearchOpen && hasInput);
        }

        /// <summary>
        /// 키워드로 룬 카드 필터링
        /// </summary>
        /// <param name="keyword"></param>
        public void FilterByKeyword(string keyword)
        {
            bool isKeywordEmpty = string.IsNullOrWhiteSpace(keyword);
            for (int i = 0; i < _runeCards.Count; i++)
            {
                var card = _runeCards[i];
                if (isKeywordEmpty)
                {
                    card.gameObject.SetActive(true);
                }
                else
                {
                    bool isMatch = card.RuneName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                    card.gameObject.SetActive(isMatch);
                }
            }
        }
        public void Clear()
        {
            for (int i = 0; i < _runeCards.Count; i++)
            {
                if (_runeCards[i] != null)
                {
                    Destroy(_runeCards[i].gameObject);
                }
            }
            _runeCards.Clear();
            _runeCardDic.Clear();
        }
        // public async UniTask ShowAsync(CancellationToken ct = default)
        // {
        // }
        // public async UniTask Hide(CancellationToken ct = default)
        // {
        // }
        private void OnDestroy()
        {
            Dispose();
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _onFavoriteClickedSubject.Dispose();
            _onCardClickedSubject.Dispose();
            Clear();
            GC.SuppressFinalize(this);
        }
    }
}