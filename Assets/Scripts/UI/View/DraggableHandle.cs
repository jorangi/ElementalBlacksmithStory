using Alchemy.Inspector;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class DraggableHandle : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        [LabelText("핸들"), SerializeField] private Graphic _handle;
        [LabelText("캔버스"), SerializeField] private Canvas _rootCanvas;

        private readonly Subject<float> _dragYSubject = new();
        public Observable<float> OnDragYAsObservable => _dragYSubject;

        private readonly Subject<Unit> _dragBeginSubject = new();
        public Observable<Unit> OnDragBeginAsObservable => _dragBeginSubject;

        private readonly Subject<Unit> _dragEndSubject = new();
        public Observable<Unit> OnDragEndAsObservable => _dragEndSubject;

        private void Awake()
        {
            if (_rootCanvas == null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>(true);
                _rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            float scale = _rootCanvas != null && _rootCanvas.scaleFactor > 0f ? _rootCanvas.scaleFactor : 1f;
            _dragYSubject.OnNext(eventData.delta.y / scale);
        }
        public void OnEndDrag(PointerEventData eventData)
        {
            _dragEndSubject.OnNext(Unit.Default);
        }
        private void OnDestroy()
        {
            _dragBeginSubject.Dispose();
            _dragYSubject.Dispose();
            _dragEndSubject.Dispose();
        }

    }
}