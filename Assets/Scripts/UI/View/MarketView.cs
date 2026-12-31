using ElementalBlacksmithStory.Data;
using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class MarketView : MonoBehaviour
    {
        [Header("상점 데이터")]
        [SerializeField] private SO_ShopData generalShopData;
        [SerializeField] private SO_ShopData equipmentShopData;
        [SerializeField] private SO_ShopData tradingPostData;

        [Header("상점 세션 오브젝트")]
        [SerializeField] private GameObject bubble;
        [SerializeField] private GameObject shopKeeper;
        [SerializeField] private GameObject shopBox;

        [Header("버튼")]
        [SerializeField] private Button generalShopBtn;
        [SerializeField] private Button equipmentShopBtn;
        [SerializeField] private Button tradingPostBtn;
        [SerializeField] private Button closeBtn;

        public Observable<Unit> OnGeneralShopBtnClickAsObservable => generalShopBtn.OnClickAsObservable();
        public Observable<Unit> OnEquipmentShopBtnClickAsObservable => equipmentShopBtn.OnClickAsObservable();
        public Observable<Unit> OnTradingPostBtnClickAsObservable => tradingPostBtn.OnClickAsObservable();
        public Observable<Unit> OnCloseBtnClickAsObservable => closeBtn.OnClickAsObservable();

        private MotionHandle _motionHandle;
        private const float ANIM_DUR = 0.3f;

        public SO_ShopData GetShopData(MarketType type) => type switch
        {
            MarketType.GENERAL => generalShopData,
            MarketType.WEAPON => equipmentShopData,
            MarketType.TRADINGPOST => tradingPostData,
            _ => null
        };

        public void Show()
        {
            if (bubble != null) bubble.SetActive(true);
            if (shopKeeper != null) shopKeeper.SetActive(true);
            if (shopBox != null) shopBox.SetActive(true);

            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LSequence.Create()
                                            .Join(
                                                LMotion.Create(Vector3.zero, Vector3.one, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(bubble.transform))
                                            .Join(
                                                LMotion.Create(Vector3.zero, Vector3.one, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(shopKeeper.transform))
                                            .Join(
                                                LMotion.Create(new(0.001f, 0.001f, 1f), Vector3.one, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(shopBox.transform))
                                            .Run().AddTo(this);

            if (generalShopBtn != null) generalShopBtn.gameObject.SetActive(false);
            if (equipmentShopBtn != null) equipmentShopBtn.gameObject.SetActive(false);
            if (tradingPostBtn != null) tradingPostBtn.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if (_motionHandle.IsActive()) _motionHandle.Cancel();

            _motionHandle = LSequence.Create()
                                            .Join(
                                                LMotion.Create(Vector3.one, Vector3.zero, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(bubble.transform))
                                            .Join(
                                                LMotion.Create(Vector3.one, Vector3.zero, ANIM_DUR)
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(shopKeeper.transform))
                                            .Join(
                                                LMotion.Create(Vector3.one, new(0.001f, 0.001f, 1f), ANIM_DUR)
                                                        .WithOnComplete(() =>
                                                        {
                                                            if (bubble != null) bubble.SetActive(false);
                                                            if (shopKeeper != null) shopKeeper.SetActive(false);
                                                            if (shopBox != null) shopBox.SetActive(false);

                                                            if (generalShopBtn != null) generalShopBtn.gameObject.SetActive(true);
                                                            if (equipmentShopBtn != null) equipmentShopBtn.gameObject.SetActive(true);
                                                            if (tradingPostBtn != null) tradingPostBtn.gameObject.SetActive(true);
                                                        })
                                                        .WithEase(Ease.InOutQuint)
                                                        .BindToLocalScale(shopBox.transform))
                                            .Run().AddTo(this);
        }
    }
}