using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class SessionView : MonoBehaviour
    {
        [SerializeField] private GameObject _returnButton;
        [SerializeField] private GameObject _sessionStar;
        [SerializeField] private TextMeshProUGUI _sessionNameText;

        private Button _cachedReturnButton;

        public Observable<Unit> OnReturnButtonClickAsObservable()
        {
            if (_cachedReturnButton == null && _returnButton != null)
            {
                _cachedReturnButton = _returnButton.GetComponent<Button>();
            }
            return _cachedReturnButton != null
                ? _cachedReturnButton.OnClickAsObservable()
                : Observable.Empty<Unit>();
        }

        public void SetSessionName(string name)
        {
            _sessionNameText.SetText(name);
            SetSessionNameAsync(name.Length).Forget();
        }
        private async UniTaskVoid SetSessionNameAsync(int strSize, CancellationToken ct = default)
        {
            _sessionNameText.maxVisibleCharacters = 0;
            for (int i = 0; i < strSize; i++)
            {
                _sessionNameText.maxVisibleCharacters = i;
                await UniTask.Delay(TimeSpan.FromMilliseconds(10), cancellationToken: ct);
            }
            _sessionNameText.maxVisibleCharacters = strSize;
        }
        public void SetSessionGoBack(bool canGoBack)
        {
            _returnButton.SetActive(canGoBack);
            _sessionStar.SetActive(!canGoBack);
        }
    }
}