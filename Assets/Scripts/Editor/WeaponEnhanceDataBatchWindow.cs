#if UNITY_EDITOR
using System.Collections.Generic;
using ElementalBlacksmithStory.Data;
using UnityEditor;
using UnityEngine;

namespace ElementalBlacksmithStory.Editor
{
    /// <summary>
    /// SO_WeaponEnhanceBatchPreset 에셋을 기반으로 전체 SO_WeaponData 에셋에
    /// 기본 룬 슬롯 수, 진화 필요 강화 수치, 강화 비용, 강화 재료를 일괄 세팅하는 에디터 윈도우
    /// </summary>
    public class WeaponEnhanceDataBatchWindow : EditorWindow
    {
        private const string DefaultPresetPath = "Assets/Scriptable Object/SO_WeaponEnhanceBatchPreset.asset";

        private SO_WeaponEnhanceBatchPreset _preset;
        private SerializedObject _presetSerializedObject;
        private SerializedProperty _tierRulesProp;
        private SerializedProperty _costRatioProp;
        private SerializedProperty _minCostProp;
        private SerializedProperty _roundUnitProp;
        private SerializedProperty _materialRulesProp;

        private bool _applyBaseRuneSlot = true;
        private bool _applyRequiredEnhanceLevel = true;
        private bool _applyEnhanceCost = true;
        private bool _applyEnhanceMaterials = true;
        private bool _onlyFillEmptyOrZero = false;

        private readonly List<SO_WeaponData> _weapons = new();
        private Vector2 _scrollPos;
        private bool _showPreview = true;

        [MenuItem("Tools/무기 강화·진화 데이터 일괄 세팅")]
        public static void Open()
        {
            var win = GetWindow<WeaponEnhanceDataBatchWindow>("무기 강화 데이터 일괄 세팅");
            win.minSize = new Vector2(680f, 640f);
        }

        private void OnEnable()
        {
            LoadWeapons();
            LoadFirstPresetIfAvailable();
        }

        private void LoadWeapons()
        {
            _weapons.Clear();
            string[] guids = AssetDatabase.FindAssets("t:SO_WeaponData");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var weapon = AssetDatabase.LoadAssetAtPath<SO_WeaponData>(path);
                if (weapon != null)
                {
                    _weapons.Add(weapon);
                }
            }

            _weapons.Sort(CompareWeaponsById);
        }

        private void LoadFirstPresetIfAvailable()
        {
            if (_preset != null)
            {
                BindPresetSerializedObject();
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:SO_WeaponEnhanceBatchPreset");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                _preset = AssetDatabase.LoadAssetAtPath<SO_WeaponEnhanceBatchPreset>(path);
                BindPresetSerializedObject();
            }
        }

        private void BindPresetSerializedObject()
        {
            if (_preset == null)
            {
                _presetSerializedObject = null;
                _tierRulesProp = null;
                _costRatioProp = null;
                _minCostProp = null;
                _roundUnitProp = null;
                _materialRulesProp = null;
                return;
            }

            _presetSerializedObject = new SerializedObject(_preset);
            _tierRulesProp = _presetSerializedObject.FindProperty("_tierRules");
            _costRatioProp = _presetSerializedObject.FindProperty("_enhanceCostRatio");
            _minCostProp = _presetSerializedObject.FindProperty("_minEnhanceCost");
            _roundUnitProp = _presetSerializedObject.FindProperty("_costRoundUnit");
            _materialRulesProp = _presetSerializedObject.FindProperty("_materialRules");
        }

        private void CreateDefaultPresetAsset()
        {
            var preset = CreateInstance<SO_WeaponEnhanceBatchPreset>();
            preset.EnsureMaterialRuleSkeleton();
            preset.EnsureTierRuleCount(GetMaxDetectedTier());

            string uniquePath = AssetDatabase.GenerateUniqueAssetPath(DefaultPresetPath);
            AssetDatabase.CreateAsset(preset, uniquePath);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(preset);

            _preset = preset;
            BindPresetSerializedObject();
        }

        private int GetMaxDetectedTier()
        {
            int maxTier = 1;
            for (int i = 0; i < _weapons.Count; i++)
            {
                int tier = GetWeaponTier(_weapons[i].Id);
                if (tier > maxTier) maxTier = tier;
            }
            return maxTier;
        }

        private static int CompareWeaponsById(SO_WeaponData a, SO_WeaponData b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            return a.Id.CompareTo(b.Id);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"대상 무기 에셋: {_weapons.Count}개", EditorStyles.boldLabel);
                if (GUILayout.Button("목록 새로고침", GUILayout.Width(110f)))
                {
                    LoadWeapons();
                }
            }

            EditorGUILayout.Space(4);
            DrawPresetSelector();

            if (_preset == null || _presetSerializedObject == null)
            {
                EditorGUILayout.HelpBox("프리셋 에셋(SO_WeaponEnhanceBatchPreset)을 선택하거나 생성하면 티어·비용·재료 규칙을 에셋으로 저장해 일괄 적용할 수 있습니다.", MessageType.Info);
                return;
            }

            _presetSerializedObject.Update();

            EditorGUILayout.Space(4);
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawPresetFieldsSection();
            EditorGUILayout.Space(6);
            DrawApplyOptionsSection();
            EditorGUILayout.Space(8);
            DrawPreviewSection();

            EditorGUILayout.EndScrollView();

            if (_presetSerializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_preset);
            }

            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(_weapons.Count == 0))
            {
                if (GUILayout.Button($"전체 무기 에셋 일괄 적용 ({_weapons.Count}개)", GUILayout.Height(34f)))
                {
                    ApplyToAllWeapons();
                }
            }
            EditorGUILayout.Space(6);
        }

        private void DrawPresetSelector()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUI.BeginChangeCheck();
                _preset = (SO_WeaponEnhanceBatchPreset)EditorGUILayout.ObjectField("배치 프리셋 에셋", _preset, typeof(SO_WeaponEnhanceBatchPreset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    BindPresetSerializedObject();
                }

                if (GUILayout.Button("새 프리셋 생성", GUILayout.Width(110f)))
                {
                    CreateDefaultPresetAsset();
                }
            }
        }

        private void DrawPresetFieldsSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("프리셋 규칙 편집", EditorStyles.boldLabel);
                    if (GUILayout.Button("티어 수 자동 맞춤", GUILayout.Width(120f)))
                    {
                        Undo.RecordObject(_preset, "Sync Tier Count");
                        _preset.EnsureTierRuleCount(GetMaxDetectedTier());
                        EditorUtility.SetDirty(_preset);
                        _presetSerializedObject.Update();
                    }
                    if (GUILayout.Button("속성 빈 슬롯 채우기", GUILayout.Width(135f)))
                    {
                        Undo.RecordObject(_preset, "Fill Element Rule Skeleton");
                        _preset.EnsureMaterialRuleSkeleton();
                        EditorUtility.SetDirty(_preset);
                        _presetSerializedObject.Update();
                    }
                }

                EditorGUILayout.PropertyField(_tierRulesProp, new GUIContent("티어별 기본 규칙 (0 = Tier 1)"), true);
                EditorGUILayout.HelpBox("최종 무기 여부는 티어 숫자가 아니라 진화 레시피(recipes) 유무로 판별합니다. 레시피가 없는 무기는 자동으로 진화 기준 0이 적용됩니다.", MessageType.Info);

                EditorGUILayout.Space(4);
                EditorGUILayout.PropertyField(_costRatioProp, new GUIContent("진화 비용 대비 강화비 비율"));
                EditorGUILayout.PropertyField(_minCostProp, new GUIContent("최소 강화 비용 (G)"));
                EditorGUILayout.PropertyField(_roundUnitProp, new GUIContent("비용 반올림 단위 (G)"));

                EditorGUILayout.Space(4);
                EditorGUILayout.PropertyField(_materialRulesProp, new GUIContent("속성·무기 계열별 1회 강화 재료 매핑"), true);
            }
        }

        private void DrawApplyOptionsSection()
        {
            EditorGUILayout.LabelField("적용 항목 선택", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    _applyBaseRuneSlot = EditorGUILayout.ToggleLeft("기본 룬 슬롯", _applyBaseRuneSlot, GUILayout.Width(130f));
                    _applyRequiredEnhanceLevel = EditorGUILayout.ToggleLeft("진화 필요 강화 수치", _applyRequiredEnhanceLevel, GUILayout.Width(160f));
                    _applyEnhanceCost = EditorGUILayout.ToggleLeft("1회 강화 비용", _applyEnhanceCost, GUILayout.Width(130f));
                    _applyEnhanceMaterials = EditorGUILayout.ToggleLeft("1회 강화 재료", _applyEnhanceMaterials, GUILayout.Width(130f));
                }
                _onlyFillEmptyOrZero = EditorGUILayout.ToggleLeft("기존 값이 0 또는 비어 있는 필드만 채우기 (수동 편집 보존)", _onlyFillEmptyOrZero);
            }
        }

        private void DrawPreviewSection()
        {
            _showPreview = EditorGUILayout.Foldout(_showPreview, $"미리보기 ({_weapons.Count}개)", true);
            if (!_showPreview) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("ID / 이름", EditorStyles.miniBoldLabel, GUILayout.Width(210f));
                    EditorGUILayout.LabelField("티어", EditorStyles.miniBoldLabel, GUILayout.Width(40f));
                    EditorGUILayout.LabelField("슬롯", EditorStyles.miniBoldLabel, GUILayout.Width(40f));
                    EditorGUILayout.LabelField("진화+N", EditorStyles.miniBoldLabel, GUILayout.Width(55f));
                    EditorGUILayout.LabelField("진화비→강화비", EditorStyles.miniBoldLabel, GUILayout.Width(130f));
                    EditorGUILayout.LabelField("강화 재료", EditorStyles.miniBoldLabel);
                }

                for (int i = 0; i < _weapons.Count; i++)
                {
                    var weapon = _weapons[i];
                    if (weapon == null) continue;

                    int tier = GetWeaponTier(weapon.Id);
                    var rule = _preset.GetTierRule(tier);
                    int slot = Mathf.Clamp(rule.baseRuneSlotCount, 0, 3);
                    int reqLevel = ComputeRequiredEnhanceLevel(weapon, rule);
                    ulong enhCost = _preset.ComputeEnhanceCost(weapon.cost);
                    SO_MaterialData mat = _preset.ResolveMaterial(weapon);
                    uint matCount = rule.enhanceMaterialCount;

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"[{weapon.Id}] {weapon.weaponName}", EditorStyles.miniLabel, GUILayout.Width(210f));
                        EditorGUILayout.LabelField($"T{tier}", EditorStyles.miniLabel, GUILayout.Width(40f));
                        EditorGUILayout.LabelField($"{slot}", EditorStyles.miniLabel, GUILayout.Width(40f));
                        EditorGUILayout.LabelField(reqLevel > 0 ? $"+{reqLevel}" : "-", EditorStyles.miniLabel, GUILayout.Width(55f));
                        EditorGUILayout.LabelField($"{weapon.cost:N0} → {enhCost:N0}", EditorStyles.miniLabel, GUILayout.Width(130f));
                        string matLabel = mat != null && matCount > 0 ? $"{mat.DisplayName} x{matCount}" : "(미지정)";
                        EditorGUILayout.LabelField(matLabel, EditorStyles.miniLabel);
                    }
                }
            }
        }

        private void ApplyToAllWeapons()
        {
            if (_preset == null || _weapons.Count == 0) return;

            int modifiedCount = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < _weapons.Count; i++)
                {
                    var weapon = _weapons[i];
                    if (weapon == null) continue;

                    int tier = GetWeaponTier(weapon.Id);
                    var rule = _preset.GetTierRule(tier);
                    Undo.RecordObject(weapon, "Batch Set Weapon Enhance Data");

                    bool changed = false;

                    if (_applyBaseRuneSlot && (!_onlyFillEmptyOrZero || weapon.baseRuneSlotCount == 0))
                    {
                        int nextSlot = Mathf.Clamp(rule.baseRuneSlotCount, 0, 3);
                        if (weapon.baseRuneSlotCount != nextSlot)
                        {
                            weapon.baseRuneSlotCount = nextSlot;
                            changed = true;
                        }
                    }

                    if (_applyRequiredEnhanceLevel && (!_onlyFillEmptyOrZero || weapon.requiredEnhanceLevel == 0))
                    {
                        int nextReq = ComputeRequiredEnhanceLevel(weapon, rule);
                        if (weapon.requiredEnhanceLevel != nextReq)
                        {
                            weapon.requiredEnhanceLevel = nextReq;
                            changed = true;
                        }
                    }

                    if (_applyEnhanceCost && (!_onlyFillEmptyOrZero || weapon.enhanceCost == 0UL))
                    {
                        ulong nextCost = _preset.ComputeEnhanceCost(weapon.cost);
                        if (weapon.enhanceCost != nextCost)
                        {
                            weapon.enhanceCost = nextCost;
                            changed = true;
                        }
                    }

                    if (_applyEnhanceMaterials && (!_onlyFillEmptyOrZero || weapon.enhanceMaterials == null || weapon.enhanceMaterials.Count == 0))
                    {
                        SO_MaterialData mat = _preset.ResolveMaterial(weapon);
                        uint count = rule.enhanceMaterialCount;
                        if (weapon.enhanceMaterials == null)
                        {
                            weapon.enhanceMaterials = new List<RecipeMaterial>();
                        }
                        weapon.enhanceMaterials.Clear();
                        if (mat != null && count > 0)
                        {
                            weapon.enhanceMaterials.Add(new RecipeMaterial
                            {
                                material = mat,
                                count = count
                            });
                        }
                        changed = true;
                    }

                    if (changed)
                    {
                        EditorUtility.SetDirty(weapon);
                        modifiedCount++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[WeaponEnhanceDataBatchWindow] 무기 데이터 일괄 세팅 완료: {modifiedCount}/{_weapons.Count}개 갱신됨.");
            EditorUtility.DisplayDialog("일괄 세팅 완료", $"총 {_weapons.Count}개 중 {modifiedCount}개 무기 에셋을 갱신하고 저장했습니다.", "확인");
        }

        private static int GetWeaponTier(uint weaponId)
        {
            int tier = (int)(weaponId % 100u);
            return Mathf.Max(1, tier);
        }

        private static int ComputeRequiredEnhanceLevel(SO_WeaponData weapon, EnhanceBatchTierRule rule)
        {
            if (weapon == null || weapon.recipes == null || weapon.recipes.Count == 0)
            {
                return 0;
            }
            return Mathf.Clamp(rule.requiredEnhanceLevel, 0, 99);
        }
    }
}
#endif
