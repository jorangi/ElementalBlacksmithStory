using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ElementalBlacksmithStory.Core
{
    public enum EnhanceFXMode
    {
        FULL = 0, //음향, 시각 효과 둘 다
        OFF = 1, // 끔
        ONLYSOUND = 2, // 음향효과만
        ONLYFX = 3 // 시각효과만
    }
    public enum RunedWeaponQuickSellMode
    {
        ON = 0, //경고 켜기
        EXCLUDEBONUS = 1, //판매 보너스 룬만 제외하고 경고
        OFF = 2 //경고 끄기
    }
    public class SettingsService : IStartable
    {
        private const string KEY_BGM_VOLUME = "Settings_BGM_Volume";
        private const string KEY_SFX_VOLUME = "Settings_SFX_Volume";
        private const string KEY_VIBRATION = "Settings_Vibration";
        private const string KEY_AUTOSELECT_MATERIALS = "Settings_Autoselect_Materials";
        private const string KEY_EXPEDITION_NOTICE = "Settings_Expedition_Notice";
        private const string KEY_QUICKSELL_ALERT = "Settings_Quicksell_Alert";
        private const string KEY_RUNE_SELL_WARNING = "Settings_Rune_Sell_Warning";
        private const string KEY_SCREEN_SHAKE = "Settings_Screen_Shake";
        private const string KEY_QUICK_SELL_RESULT = "Settings_Quick_Sell_Result";
        private const string KEY_REFRESH_NOTICE = "Settings_Refresh_Notice";
        private const string KEY_HIGHER_BID_NOTICE = "Settings_Higher_Bid_Notice";
        private const string KEY_AUCTION_END_NOTICE = "Settings_Auction_End_Notice";
        private const string KEY_CUSTOMER_FULL_NOTICE = "Settings_Customer_Full_Notice";
        private const string KEY_ENHANCE_FX_MODE = "Settings_Enhance_FX_Mode";
        private const string KEY_RUNED_WEAPON_QUICK_SELL_MODE = "Settings_Runed_Weapon_Quick_Sell_Mode";

        private readonly AudioClipLoader _audioClipLoader;

        public float BGMVolume { get; private set; }
        public float SFXVolume { get; private set; }
        public bool IsVibrationEnabled { get; private set; }
        public bool IsAutoselectMaterials { get; private set; }
        public bool IsExpeditionNotice { get; private set; }
        public bool IsQuicksellAlert { get; private set; }
        public bool IsRuneSellWarningEnabled { get; private set; }
        public bool IsScreenShake { get; private set; }
        public bool IsQuickSellResult { get; private set; }
        public bool IsRefreshNotice { get; private set; }
        public bool IsHigherBidNotice { get; private set; }
        public bool IsAuctionEndNotice { get; private set; }
        public bool IsCustomerFullNotice { get; private set; }
        public EnhanceFXMode EnhanceFXMode { get; private set; }
        public RunedWeaponQuickSellMode RunedWeaponQuickSellMode { get; private set; }

        [Inject]
        public SettingsService(AudioClipLoader audioClipLoader)
        {
            _audioClipLoader = audioClipLoader;
            LoadSettings();
        }

        public void Start()
        {
            ApplyAudioSettings();
        }

        private void LoadSettings()
        {
            BGMVolume = PlayerPrefs.GetFloat(KEY_BGM_VOLUME, 1.0f);
            SFXVolume = PlayerPrefs.GetFloat(KEY_SFX_VOLUME, 1.0f);
            IsVibrationEnabled = PlayerPrefs.GetInt(KEY_VIBRATION, 1) == 1;
            IsAutoselectMaterials = PlayerPrefs.GetInt(KEY_AUTOSELECT_MATERIALS, 1) == 1;
            IsExpeditionNotice = PlayerPrefs.GetInt(KEY_EXPEDITION_NOTICE, 1) == 1;
            IsQuicksellAlert = PlayerPrefs.GetInt(KEY_QUICKSELL_ALERT, 1) == 1;
            IsRuneSellWarningEnabled = PlayerPrefs.GetInt(KEY_RUNE_SELL_WARNING, 1) == 1;
            IsScreenShake = PlayerPrefs.GetInt(KEY_SCREEN_SHAKE, 1) == 1;
            IsQuickSellResult = PlayerPrefs.GetInt(KEY_QUICK_SELL_RESULT, 1) == 1;
            IsRefreshNotice = PlayerPrefs.GetInt(KEY_REFRESH_NOTICE, 1) == 1;
            IsHigherBidNotice = PlayerPrefs.GetInt(KEY_HIGHER_BID_NOTICE, 1) == 1;
            IsAuctionEndNotice = PlayerPrefs.GetInt(KEY_AUCTION_END_NOTICE, 1) == 1;
            IsCustomerFullNotice = PlayerPrefs.GetInt(KEY_CUSTOMER_FULL_NOTICE, 1) == 1;
            EnhanceFXMode = (EnhanceFXMode)LoadEnumIndex(KEY_ENHANCE_FX_MODE, (int)EnhanceFXMode.FULL, (int)EnhanceFXMode.ONLYFX);
            RunedWeaponQuickSellMode = (RunedWeaponQuickSellMode)LoadEnumIndex(KEY_RUNED_WEAPON_QUICK_SELL_MODE, (int)RunedWeaponQuickSellMode.ON, (int)RunedWeaponQuickSellMode.OFF);
        }

        private static int LoadEnumIndex(string key, int defaultValue, int maxInclusive)
        {
            int raw = PlayerPrefs.GetInt(key, defaultValue);
            return (uint)raw <= (uint)maxInclusive ? raw : defaultValue;
        }

        private void ApplyAudioSettings()
        {
            if (_audioClipLoader != null)
            {
                _audioClipLoader.SetBGMVolume(BGMVolume);
                _audioClipLoader.SetSFXVolume(SFXVolume);
            }
        }

        public void SetBGMVolume(float volume)
        {
            BGMVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(KEY_BGM_VOLUME, BGMVolume);
            PlayerPrefs.Save();
            if (_audioClipLoader != null)
            {
                _audioClipLoader.SetBGMVolume(BGMVolume);
            }
        }

        public void SetSFXVolume(float volume)
        {
            SFXVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(KEY_SFX_VOLUME, SFXVolume);
            PlayerPrefs.Save();
            if (_audioClipLoader != null)
            {
                _audioClipLoader.SetSFXVolume(SFXVolume);
            }
        }

        public void SetVibration(bool enabled)
        {
            IsVibrationEnabled = enabled;
            PlayerPrefs.SetInt(KEY_VIBRATION, enabled ? 1 : 0);
            PlayerPrefs.Save();
            // TODO: 모바일 진동 API 연동 (예: Handheld.Vibrate() 등 진동 피드백 매니저 연결)
            Debug.Log($"[SettingsService] 진동 설정 변경: {enabled}");
        }

        public void SetExpeditionNotice(bool enabled)
        {
            IsExpeditionNotice = enabled;
            PlayerPrefs.SetInt(KEY_EXPEDITION_NOTICE, enabled ? 1 : 0);
            PlayerPrefs.Save();
            // TODO: 탐험 완료 알림 시스템 연동
            Debug.Log($"[SettingsService] 탐험 알림 설정 변경: {enabled}");
        }

        public void SetQuicksellAlert(bool enabled)
        {
            IsQuicksellAlert = enabled;
            PlayerPrefs.SetInt(KEY_QUICKSELL_ALERT, enabled ? 1 : 0);
            PlayerPrefs.Save();
            // TODO: 빠른 판매 시 확인 팝업 표시 여부 연동
            Debug.Log($"[SettingsService] 빠른 판매 알림 설정 변경: {enabled}");
        }

        public void SetRuneSellWarning(bool enabled)
        {
            IsRuneSellWarningEnabled = enabled;
            PlayerPrefs.SetInt(KEY_RUNE_SELL_WARNING, enabled ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log($"[SettingsService] 룬 장착 무기 판매 경고 설정 변경: {enabled}");
        }

        public void SetScreenShake(bool enabled)
        {
            IsScreenShake = enabled;
            PlayerPrefs.SetInt(KEY_SCREEN_SHAKE, enabled ? 1 : 0);
            PlayerPrefs.Save();
            // TODO: 카메라 흔들림(Screen Shake) 효과 활성/비활성 연동
            Debug.Log($"[SettingsService] 화면 흔들림 설정 변경: {enabled}");
        }

        // TODO: 아래 5개 설정값을 실제 결과 표시·알림 로직에 연동
        public void SetQuickSellResult(bool enabled)
        {
            IsQuickSellResult = enabled;
            SaveBool(KEY_QUICK_SELL_RESULT, enabled);
        }

        public void SetRefreshNotice(bool enabled)
        {
            IsRefreshNotice = enabled;
            SaveBool(KEY_REFRESH_NOTICE, enabled);
        }

        public void SetHigherBidNotice(bool enabled)
        {
            IsHigherBidNotice = enabled;
            SaveBool(KEY_HIGHER_BID_NOTICE, enabled);
        }

        public void SetAuctionEndNotice(bool enabled)
        {
            IsAuctionEndNotice = enabled;
            SaveBool(KEY_AUCTION_END_NOTICE, enabled);
        }

        public void SetCustomerFullNotice(bool enabled)
        {
            IsCustomerFullNotice = enabled;
            SaveBool(KEY_CUSTOMER_FULL_NOTICE, enabled);
        }

        private static void SaveBool(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetEnhanceFXMode(EnhanceFXMode mode)
        {
            int raw = (int)mode;
            if ((uint)raw > (uint)EnhanceFXMode.ONLYFX) return;

            EnhanceFXMode = mode;
            PlayerPrefs.SetInt(KEY_ENHANCE_FX_MODE, raw);
            PlayerPrefs.Save();
        }

        public void SetRunedWeaponQuickSellMode(RunedWeaponQuickSellMode mode)
        {
            int raw = (int)mode;
            if ((uint)raw > (uint)RunedWeaponQuickSellMode.OFF) return;

            RunedWeaponQuickSellMode = mode;
            PlayerPrefs.SetInt(KEY_RUNED_WEAPON_QUICK_SELL_MODE, raw);
            PlayerPrefs.Save();
        }

        public void ExecuteAccountLink()
        {
            // TODO: 계정 연동 (구글 플레이 게임즈, 애플 게임센터 등) 로직 구현
            Debug.Log("[SettingsService] 계정 연동 클릭 (TODO)");
        }

        public void ExecuteTermsOfUse()
        {
            // TODO: 이용약관 웹페이지 열기 또는 인게임 약관 뷰 표시
            Debug.Log("[SettingsService] 이용약관 클릭 (TODO)");
            // Application.OpenURL("https://example.com/terms");
        }
    }
}
