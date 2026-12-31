using System;
using ElementalBlacksmithStory.Events;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 모바일 백그라운드 진입/복귀 시 경과 시간을 측정하여 AppResumedEvent를 발행
    /// </summary>
    public class AppLifecycleHandler : MonoBehaviour
    {
        private const double MIN_ELAPSED_SECONDS = 1.0;
        private const double MAX_ELAPSED_SECONDS = 86400.0; // 24시간 상한

        private IPublisher<AppResumedEvent> _appResumedPublisher;
        private DateTime _pausedUtcTime;
        private bool _isPaused;

        [Inject]
        public void Construct(IPublisher<AppResumedEvent> appResumedPublisher)
        {
            _appResumedPublisher = appResumedPublisher;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            HandlePauseStateChanged(pauseStatus);
        }

#if UNITY_EDITOR
        private void OnApplicationFocus(bool hasFocus)
        {
            HandlePauseStateChanged(!hasFocus);
        }
#endif

        private void HandlePauseStateChanged(bool isPaused)
        {
            if (isPaused)
            {
                if (_isPaused) return;
                _isPaused = true;
                _pausedUtcTime = DateTime.UtcNow;
                return;
            }

            if (!_isPaused) return;
            _isPaused = false;

            double elapsed = (DateTime.UtcNow - _pausedUtcTime).TotalSeconds;
            if (elapsed < MIN_ELAPSED_SECONDS) return;

            if (elapsed > MAX_ELAPSED_SECONDS)
            {
                elapsed = MAX_ELAPSED_SECONDS;
            }

            _appResumedPublisher?.Publish(new AppResumedEvent(elapsed));
        }

        /// <summary>
        /// 앱 완전 종료 후 재접속 시 마지막 저장 시각 기준 오프라인 경과 시간을 적용합니다.
        /// </summary>
        public void ApplyOfflineElapsedTime(DateTime lastSavedUtcTime)
        {
            // TODO: 세이브 시스템 도입 후 마지막 저장 시각과 DateTime.UtcNow의 차이를 계산하여
            //       AppResumedEvent 발행 또는 각 서비스의 오프라인 복원 로직과 연동
        }
    }
}
