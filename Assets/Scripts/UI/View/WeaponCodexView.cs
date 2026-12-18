using System;
using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    [Serializable]
    public struct CodexElementTheme
    {
        public ElementType elementType;
        public Color panelColor;
        public Color decoRingColor;
        public Color lightBeamColor;
        public Color lightGlowColor;
        public Color particleColorMin;
        public Color particleColorMax;
    }

    /// <summary>
    /// 무기 도감 상세 패널
    /// </summary>
    public class WeaponCodexView : MonoBehaviour
    {
        [Header("패널 및 버튼")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject detailPageRoot;
        [SerializeField] private Button closeButton;

        [Header("테마 적용 대상 그래픽")]
        [SerializeField] private Image panelBackground;
        [SerializeField] private Graphic decoRingOuter;
        [SerializeField] private Graphic decoRingInner;
        [SerializeField] private Graphic lightBeam;
        [SerializeField] private Graphic lightGlow;
        [SerializeField] private ParticleSystem[] themeParticles;

        [Header("속성별 색상 테마")]
        [SerializeField]
        private CodexElementTheme defaultTheme = new CodexElementTheme
        {
            panelColor = new Color(0.14f, 0.10f, 0.07f, 1f),
            decoRingColor = new Color(0.76f, 0.64f, 0.45f, 0.6f),
            lightBeamColor = new Color(0.85f, 0.70f, 0.45f, 0.25f),
            lightGlowColor = new Color(0.85f, 0.70f, 0.45f, 0.35f),
            particleColorMin = new Color(0.85f, 0.65f, 0.35f, 0.7f),
            particleColorMax = new Color(1.00f, 0.88f, 0.60f, 0.95f)
        };
        [SerializeField] private CodexElementTheme[] elementThemes;

        [Header("무기 표시")]
        [SerializeField] private Image weaponImage;
        [SerializeField] private TMP_Text numberingText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Color unlockedWeaponColor = Color.white;
        [SerializeField] private Color lockedWeaponColor = new Color(0.06f, 0.05f, 0.05f, 1f);
        [Tooltip("잠긴 무기 외곽선용 UIEffect 컴포넌트 (선택)")]
        [SerializeField] private Behaviour lockedWeaponEffect;

        public bool IsVisible => (panelRoot != null ? panelRoot : gameObject).activeSelf;
        public bool IsDetailVisible => detailPageRoot != null && detailPageRoot.activeSelf;

        public Observable<Unit> OnCloseClicked => closeButton != null
            ? closeButton.OnClickAsObservable()
            : Observable.Empty<Unit>();

        private void Awake()
        {
            if (closeButton != null && !closeButton.TryGetComponent<UIButtonSound>(out _))
            {
                closeButton.gameObject.AddComponent<UIButtonSound>();
            }
        }

        public void Show()
        {
            GameObject target = panelRoot != null ? panelRoot : gameObject;
            if (!target.activeSelf)
            {
                target.SetActive(true);
            }
        }

        public void Hide()
        {
            GameObject target = panelRoot != null ? panelRoot : gameObject;
            if (target.activeSelf)
            {
                target.SetActive(false);
            }
        }

        public void ShowDetail()
        {
            if (detailPageRoot != null && !detailPageRoot.activeSelf)
            {
                detailPageRoot.SetActive(true);
            }
        }

        public void HideDetail()
        {
            if (detailPageRoot != null && detailPageRoot.activeSelf)
            {
                detailPageRoot.SetActive(false);
            }
        }

        public void ApplyDefaultTheme()
        {
            ApplyTheme(defaultTheme);
        }

        public void SetWeaponInfo(
            int numbering,
            string displayName,
            bool isUnlocked,
            Sprite weaponSprite)
        {
            if (numberingText != null)
            {
                numberingText.SetText(ZString.Format("{0:D3}", numbering));
            }

            if (nameText != null)
            {
                nameText.SetText(isUnlocked ? displayName : "?????");
            }

            if (lockedWeaponEffect != null)
            {
                lockedWeaponEffect.enabled = !isUnlocked;
            }

            if (weaponImage != null)
            {
                weaponImage.sprite = weaponSprite;
                weaponImage.enabled = weaponSprite != null;
                weaponImage.color = isUnlocked ? unlockedWeaponColor : lockedWeaponColor;
            }
        }

        public void ApplyElementTheme(IReadOnlyList<ElementType> elementTypes)
        {
            CodexElementTheme theme = defaultTheme;

            if (elementTypes != null && elementTypes.Count > 0 && elementThemes != null)
            {
                ElementType primaryElement = elementTypes[0];
                for (int i = 0; i < elementThemes.Length; i++)
                {
                    if (elementThemes[i].elementType == primaryElement)
                    {
                        theme = elementThemes[i];
                        break;
                    }
                }
            }

            ApplyTheme(theme);
        }

        private void ApplyTheme(in CodexElementTheme theme)
        {
            if (panelBackground != null) panelBackground.color = theme.panelColor;
            if (decoRingOuter != null) decoRingOuter.color = theme.decoRingColor;
            if (decoRingInner != null) decoRingInner.color = theme.decoRingColor;
            if (lightBeam != null) lightBeam.color = theme.lightBeamColor;
            if (lightGlow != null) lightGlow.color = theme.lightGlowColor;

            if (themeParticles != null)
            {
                ParticleSystem.MinMaxGradient particleGradient =
                    new ParticleSystem.MinMaxGradient(theme.particleColorMin, theme.particleColorMax);
                for (int i = 0; i < themeParticles.Length; i++)
                {
                    ParticleSystem ps = themeParticles[i];
                    if (ps == null) continue;
                    ParticleSystem.MainModule main = ps.main;
                    main.startColor = particleGradient;
                }
            }
        }
    }
}
