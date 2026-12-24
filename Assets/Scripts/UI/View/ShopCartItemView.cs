using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class ShopCartItemView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private TextMeshProUGUI _ea;
        [SerializeField] private Button _btn;
        [SerializeField] private Image _icon;
        [SerializeField] private Image _trashCan;
        [SerializeField] private Image _gaugeDonut;

        private readonly Subject<Unit> _onLongPressSubject = new();
        private readonly Subject<Unit> _onClickSubject = new();
        private bool _isLongPressed = false;
        private float _pointerDownTime;
        private CancellationTokenSource _cts;
        private bool _isDisposed;

        private const float CLICK_THRESHOLD = 0.3f;

        public uint ItemId { get; private set; }
        public bool IsBound { get; private set; }

        /// <summary>
        /// 길게 눌렀을 때
        /// </summary>
        public Observable<Unit> OnLongPressAsObservable() => _onLongPressSubject;

        /// <summary>
        /// 카트의 아이템 클릭
        /// </summary>
        public Observable<Unit> OnClickAsObservable() => _onClickSubject;

        /// <summary>
        /// 풀에서 꺼낼 때 아이템 정보 바인딩
        /// </summary>
        public void Bind(uint itemId, uint ea, Sprite sprite)
        {
            ItemId = itemId;
            IsBound = true;
            _isLongPressed = false;
            SetIcon(sprite);
            SetEA(ea);
        }

        /// <summary>
        /// 풀 반환 시 상태 초기화
        /// </summary>
        public void ResetForPool()
        {
            CancelHoldAnimation();
            IsBound = false;
            _isLongPressed = false;
            ItemId = 0;
            if (_icon != null)
            {
                _icon.sprite = null;
            }
        }

        /// <summary>
        /// 카트의 아이템의 아이콘을 설정
        /// </summary>
        public void SetIcon(Sprite sprite)
        {
            _icon.sprite = sprite;
        }

        /// <summary>
        /// 카트의 아이템 개수를 설정
        /// </summary>
        public void SetEA(uint ea)
        {
            _ea.SetText("x{0}", (float)ea);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_isLongPressed || (Time.unscaledTime - _pointerDownTime) >= CLICK_THRESHOLD) return;
            _onClickSubject.OnNext(Unit.Default);
        }

        /// <summary>
        /// 누름 이벤트
        /// </summary>
        public void OnPointerDown(PointerEventData e)
        {
            _pointerDownTime = Time.unscaledTime;
            _isLongPressed = false;
            StartHoldAnimationAsync().Forget();
        }

        /// <summary>
        /// 뗌 이벤트
        /// </summary>
        public void OnPointerUp(PointerEventData e)
        {
            CancelHoldAnimation();
        }

        /// <summary>
        /// 홀드 프레스 애니메이션 실행
        /// </summary>
        public async UniTask StartHoldAnimationAsync()
        {
            CancelHoldAnimation();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var ct = _cts.Token;

            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(CLICK_THRESHOLD), cancellationToken: ct);
                _isLongPressed = true;
                _trashCan.gameObject.SetActive(true);
                _gaugeDonut.gameObject.SetActive(true);
                _gaugeDonut.color = Color.white;

                float dur = 0.6f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float fill = Mathf.Clamp01(elapsed / dur);
                    _gaugeDonut.fillAmount = fill;
                    _gaugeDonut.color = new Color(1f, 1f - fill, 1f - fill);
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                }
                _onLongPressSubject.OnNext(Unit.Default);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                CancelHoldAnimation();
            }
        }

        /// <summary>
        /// 홀드 프레스 애니메이션 취소
        /// </summary>
        private void CancelHoldAnimation()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

            if (_trashCan != null) _trashCan.gameObject.SetActive(false);
            if (_gaugeDonut != null)
            {
                _gaugeDonut.fillAmount = 0f;
                _gaugeDonut.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            CancelHoldAnimation();
        }

        private void OnDestroy()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            CancelHoldAnimation();
            _onLongPressSubject.Dispose();
            _onClickSubject.Dispose();
        }
    }
}