using Alchemy.Inspector;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class TavernView : MonoBehaviour
    {
        [BoxGroup("버튼"), LabelText("용병"), SerializeField]
        private Button _mercenaryButton;
        [BoxGroup("버튼"), LabelText("게시판"), SerializeField]
        private Button _questBoardButton;
        [BoxGroup("버튼"), LabelText("소문"), SerializeField]
        private Button _rumorButton;


        [BoxGroup("Rect"), SerializeField] private SessionButtonsView _sessionButtonsView;
        private void OnEnable()
        {
            _sessionButtonsView.Show();
        }

        public Observable<Unit> OnMercenaryButtonAsObservable()
        {
            if (_mercenaryButton == null)
            {
                Debug.LogWarning("[TavernView]_mercenaryButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _mercenaryButton.OnClickAsObservable();
        }
        public Observable<Unit> OnQuestBoardButtonAsObservable()
        {
            if (_questBoardButton == null)
            {
                Debug.LogWarning("[TavernView]_questBoardButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _questBoardButton.OnClickAsObservable();
        }
        public Observable<Unit> OnRumorButtonAsObservable()
        {
            if (_rumorButton == null)
            {
                Debug.LogWarning("[TavernView]_rumorButton이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _rumorButton.OnClickAsObservable();
        }
    }
}
