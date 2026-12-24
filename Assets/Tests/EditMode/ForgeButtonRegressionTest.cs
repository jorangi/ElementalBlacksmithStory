// using System;
// using System.Collections.Generic;
// using System.Threading;
// using ElementalBlacksmithStory.Core;
// using ElementalBlacksmithStory.Data;
// using ElementalBlacksmithStory.Events;
// using ElementalBlacksmithStory.Inventory;
// using ElementalBlacksmithStory.UI;
// using MessagePipe;
// using NUnit.Framework;
// using TMPro;
// using UnityEditor;
// using UnityEngine;
// using UnityEngine.UI;
// using Object = UnityEngine.Object;

// namespace ElementalBlacksmithStory.Test
// {
//     public class ForgeButtonRegressionTest
//     {
//         private sealed class StubPublisher<T> : IPublisher<T>
//         {
//             public int PublishedCount { get; private set; }
//             public T LastMessage { get; private set; }

//             public void Publish(T message)
//             {
//                 PublishedCount++;
//                 LastMessage = message;
//             }
//         }

//         private sealed class StubSubscriber<T> : ISubscriber<T>
//         {
//             private sealed class NoOpDisposable : IDisposable
//             {
//                 public void Dispose() { }
//             }

//             public IDisposable Subscribe(IMessageHandler<T> handler, params MessageHandlerFilter<T>[] filters)
//             {
//                 return new NoOpDisposable();
//             }

//             public IDisposable Subscribe(IMessageHandler<T> handler, CancellationToken cancellationToken, params MessageHandlerFilter<T>[] filters)
//             {
//                 return new NoOpDisposable();
//             }
//         }

//         private readonly List<Object> _createdObjects = new();
//         private PlayerData _playerData;
//         private SO_WeaponDatabase _weaponDatabase;
//         private EnhancementService _enhancementService;
//         private ForgeManager _forgeManager;
//         private ForgePresenter _forgePresenter;
//         private WeaponTreePresenter _weaponTreePresenter;
//         private GameObject _weaponTreePanel;
//         private ForgeView _forgeView;
//         private Button _enhanceButton;
//         private Button _recipeTreeButton;
//         private StubPublisher<PlaySoundEvent> _soundPublisher;

//         [SetUp]
//         public void SetUp()
//         {
//             string[] weaponDbGuids = AssetDatabase.FindAssets("t:SO_WeaponDatabase");
//             Assert.IsNotEmpty(weaponDbGuids, "SO_WeaponDatabase 에셋을 찾을 수 없습니다.");
//             _weaponDatabase = AssetDatabase.LoadAssetAtPath<SO_WeaponDatabase>(AssetDatabase.GUIDToAssetPath(weaponDbGuids[0]));
//             Assert.IsNotNull(_weaponDatabase);

//             _playerData = new PlayerData(null, null, null, null, null);
//             _playerData.SetMoney(1000UL);

//             var acquireSubscriber = new StubSubscriber<AcquireItemEvent>();
//             var materialInventory = new MaterialInventory(acquireSubscriber, null);
//             var equipmentInventory = new EquipmentInventory(acquireSubscriber, _weaponDatabase, null);
//             var recipeKeyHelper = new RecipeKeyHelper(equipmentInventory);
//             var recipeUnlockService = new RecipeUnlockService();
//             var rollbackService = new WeaponRollbackService(_weaponDatabase);
//             var pathService = new WeaponTreePathService(_weaponDatabase);

//             _soundPublisher = new StubPublisher<PlaySoundEvent>();

//             _enhancementService = new EnhancementService(
//                 _playerData,
//                 new StubPublisher<ChangeWeaponEvent>(),
//                 _soundPublisher,
//                 new StubPublisher<ChangeSelectedMaterialsEvent>(),
//                 new StubPublisher<UpdateEnhanceChanceEvent>(),
//                 new StubPublisher<AcquireItemEvent>(),
//                 _weaponDatabase,
//                 null,
//                 materialInventory,
//                 equipmentInventory,
//                 recipeKeyHelper,
//                 recipeUnlockService,
//                 rollbackService,
//                 pathService,
//                 new StubSubscriber<ChangeRecipeFlagEvent>(),
//                 new StubSubscriber<SubmitMaterialEvent>()
//             );

//             _forgeManager = new ForgeManager(
//                 _weaponDatabase,
//                 new StubSubscriber<ChangeWeaponEvent>(),
//                 equipmentInventory,
//                 new StubSubscriber<ChangeRecipeFlagEvent>()
//             );

//             var root = new GameObject("TestForgeView");
//             _createdObjects.Add(root);
//             _forgeView = root.AddComponent<ForgeView>();

//             _enhanceButton = CreateChildButton(root.transform, "EnhanceButton");
//             var quickSellButton = CreateChildButton(root.transform, "QuickSellButton");
//             var inventoryButton = CreateChildButton(root.transform, "InventoryButton");
//             _recipeTreeButton = CreateChildButton(root.transform, "RecipeTreeButton");

//             var enhanceCostText = CreateChildTmp(root.transform, "EnhanceCostText");
//             var enhanceChanceText = CreateChildTmp(root.transform, "EnhanceChanceText");
//             var quickSellPriceText = CreateChildTmp(root.transform, "QuickSellPriceText");

//             var so = new SerializedObject(_forgeView);
//             so.FindProperty("_enhanceButton").objectReferenceValue = _enhanceButton;
//             so.FindProperty("_quickSellButton").objectReferenceValue = quickSellButton;
//             so.FindProperty("_inventoryButton").objectReferenceValue = inventoryButton;
//             so.FindProperty("_recipeTreeButton").objectReferenceValue = _recipeTreeButton;
//             so.FindProperty("_enhanceCostText").objectReferenceValue = enhanceCostText;
//             so.FindProperty("_enhanceChanceText").objectReferenceValue = enhanceChanceText;
//             so.FindProperty("_quickSellPriceText").objectReferenceValue = quickSellPriceText;
//             so.ApplyModifiedPropertiesWithoutUndo();

//             var treeRoot = new GameObject("TestWeaponTreeBuilder");
//             _createdObjects.Add(treeRoot);
//             var weaponTreeBuilder = treeRoot.AddComponent<WeaponTreeBuilder>();
//             _weaponTreePanel = new GameObject("WeaponTreePanel");
//             _weaponTreePanel.transform.SetParent(treeRoot.transform, false);
//             _weaponTreePanel.SetActive(false);
//             _createdObjects.Add(_weaponTreePanel);

//             var treeSo = new SerializedObject(weaponTreeBuilder);
//             treeSo.FindProperty("weaponTreePanel").objectReferenceValue = _weaponTreePanel;
//             treeSo.ApplyModifiedPropertiesWithoutUndo();

//             _weaponTreePresenter = new WeaponTreePresenter(
//                 _forgeManager,
//                 weaponTreeBuilder,
//                 null,
//                 _weaponDatabase,
//                 pathService,
//                 recipeUnlockService,
//                 new StubPublisher<ChangeRecipeFlagEvent>(),
//                 new StubSubscriber<EnhanceButtonPositionEvent>(),
//                 _enhancementService,
//                 new StubSubscriber<ChangeWeaponEvent>()
//             );

//             _forgePresenter = new ForgePresenter(
//                 _forgeView,
//                 _enhancementService,
//                 _forgeManager,
//                 _playerData,
//                 _weaponDatabase,
//                 new StubSubscriber<ChangeWeaponEvent>(),
//                 _weaponTreePresenter
//             );
//         }

//         [TearDown]
//         public void TearDown()
//         {
//             _forgePresenter?.Dispose();
//             _weaponTreePresenter?.Dispose();
//             _forgeManager?.Dispose();
//             _enhancementService?.Dispose();

//             for (int i = 0; i < _createdObjects.Count; i++)
//             {
//                 if (_createdObjects[i] != null)
//                 {
//                     Object.DestroyImmediate(_createdObjects[i]);
//                 }
//             }
//             _createdObjects.Clear();
//         }

//         [Test]
//         public void ForgePrefab_HasForgeViewAndRequiredBindings()
//         {
//             var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Forge.prefab");
//             Assert.IsNotNull(prefab, "Assets/Prefab/Forge.prefab을 찾을 수 없습니다.");

//             var view = prefab.GetComponentInChildren<ForgeView>(true);
//             Assert.IsNotNull(view, "Forge.prefab에 ForgeView가 없습니다.");

//             var so = new SerializedObject(view);
//             Assert.IsNotNull(so.FindProperty("_enhanceButton").objectReferenceValue, "_enhanceButton이 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_quickSellButton").objectReferenceValue, "_quickSellButton이 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_inventoryButton").objectReferenceValue, "_inventoryButton이 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_recipeTreeButton").objectReferenceValue, "_recipeTreeButton이 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_enhanceCostText").objectReferenceValue, "_enhanceCostText가 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_enhanceChanceText").objectReferenceValue, "_enhanceChanceText가 연결되지 않았습니다.");
//             Assert.IsNotNull(so.FindProperty("_quickSellPriceText").objectReferenceValue, "_quickSellPriceText가 연결되지 않았습니다.");
//         }

//         [Test]
//         public void ForgePresenter_EnhanceButtonClick_WhenWeaponIsNull_DoesNotThrowOrSpendMoney()
//         {
//             Assert.IsNull(_forgeManager.CurrentWeapon);

//             Assert.DoesNotThrow(() => _enhanceButton.onClick.Invoke());
//             Assert.AreEqual(1000UL, _playerData.Money.CurrentValue);
//             Assert.AreEqual(0, _soundPublisher.PublishedCount);
//         }

//         [Test]
//         public void ForgePresenter_EnhanceButtonClick_InvokesTryEnhanceAndSpendsCost()
//         {
//             var dummyRecipe = ScriptableObject.CreateInstance<SO_CraftRecipe>();
//             _createdObjects.Add(dummyRecipe);

//             var weaponData = ScriptableObject.CreateInstance<SO_WeaponData>();
//             weaponData.name = "999999";
//             weaponData.weaponName = "TestSword";
//             weaponData.basePrice = 200UL;
//             weaponData.cost = 200UL;
//             weaponData.recipes = new List<SO_CraftRecipe> { dummyRecipe };
//             _createdObjects.Add(weaponData);

//             var weapon = new Weapon(weaponData);
//             _forgeManager.SetCurrentWeapon(weapon);

//             _enhanceButton.onClick.Invoke();

//             // 레시피 매칭 실패(0%) 경로로 진입해 기본 가격(200)이 차감되고 실패 사운드가 발행되어야 함
//             Assert.AreEqual(800UL, _playerData.Money.CurrentValue);
//             Assert.AreEqual(1, _soundPublisher.PublishedCount);
//         }

//         [Test]
//         public void ForgePresenter_RecipeTreeButtonClick_TogglesWeaponTreePanel()
//         {
//             Assert.IsFalse(_weaponTreePanel.activeSelf);

//             _recipeTreeButton.onClick.Invoke();
//             Assert.IsTrue(_weaponTreePanel.activeSelf);

//             _recipeTreeButton.onClick.Invoke();
//             Assert.IsFalse(_weaponTreePanel.activeSelf);
//         }

//         private Button CreateChildButton(Transform parent, string name)
//         {
//             var go = new GameObject(name);
//             go.transform.SetParent(parent, false);
//             _createdObjects.Add(go);
//             return go.AddComponent<Button>();
//         }

//         private TextMeshProUGUI CreateChildTmp(Transform parent, string name)
//         {
//             var go = new GameObject(name);
//             go.transform.SetParent(parent, false);
//             _createdObjects.Add(go);
//             return go.AddComponent<TextMeshProUGUI>();
//         }
//     }
// }
