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
        }
        public void SetSessionGoBack(bool canGoBack)
        {
            _returnButton.SetActive(canGoBack);
            _sessionStar.SetActive(!canGoBack);
        }
    }
}