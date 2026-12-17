using System.Threading;
using Cysharp.Threading.Tasks;
using ElementalBlacksmithStory.Core;
using ElementalBlacksmithStory.Data;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public readonly struct CodexNodeRenderInfo
    {
        public readonly SO_WeaponData WeaponData;
        public readonly bool IsUnlocked;
        public readonly bool IsSelected;

        public CodexNodeRenderInfo(SO_WeaponData weaponData, bool isUnlocked, bool isSelected)
        {
            WeaponData = weaponData;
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
        private CancellationTokenSource _spriteLoadCts;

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

        public void SetData(in CodexNodeRenderInfo info, WeaponSpriteLoader spriteLoader)
        {
            uint nextId = info.WeaponData != null ? info.WeaponData.Id : 0u;
            bool isSameWeapon = WeaponId == nextId && iconImage != null && iconImage.sprite != null;
            WeaponId = nextId;

            if (unlockedFrame != null) unlockedFrame.SetActive(info.IsUnlocked);
            if (lockedFrame != null) lockedFrame.SetActive(!info.IsUnlocked);
            if (selectedFrame != null) selectedFrame.SetActive(info.IsSelected);
            if (lockedIconEffect != null) lockedIconEffect.enabled = !info.IsUnlocked;

            bool showColor = info.IsUnlocked;
            if (iconImage != null)
            {
                iconImage.color = showColor ? unlockedIconColor : lockedIconColor;
                if (nextId == 0)
                {
                    iconImage.sprite = null;
                    iconImage.enabled = false;
                }
            }

            if (isSameWeapon || nextId == 0 || spriteLoader == null)
            {
                return;
            }

            CancelSpriteLoad();
            _spriteLoadCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            LoadSpriteAsync(nextId, spriteLoader, showColor, _spriteLoadCts.Token).Forget();
        }

        private async UniTaskVoid LoadSpriteAsync(uint weaponId, WeaponSpriteLoader spriteLoader, bool showColor, CancellationToken ct)
        {
            if (iconImage == null || spriteLoader == null || weaponId == 0) return;

            Sprite sprite = await spriteLoader.GetSprite(weaponId, ct);
            if (ct.IsCancellationRequested || this == null || WeaponId != weaponId) return;

            iconImage.sprite = sprite;
            iconImage.enabled = sprite != null;
            iconImage.color = showColor ? unlockedIconColor : lockedIconColor;
        }

        private void CancelSpriteLoad()
        {
            if (_spriteLoadCts != null)
                _spriteLoadCts.Cancel();
            {
                _spriteLoadCts.Dispose();
                _spriteLoadCts = null;
            }
        }

        private void OnDestroy()
        {
            CancelSpriteLoad();
            _disposables.Dispose();
            _onClicked.Dispose();
        }
    }
}
