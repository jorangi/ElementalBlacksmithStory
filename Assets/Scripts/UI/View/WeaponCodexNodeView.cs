using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public readonly struct CodexNodeRenderInfo
    {
        public readonly SO_WeaponData WeaponData;
        public readonly Sprite IconSprite;
        public readonly bool IsUnlocked;
        public readonly bool IsSelected;

        public CodexNodeRenderInfo(SO_WeaponData weaponData, Sprite iconSprite, bool isUnlocked, bool isSelected)
        {
            WeaponData = weaponData;
            IconSprite = iconSprite;
            IsUnlocked = isUnlocked;
            IsSelected = isSelected;
        }
    }

    /// <summary>
    /// 도감 로컬 트리의 단일 무기 슬롯 뷰
    /// </summary>
    public class WeaponCodexNodeView : MonoBehaviour
    {
        [Header("UI 참조")]
        [SerializeField] private Button button;
        [SerializeField] private Image iconImage;

        [Header("상태별 프레임")]
        [SerializeField] private GameObject unlockedFrame;
        [SerializeField] private GameObject lockedFrame;
        [SerializeField] private GameObject selectedFrame;

        [Header("아이콘 색상 및 효과")]
        [SerializeField] private Color unlockedIconColor = Color.white;
        [SerializeField] private Color lockedIconColor = new Color(0.06f, 0.05f, 0.05f, 1f);
        [Tooltip("잠긴 아이콘 외곽선용 UIEffect 컴포넌트 (선택)")]
        [SerializeField] private Behaviour lockedIconEffect;

        public uint WeaponId { get; private set; }
        public RectTransform RectTransform => (RectTransform)transform;

        private readonly Subject<uint> _onClicked = new();
        public Observable<uint> OnClicked => _onClicked;

        private readonly CompositeDisposable _disposables = new();

        private void Awake()
        {
            if (button != null)
            {
                if (!button.TryGetComponent<UIButtonSound>(out _))
                {
                    button.gameObject.AddComponent<UIButtonSound>();
                }

                button.OnClickAsObservable()
                    .Subscribe(this, static (_, self) =>
                    {
                        if (self.WeaponId != 0)
                        {
                            self._onClicked.OnNext(self.WeaponId);
                        }
                    })
                    .AddTo(_disposables);
            }
        }

        public void SetData(in CodexNodeRenderInfo info)
        {
            WeaponId = info.WeaponData != null ? info.WeaponData.Id : 0u;

            if (unlockedFrame != null) unlockedFrame.SetActive(info.IsUnlocked);
            if (lockedFrame != null) lockedFrame.SetActive(!info.IsUnlocked);
            if (selectedFrame != null) selectedFrame.SetActive(info.IsSelected);
            if (lockedIconEffect != null) lockedIconEffect.enabled = !info.IsUnlocked;

            if (iconImage != null)
            {
                iconImage.sprite = info.IconSprite;
                iconImage.enabled = info.IconSprite != null;
                iconImage.color = info.IsUnlocked ? unlockedIconColor : lockedIconColor;
            }
        }

        private void OnDestroy()
        {
            _disposables.Dispose();
            _onClicked.Dispose();
        }
    }
}
