using System;
using System.Collections.Generic;
using R3;

namespace ElementalBlacksmithStory.Core
{
    public class SessionNavigationService : IDisposable
    {
        private readonly struct SessionEntry
        {
            public readonly SessionType SessionType;
            public readonly bool CanGoBack;
            public readonly ISession Session;

            public SessionEntry(SessionType sessionType, bool canGoBack, ISession session)
            {
                SessionType = sessionType;
                CanGoBack = canGoBack;
                Session = session;
            }
        }
        private readonly Stack<SessionEntry> _entries = new();
        private readonly ReactiveProperty<SessionType> _currentSessionType = new(SessionType.Forge);
        private readonly ReactiveProperty<bool> _canGoBack = new(false);
        public ReadOnlyReactiveProperty<SessionType> CurrentSessionName => _currentSessionType;
        public ReadOnlyReactiveProperty<bool> CanGoBack => _canGoBack;

        public void PushSession(ISession session)
        {
            if (session == null) return;
            PushSession(session.SessionType, session.CanGoBack, session);
        }

        public void PushSession(SessionType sessionType, bool canGoBack = true, ISession session = null)
        {
            if (!canGoBack)
            {
                // 루트 세션 전환 시 열려 있던 하위 세션을 모두 닫고 스택을 비움
                while (_entries.Count > 0)
                {
                    SessionEntry entry = _entries.Pop();
                    if (entry.Session != null)
                    {
                        ForceCloseSession(entry.Session);
                    }
                }
            }
            _entries.Push(new SessionEntry(sessionType, canGoBack, session));
            UpdateCurrentSession();
        }
        /// <summary>
        /// 최상단 세션을 뒤로가기 처리 없이 새 세션으로 교체합니다. 이미 스스로 화면을 닫은 세션에서 다음 화면으로 이어질 때 사용합니다.
        /// </summary>
        public void ReplaceSession(ISession session)
        {
            if (session == null) return;
            if (_entries.Count > 1)
            {
                _entries.Pop();
            }
            _entries.Push(new SessionEntry(session.SessionType, session.CanGoBack, session));
            UpdateCurrentSession();
        }
        public bool TryPopSession()
        {
            if (_entries.Count <= 1) return false;

            SessionEntry top = _entries.Peek();
            if (top.Session != null && !top.Session.OnBack())
            {
                return true;
            }

            _entries.Pop();
            UpdateCurrentSession();
            return true;
        }
        public void PopSession()
        {
            TryPopSession();
        }
        private static void ForceCloseSession(ISession session)
        {
            for (int i = 0; i < 8; i++)
            {
                if (session.OnBack()) return;
            }
        }
        private void UpdateCurrentSession()
        {
            SessionEntry current = _entries.Peek();
            _currentSessionType.Value = current.SessionType;
            _canGoBack.Value = current.CanGoBack;
        }
        public void Dispose()
        {
            _currentSessionType.Dispose();
            _canGoBack.Dispose();
            _entries.Clear();
        }
    }
}