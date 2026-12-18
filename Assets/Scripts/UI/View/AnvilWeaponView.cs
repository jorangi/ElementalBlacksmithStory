using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory
{
    public class AnvilWeaponView : MonoBehaviour
    {
        private readonly struct EnhanceStarSlot
        {
            public readonly GameObject Root;
            public readonly GameObject Filled;

            public EnhanceStarSlot(GameObject root, GameObject filled)
            {
                Root = root;
                Filled = filled;
            }
        }

        [SerializeField] private Image weaponImage;
        [SerializeField] private TextMeshProUGUI weaponName;
        [Header("진화 진행도 별 (EnhanceStars)")]
        [SerializeField] private Transform enhanceStarsContainer;
        [SerializeField] private GameObject enhanceStarPrefab;
        [Header("룬 소켓 슬롯")]
        [SerializeField] private Image[] runeSlotImages = new Image[3];
        [SerializeField] private Sprite emptySlotSprite;

        private Material _defaultMaterial;
        private readonly List<EnhanceStarSlot> _starSlots = new();
        private bool _starsInitialized;

        private void Awake()
        {
            if (weaponImage != null)
            {
                _defaultMaterial = weaponImage.material;
                weaponImage.enabled = weaponImage.sprite != null;
            }

            if (runeSlotImages != null)
            {
                for (int i = 0; i < runeSlotImages.Length; i++)
                {
                    if (runeSlotImages[i] != null)
                    {
                        if (emptySlotSprite == null && runeSlotImages[i].sprite != null)
                        {
                            emptySlotSprite = runeSlotImages[i].sprite;
                        }
                        runeSlotImages[i].gameObject.SetActive(false);
                    }
                }
            }

            EnsureStarsInitialized();
        }

        private void EnsureStarsInitialized()
        {
            if (_starsInitialized) return;
            _starsInitialized = true;

            if (enhanceStarsContainer == null) return;

            int childCount = enhanceStarsContainer.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform starTransform = enhanceStarsContainer.GetChild(i);
                if (starTransform == null) continue;
                _starSlots.Add(new EnhanceStarSlot(starTransform.gameObject, FindFilledChild(starTransform)));
            }
        }

        private static GameObject FindFilledChild(Transform starTransform)
        {
            Transform filled = starTransform.Find("EnhanceStar_Filled");
            if (filled != null) return filled.gameObject;
            return starTransform.childCount > 0 ? starTransform.GetChild(0).gameObject : null;
        }

        /// <summary>
        /// 진화 필요 강화 수치(requiredLevel)만큼 별을 표시하고, 현재 강화 수치(currentLevel)만큼 채움 상태로 갱신합니다.
        /// requiredLevel이 0 이하인 경우(최종 무기 등) 별 컨테이너를 숨깁니다.
        /// </summary>
        public void SetEnhanceStars(int currentLevel, int requiredLevel)
        {
            if (enhanceStarsContainer == null) return;
            EnsureStarsInitialized();

            if (requiredLevel <= 0)
            {
                enhanceStarsContainer.gameObject.SetActive(false);
                return;
            }

            enhanceStarsContainer.gameObject.SetActive(true);

            // 기존 배치된 별보다 더 많은 별이 필요할 때만 풀 확장
            if (_starSlots.Count < requiredLevel)
            {
                GameObject template = enhanceStarPrefab != null
                    ? enhanceStarPrefab
                    : (_starSlots.Count > 0 ? _starSlots[0].Root : null);

                if (template != null)
                {
                    while (_starSlots.Count < requiredLevel)
                    {
                        GameObject clone = Instantiate(template, enhanceStarsContainer);
                        _starSlots.Add(new EnhanceStarSlot(clone, FindFilledChild(clone.transform)));
                    }
                }
            }

            int filledCount = Mathf.Clamp(currentLevel, 0, requiredLevel);
            for (int i = 0; i < _starSlots.Count; i++)
            {
                bool visible = i < requiredLevel;
                var slot = _starSlots[i];
                if (slot.Root != null && slot.Root.activeSelf != visible)
                {
                    slot.Root.SetActive(visible);
                }

                if (visible && slot.Filled != null)
                {
                    bool filled = i < filledCount;
                    if (slot.Filled.activeSelf != filled)
                    {
                        slot.Filled.SetActive(filled);
                    }
                }
            }
        }

        public void ChangeSprite(Sprite sprite, bool hideMat = false)
        {
            if (weaponImage == null) return;

            weaponImage.sprite = sprite;
            weaponImage.enabled = sprite != null;

            if (hideMat)
            {
                weaponImage.material = null;
            }
            else if (_defaultMaterial != null)
            {
                weaponImage.material = _defaultMaterial;
            }
        }

        /// <summary>
        /// 해금된 룬 슬롯 수에 따라 슬롯 표시/숨김 설정 (0 ~ 3)
        /// </summary>
        public void SetRuneSlotCount(int slotCount)
        {
            if (runeSlotImages == null) return;
            for (int i = 0; i < runeSlotImages.Length; i++)
            {
                if (runeSlotImages[i] != null)
                {
                    runeSlotImages[i].gameObject.SetActive(i < slotCount);
                }
            }
        }

        /// <summary>
        /// 특정 소켓에 룬 스프라이트 적용 (null이면 빈 소켓 스프라이트 emptySlotSprite 복원)
        /// </summary>
        public void SetRune(int socketIndex, Sprite runeSprite)
        {
            if (runeSlotImages == null || socketIndex < 0 || socketIndex >= runeSlotImages.Length) return;

            var slotImage = runeSlotImages[socketIndex];
            if (slotImage == null) return;

            slotImage.sprite = runeSprite != null ? runeSprite : emptySlotSprite;
        }

        /// <summary>
        /// 3개 슬롯의 룬 스프라이트 상태 갱신 (슬롯 비어있을 시 빈 슬롯 이미지 적용)
        /// </summary>
        public void ChangeRuneStatus(Sprite rune1, Sprite rune2, Sprite rune3)
        {
            SetRune(0, rune1);
            SetRune(1, rune2);
            SetRune(2, rune3);
        }

        /// <summary>
        /// 해금된 슬롯 수 및 3개 룬 스프라이트 일괄 갱신
        /// </summary>
        public void ChangeRuneStatus(int slotCount, Sprite rune1, Sprite rune2, Sprite rune3)
        {
            SetRuneSlotCount(slotCount);
            SetRune(0, rune1);
            SetRune(1, rune2);
            SetRune(2, rune3);
        }

        public void ChangeWeaponName(string name)
        {
            if (weaponName != null)
            {
                weaponName.text = name;
            }
        }
    }
}