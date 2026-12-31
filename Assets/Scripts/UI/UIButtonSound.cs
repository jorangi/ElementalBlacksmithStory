using ElementalBlacksmithStory.Events;
using MessagePipe;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.UI
{
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public class UIButtonSound : MonoBehaviour
    {
        [SerializeField] private uint _soundId = 40106;
        [SerializeField] private bool _autoBindOnClick = true;
        private IPublisher<PlaySoundEvent> _sfxPublisher;
        private Button _button;

        [Inject]
        public void Construct(IPublisher<PlaySoundEvent> sfxPublisher)
        {
            _sfxPublisher = sfxPublisher;
        }
        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_autoBindOnClick && _button != null)
            {
                _button.onClick.AddListener(PlaySound);
            }
        }
        /// <summary>
        /// 버튼 자동 바인드 설정
        /// </summary>
        /// <param name="autoBind"></param>
        public void SetAutoBindOnClick(bool autoBind)
        {
            if (_autoBindOnClick == autoBind) return;
            _autoBindOnClick = autoBind;
            if (_button != null)
            {
                if (_autoBindOnClick)
                    _button.onClick.AddListener(PlaySound);
                else
                    _button.onClick.RemoveListener(PlaySound);
            }
        }

        /// <summary>
        /// 버튼 사운드 id 설정
        /// </summary>
        /// <param name="soundId"></param>
        public void SetSoundId(uint soundId)
        {
            _soundId = soundId;
        }

        private void OnDestroy()
        {
            if (_autoBindOnClick && _button != null)
            {
                _button.onClick.RemoveListener(PlaySound);
            }
        }
        /// <summary>
        /// 버튼 사운드 재생
        /// </summary>
        public void PlaySound()
        {
            PlaySound(_soundId);
        }
        /// <summary>
        /// 버튼 사운드 id로 재생
        /// </summary>
        /// <param name="soundId">사운드 id</param>

        public void PlaySound(uint soundId)
        {
            var publisher = _sfxPublisher ?? (GlobalMessagePipe.IsInitialized ? GlobalMessagePipe.GetPublisher<PlaySoundEvent>() : null);
            if (publisher != null)
            {
                publisher.Publish(new PlaySoundEvent(soundId));
            }
            else
            {
                Debug.LogWarning($"[UIButtonSound] PlaySoundEvent Publisher를 찾을 수 없습니다. (soundId: {soundId})");
            }
        }
        /// <summary>
        /// 버튼 사운드 id로 재생, int->uint 캐스팅
        /// </summary>
        /// <param name="soundId">사운드 id</param>
        public void PlaySound(int soundId)
        {
            PlaySound((uint)soundId);
        }
    }
}
