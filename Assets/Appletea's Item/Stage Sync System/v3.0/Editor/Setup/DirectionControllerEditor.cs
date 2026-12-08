using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UdonSharpEditor;
#if SSS_YAMAPLAYER
using Yamadev.YamaStream;
#endif
#if SSS_IWASYNC
using HoshinoLabs.IwaSync3.Udon;
#endif

namespace AppleteaSystems.StageSyncSystem
{
    [CustomEditor(typeof(DirectionController))]
    public class DirectionControllerEditor : Editor
    {
        private SerializedObject SSS_Core;
        private SerializedObject directionController;
        private SerializedObject uiControllerSO;
        private SerializedObject performerUIControllerSO;

        private Texture2D Thumbnail;
        private SSSCore _SSSCore;
        private DirectionController _directionController;
        private SSSUIController _uiController;
        private SSSPerformerUIController _performerUIController;

#if SSS_YAMAPLAYER
        private Controller _YamaPlayer_Controller = null;
#else
        private Component _YamaPlayer_Controller = null;
#endif
#if SSS_IWASYNC
        private VideoCore _Iwasync_Core = null;
#else
        private Component _Iwasync_Core = null;
#endif
        private List<DirectionObject> _directionList = new List<DirectionObject>();
        private ReorderableList _reorderableList;

        private const string _logoTextureGuid = "8542a6d9111f0564fbefc0f19b061cf5";
        private const string _logoFallbackPath = "Assets/Appletea's Item/Stage Sync System/v3.0/Texture/Stage Sync System Logo v1.5.png";
        private const string _performerRootObjectName = "Performer Portable UI";

        private bool isFoldout = true;
        private bool isManualParamsFoldout = true;
        private int _pendingMoveFrom = -1;
        private int _pendingMoveTo = -1;

        internal static Texture2D LoadLogoTexture()
        {
            string path = AssetDatabase.GUIDToAssetPath(_logoTextureGuid);
            if (string.IsNullOrEmpty(path)) path = _logoFallbackPath;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                string[] guids = AssetDatabase.FindAssets("Stage Sync System Logo t:Texture2D");
                if (guids != null && guids.Length > 0)
                {
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
            return tex;
        }

        private void OnEnable()
        {
            if (Application.isPlaying) return;

            _directionController = (DirectionController)target;
            if (_directionController == null) return;

            directionController = new SerializedObject(_directionController);
            Thumbnail = LoadLogoTexture();

            _SSSCore = GetSSSCore(_directionController);
            if (_SSSCore == null) return;

            SSS_Core = new SerializedObject(_SSSCore);

            _YamaPlayer_Controller = GetYamaPlayerController();
            _Iwasync_Core = GetIwasyncCore();

            UiWiring.SetVideoPlayers(_YamaPlayer_Controller, _Iwasync_Core, SSS_Core);
            SetSSSCore(directionController, _SSSCore);

            if (!EditorUtility.IsPersistent(_directionController.gameObject))
            {
                UiWiring.SetupBridges(_SSSCore, _YamaPlayer_Controller, _Iwasync_Core, SSS_Core);
                UiWiring.SetupUIController(_directionController, directionController, _SSSCore, SSS_Core, out _uiController, out uiControllerSO);
                PerformerPortableUiWiring.SetupPerformerPortableUI(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, out _performerUIController, out performerUIControllerSO);

                DirectionListSync.GetSyncedDirectionList(SSS_Core, out _directionList);
                DirectionListSync.ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
                SetupReorderableList();
            }
            else
            {
                _uiController = GetUIController(_directionController);
                if (_uiController != null) uiControllerSO = new SerializedObject(_uiController);
                _performerUIController = GetPerformerUIController(_directionController);
                if (_performerUIController != null) performerUIControllerSO = new SerializedObject(_performerUIController);
            }
        }

        private void SetupReorderableList()
        {
            _reorderableList = new ReorderableList(_directionList, typeof(DirectionObject), true, false, false, false)
            {
                headerHeight = 2f,
                footerHeight = 0f,
                elementHeight = EditorGUIUtility.singleLineHeight + 6f
            };

            _reorderableList.drawElementCallback = (Rect rect, int index, bool isActive, bool isFocused) =>
            {
                if (index < 0 || index >= _directionList.Count) return;
                DirectionObject item = _directionList[index];
                if (item == null) return;

                rect.y += 3f;
                rect.height = EditorGUIUtility.singleLineHeight;

                const float buttonWidth = 24f;
                const float spacing = 4f;
                const float objFieldWidth = 115f;

                float rightButtonsTotal = (buttonWidth * 2f) + spacing;
                float availableWidth = rect.width - rightButtonsTotal - objFieldWidth - (spacing * 2f);

                Rect labelRect = new Rect(rect.x, rect.y, Mathf.Max(60f, availableWidth), rect.height);
                Rect objRect = new Rect(labelRect.xMax + spacing, rect.y, objFieldWidth, rect.height);
                Rect upBtnRect = new Rect(objRect.xMax + spacing, rect.y, buttonWidth, rect.height);
                Rect downBtnRect = new Rect(upBtnRect.xMax + spacing, rect.y, buttonWidth, rect.height);

                EditorGUI.LabelField(labelRect, $"{index + 1}. {item.directionName}", EditorStyles.boldLabel);

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.ObjectField(objRect, item.gameObject, typeof(GameObject), true);
                }

                using (new EditorGUI.DisabledScope(index <= 0))
                {
                    if (GUI.Button(upBtnRect, "▲"))
                    {
                        _pendingMoveFrom = index;
                        _pendingMoveTo = index - 1;
                    }
                }

                using (new EditorGUI.DisabledScope(index >= _directionList.Count - 1))
                {
                    if (GUI.Button(downBtnRect, "▼"))
                    {
                        _pendingMoveFrom = index;
                        _pendingMoveTo = index + 1;
                    }
                }
            };

            _reorderableList.onReorderCallback = (ReorderableList list) =>
            {
                DirectionListSync.ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
            };
        }

#if SSS_YAMAPLAYER
        internal static Controller GetYamaPlayerController()
        {
            Controller[] controllers = FindObjectsByType<Controller>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (controllers != null && controllers.Length > 0) ? controllers[0] : null;
        }
#else
        internal static Component GetYamaPlayerController() => null;
#endif

#if SSS_IWASYNC
        internal static VideoCore GetIwasyncCore()
        {
            VideoCore[] coreTemp = FindObjectsByType<VideoCore>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (coreTemp != null && coreTemp.Length > 0) ? coreTemp[0] : null;
        }
#else
        internal static Component GetIwasyncCore() => null;
#endif

        internal static SSSCore GetSSSCore(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSCore childCore = dirController.GetComponentInChildren<SSSCore>(true);
                if (childCore != null) return childCore;
            }
            SSSCore[] coreTemp = FindObjectsByType<SSSCore>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (coreTemp != null && coreTemp.Length > 0) ? coreTemp[0] : null;
        }

        internal static SSSUIController GetUIController(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSUIController childUI = dirController.GetComponentInChildren<SSSUIController>(true);
                if (childUI != null) return childUI;
            }
            SSSUIController[] uiTemp = FindObjectsByType<SSSUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (uiTemp != null && uiTemp.Length > 0) ? uiTemp[0] : null;
        }

        internal static SSSPerformerUIController GetPerformerUIController(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSPerformerUIController childPerfUI = dirController.GetComponentInChildren<SSSPerformerUIController>(true);
                if (childPerfUI != null) return childPerfUI;
            }
            SSSPerformerUIController[] perfTemp = FindObjectsByType<SSSPerformerUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (perfTemp != null && perfTemp.Length > 0) ? perfTemp[0] : null;
        }

        private void SetSSSCore(SerializedObject dirControllerSO, SSSCore sssCore)
        {
            dirControllerSO.Update();
            dirControllerSO.FindProperty("SSS_core").objectReferenceValue = sssCore;
            dirControllerSO.ApplyModifiedProperties();
        }

        private void SortDirections(Comparison<DirectionObject> comparison)
        {
            if (_directionList == null || _directionList.Count <= 1) return;
            _directionList.Sort(comparison);
            DirectionListSync.ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
        }

        public override void OnInspectorGUI()
        {
            if (Thumbnail == null) Thumbnail = LoadLogoTexture();
            if (Thumbnail != null) ImageOnGUI(Thumbnail);

            base.OnInspectorGUI();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Cannot edit properties in Play mode", MessageType.Warning);
                return;
            }

            if (_SSSCore == null || SSS_Core == null) return;

            SSS_Core.Update();
            bool isJapanese = Application.systemLanguage == SystemLanguage.Japanese;

            EditorGUILayout.BeginVertical(GUI.skin.box);

            EditorGUILayout.BeginVertical(GUI.skin.box);
            SerializedProperty playerTypeProp = SSS_Core.FindProperty("_videoPlayerType");
            if (playerTypeProp != null)
            {
                EditorGUILayout.PropertyField(playerTypeProp, new GUIContent(isJapanese ? "使用動画プレイヤー" : "Target Video Player"));
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

#if SSS_YAMAPLAYER
            DrawIntegrationStatusBox(isJapanese ? "YamaPlayer連携状況" : "YamaPlayer Integration Status", _YamaPlayer_Controller != null);
#else
            DrawNotInstalledStatusBox("YamaPlayer", isJapanese);
#endif
            EditorGUILayout.Space();

#if SSS_IWASYNC
            DrawIntegrationStatusBox(isJapanese ? "iwaSync連携状況" : "iwaSync Integration Status", _Iwasync_Core != null);
#else
            DrawNotInstalledStatusBox("iwaSync", isJapanese);
#endif
            EditorGUILayout.Space();

            // 演者専用オブジェクト切り替え設定
            EditorGUILayout.BeginVertical(GUI.skin.box);
            EditorGUILayout.LabelField(isJapanese ? "演者専用オブジェクト切り替え (Performer Object Toggle)" : "Performer Object Toggle", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            SerializedProperty enableObjsProp = SSS_Core.FindProperty("_performerEnableObjects");
            if (enableObjsProp != null)
            {
                EditorGUILayout.PropertyField(enableObjsProp, new GUIContent(isJapanese ? "演者のみ有効化するオブジェクト" : "Objects Enabled Only for Performers"), true);
                SanitizePerformerObjectArray(enableObjsProp, _SSSCore, _directionController);
            }
            SerializedProperty disableObjsProp = SSS_Core.FindProperty("_performerDisableObjects");
            if (disableObjsProp != null)
            {
                EditorGUILayout.PropertyField(disableObjsProp, new GUIContent(isJapanese ? "演者のみ無効化するオブジェクト" : "Objects Disabled Only for Performers"), true);
                SanitizePerformerObjectArray(disableObjsProp, _SSSCore, _directionController);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // システムパラメータ設定 (Manual Parameters)
            EditorGUILayout.BeginVertical(GUI.skin.box);
            isManualParamsFoldout = EditorGUILayout.Foldout(isManualParamsFoldout, isJapanese ? "パラメータ設定 (Manual Parameters)" : "Manual Parameters", true);
            if (isManualParamsFoldout)
            {
                EditorGUI.indentLevel++;
                SerializedProperty baseDelayProp = SSS_Core.FindProperty("BaseSystemDelay");
                if (baseDelayProp != null)
                {
                    EditorGUILayout.PropertyField(baseDelayProp, new GUIContent(isJapanese ? "基本システム遅延 (ms)" : "Base System Delay (ms)"));
                    baseDelayProp.intValue = Mathf.Clamp(baseDelayProp.intValue, 0, 500);
                    if (baseDelayProp.intValue == 260)
                    {
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.HelpBox(
                            isJapanese
                                ? "旧既定値 260ms が残っています（RTT 方式の推奨値は 180ms）。"
                                : "Legacy default 260ms detected (recommended for RTT mode: 180ms).",
                            MessageType.Warning
                        );
                        if (GUILayout.Button(isJapanese ? "180ms に更新" : "Set 180ms", GUILayout.Width(96f), GUILayout.Height(36f)))
                        {
                            baseDelayProp.intValue = 180;
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                }
                SerializedProperty humanOffsetProp = SSS_Core.FindProperty("_performerHumanOffsetMs");
                if (humanOffsetProp != null)
                {
                    EditorGUILayout.PropertyField(humanOffsetProp, new GUIContent(isJapanese ? "演者人間反応オフセット (ms)" : "Performer Human Offset (ms)"));
                    humanOffsetProp.intValue = Mathf.Clamp(humanOffsetProp.intValue, -200, 200);
                }
                SerializedProperty audienceDelayProp = SSS_Core.FindProperty("AudienceDelays");
                if (audienceDelayProp != null)
                {
                    EditorGUILayout.PropertyField(audienceDelayProp, new GUIContent(isJapanese ? "フォールバック遅延 (ms)" : "Fallback Performer Delay (ms)"));
                    if (audienceDelayProp.intValue < 0) audienceDelayProp.intValue = 0;
                }
                SerializedProperty forceFallbackProp = SSS_Core.FindProperty("_forceFixedFallbackDelay");
                if (forceFallbackProp != null)
                {
                    EditorGUILayout.PropertyField(forceFallbackProp, new GUIContent(isJapanese ? "固定フォールバック強制" : "Force Fixed Fallback"));
                }
                SerializedProperty syncAccuracyProp = SSS_Core.FindProperty("SyncAccuracy");
                if (syncAccuracyProp != null)
                {
                    EditorGUILayout.PropertyField(syncAccuracyProp, new GUIContent(isJapanese ? "同期許容誤差 (秒)" : "Sync Drift Threshold (s)"));
                    if (syncAccuracyProp.floatValue < 0.001f) syncAccuracyProp.floatValue = 0.001f;
                }
                SerializedProperty readyTimeoutProp = SSS_Core.FindProperty("ReadyTimeout");
                if (readyTimeoutProp != null)
                {
                    EditorGUILayout.PropertyField(readyTimeoutProp, new GUIContent(isJapanese ? "ロード待機タイムアウト (秒)" : "Ready Timeout (s)"));
                    if (readyTimeoutProp.floatValue < 1.0f) readyTimeoutProp.floatValue = 1.0f;
                }
                SerializedProperty errorThresholdProp = SSS_Core.FindProperty("ErrorAbortThreshold");
                if (errorThresholdProp != null)
                {
                    EditorGUILayout.PropertyField(errorThresholdProp, new GUIContent(isJapanese ? "上演中断エラー率閾値 (%)" : "Error Abort Threshold (%)"));
                    errorThresholdProp.floatValue = Mathf.Clamp(errorThresholdProp.floatValue, 0f, 100f);
                }

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(isJapanese ? "人数補正 (実験的 / Phase 3)" : "Population Correction (Experimental)", EditorStyles.miniBoldLabel);
                SerializedProperty popEnableProp = SSS_Core.FindProperty("_enablePopulationCorrection");
                SerializedProperty popMinPlayersProp = SSS_Core.FindProperty("_populationMinPlayers");
                SerializedProperty popBaseGdProp = SSS_Core.FindProperty("_populationBaseGroupDelayMs");
                SerializedProperty popDeadbandProp = SSS_Core.FindProperty("_populationDeadbandMs");
                SerializedProperty popGainProp = SSS_Core.FindProperty("_populationGain");
                SerializedProperty popSpreadMaxProp = SSS_Core.FindProperty("_populationSpreadMaxMs");
                SerializedProperty popMaxCapProp = SSS_Core.FindProperty("_populationMaxCapMs");

                if (popEnableProp != null) EditorGUILayout.PropertyField(popEnableProp, new GUIContent(isJapanese ? "人数補正を有効化 (実験的)" : "Enable Population Correction"));
                if (popMinPlayersProp != null)
                {
                    EditorGUILayout.PropertyField(popMinPlayersProp, new GUIContent(isJapanese ? "最小適用人数" : "Min Players"));
                    popMinPlayersProp.intValue = Mathf.Clamp(popMinPlayersProp.intValue, 2, 80);
                }
                if (popBaseGdProp != null)
                {
                    EditorGUILayout.PropertyField(popBaseGdProp, new GUIContent(isJapanese ? "基準 GroupDelay (ms)" : "Base GroupDelay (ms)"));
                    popBaseGdProp.floatValue = Mathf.Clamp(popBaseGdProp.floatValue, 50f, 500f);
                }
                if (popDeadbandProp != null)
                {
                    EditorGUILayout.PropertyField(popDeadbandProp, new GUIContent(isJapanese ? "不感帯 (ms)" : "Deadband (ms)"));
                    popDeadbandProp.floatValue = Mathf.Clamp(popDeadbandProp.floatValue, 0f, 150f);
                }
                if (popGainProp != null)
                {
                    EditorGUILayout.PropertyField(popGainProp, new GUIContent(isJapanese ? "補正ゲイン" : "Correction Gain"));
                    popGainProp.floatValue = Mathf.Clamp(popGainProp.floatValue, 0f, 1f);
                }
                if (popSpreadMaxProp != null)
                {
                    EditorGUILayout.PropertyField(popSpreadMaxProp, new GUIContent(isJapanese ? "IQR 減衰上限 (ms)" : "Spread Max IQR (ms)"));
                    popSpreadMaxProp.floatValue = Mathf.Clamp(popSpreadMaxProp.floatValue, 5f, 200f);
                }
                if (popMaxCapProp != null)
                {
                    EditorGUILayout.PropertyField(popMaxCapProp, new GUIContent(isJapanese ? "最大補正上限 (ms)" : "Max Cap (ms)"));
                    popMaxCapProp.floatValue = Mathf.Clamp(popMaxCapProp.floatValue, 0f, 120f);
                }
                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(isJapanese ? "デフォルトに戻す" : "Reset to Defaults", GUILayout.Width(140f)))
                {
                    if (baseDelayProp != null) baseDelayProp.intValue = 180;
                    if (humanOffsetProp != null) humanOffsetProp.intValue = 0;
                    if (audienceDelayProp != null) audienceDelayProp.intValue = 200;
                    if (forceFallbackProp != null) forceFallbackProp.boolValue = false;
                    if (syncAccuracyProp != null) syncAccuracyProp.floatValue = 0.04f;
                    if (readyTimeoutProp != null) readyTimeoutProp.floatValue = 25.0f;
                    if (errorThresholdProp != null) errorThresholdProp.floatValue = 50.0f;
                    if (popEnableProp != null) popEnableProp.boolValue = false;
                    if (popMinPlayersProp != null) popMinPlayersProp.intValue = 6;
                    if (popBaseGdProp != null) popBaseGdProp.floatValue = 210f;
                    if (popDeadbandProp != null) popDeadbandProp.floatValue = 25f;
                    if (popGainProp != null) popGainProp.floatValue = 0.5f;
                    if (popSpreadMaxProp != null) popSpreadMaxProp.floatValue = 40f;
                    if (popMaxCapProp != null) popMaxCapProp.floatValue = 65f;
                }
                EditorGUILayout.EndHorizontal();
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // 演出一覧（ソート＆手動並び替え対応）
            EditorGUILayout.BeginVertical(GUI.skin.box);
            int dirCount = _directionList != null ? _directionList.Count : 0;
            isFoldout = EditorGUILayout.Foldout(isFoldout, isJapanese ? $"演出一覧 ({dirCount})" : $"Direction List ({dirCount})", true);
            if (isFoldout && _directionList != null)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(isJapanese ? "ソート (並び替え)" : "Sort Directions", EditorStyles.miniBoldLabel);

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(isJapanese ? "演出名" : "Direction Name", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "昇順 (A→Z)" : "Asc (A→Z)")) SortDirections(DirectionListSync.CompareByDirectionNameAsc);
                if (GUILayout.Button(isJapanese ? "降順 (Z→A)" : "Desc (Z→A)")) SortDirections(DirectionListSync.CompareByDirectionNameDesc);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(isJapanese ? "GameObject名" : "GameObject Name", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "昇順 (A→Z)" : "Asc (A→Z)")) SortDirections(DirectionListSync.CompareByGameObjectNameAsc);
                if (GUILayout.Button(isJapanese ? "降順 (Z→A)" : "Desc (Z→A)")) SortDirections(DirectionListSync.CompareByGameObjectNameDesc);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Hierarchy", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "Hierarchy順でソート" : "Sort by Hierarchy Order")) SortDirections(DirectionListSync.CompareByHierarchyOrder);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(4f);

                if (_reorderableList == null) SetupReorderableList();

                _pendingMoveFrom = -1;
                _pendingMoveTo = -1;
                _reorderableList.DoLayoutList();

                if (_pendingMoveFrom >= 0 && _pendingMoveTo >= 0 &&
                    _pendingMoveFrom < _directionList.Count && _pendingMoveTo < _directionList.Count)
                {
                    DirectionObject movedItem = _directionList[_pendingMoveFrom];
                    _directionList.RemoveAt(_pendingMoveFrom);
                    _directionList.Insert(_pendingMoveTo, movedItem);
                    _reorderableList.index = _pendingMoveTo;
                    DirectionListSync.ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
                }
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndVertical();

            if (SSS_Core.ApplyModifiedProperties())
            {
                UdonSharpEditorUtility.CopyProxyToUdon(_SSSCore);
            }
        }

        internal static void SanitizePerformerObjectArray(SerializedProperty arrayProp, SSSCore sssCore, DirectionController dirController)
        {
            if (arrayProp == null || !arrayProp.isArray) return;
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                SerializedProperty elem = arrayProp.GetArrayElementAtIndex(i);
                GameObject obj = elem.objectReferenceValue as GameObject;
                if (obj != null && IsProtectedSystemObject(obj, sssCore, dirController))
                {
                    Debug.LogWarning($"[Stage Sync System] '{obj.name}' はSSSの主要機能を含むため登録を解除しました。", obj);
                    elem.objectReferenceValue = null;
                }
            }
        }

        internal static bool IsProtectedSystemObject(GameObject obj, SSSCore sssCore, DirectionController dirController)
        {
            if (obj == null) return false;
            Transform t = obj.transform;

            if (sssCore != null)
            {
                Transform coreTransform = sssCore.transform;
                if (t == coreTransform || coreTransform.IsChildOf(t) || t.IsChildOf(coreTransform)) return true;
            }

            if (dirController != null)
            {
                Transform dcTransform = dirController.transform;
                if (t == dcTransform || dcTransform.IsChildOf(t)) return true;
                Transform uiRoot = dcTransform.Find("UI");
                if (uiRoot != null && (t == uiRoot || uiRoot.IsChildOf(t) || t.IsChildOf(uiRoot))) return true;
                Transform perfUiRoot = dcTransform.Find(_performerRootObjectName);
                if (perfUiRoot != null && (t == perfUiRoot || perfUiRoot.IsChildOf(t) || t.IsChildOf(perfUiRoot))) return true;
            }

            if (obj.GetComponentInChildren<SSSCore>(true) != null || obj.GetComponentInParent<SSSCore>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSUIController>(true) != null || obj.GetComponentInParent<SSSUIController>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerUIController>(true) != null || obj.GetComponentInParent<SSSPerformerUIController>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerTrigger>(true) != null || obj.GetComponentInParent<SSSPerformerTrigger>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerProximityChecker>(true) != null || obj.GetComponentInParent<SSSPerformerProximityChecker>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSRuntimeManualSorter>(true) != null || obj.GetComponentInParent<SSSRuntimeManualSorter>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSManualSortItem>(true) != null || obj.GetComponentInParent<SSSManualSortItem>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionController>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionObject>(true) != null || obj.GetComponentInParent<DirectionObject>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionSwitch>(true) != null || obj.GetComponentInParent<DirectionSwitch>(true) != null) return true;
            if (obj.GetComponentInChildren<PerformerChecker>(true) != null || obj.GetComponentInParent<PerformerChecker>(true) != null) return true;
            if (obj.GetComponentInChildren<UIOperatorChecker>(true) != null || obj.GetComponentInParent<UIOperatorChecker>(true) != null) return true;
#if SSS_YAMAPLAYER
            if (obj.GetComponentInChildren<Controller>(true) != null || obj.GetComponentInParent<Controller>(true) != null) return true;
#endif
#if SSS_IWASYNC
            if (obj.GetComponentInChildren<VideoCore>(true) != null || obj.GetComponentInParent<VideoCore>(true) != null) return true;
#endif
            return false;
        }

        private void DrawIntegrationStatusBox(string title, bool isLinked)
        {
            EditorGUILayout.BeginVertical(GUI.skin.box);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            GUIContent content = new GUIContent(isLinked ? "Linked" : "Non-linked");
            Texture icon = isLinked
                ? EditorGUIUtility.IconContent("sv_icon_dot3_pix16_gizmo").image
                : EditorGUIUtility.IconContent("sv_icon_dot6_pix16_gizmo").image;
            EditorGUILayout.Space();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUIStyle style = new GUIStyle { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
            GUILayout.Label(content, style, GUILayout.Height(20));
            GUILayout.Label(icon, GUILayout.Width(20), GUILayout.Height(20));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawNotInstalledStatusBox(string playerName, bool isJapanese)
        {
            EditorGUILayout.BeginVertical(GUI.skin.box);
            EditorGUILayout.LabelField(isJapanese ? $"{playerName}連携状況" : $"{playerName} Integration Status", EditorStyles.boldLabel);
            GUIContent content = new GUIContent(isJapanese ? "未導入 (Non-installed)" : "Not Installed");
            Texture icon = EditorGUIUtility.IconContent("sv_icon_dot6_pix16_gizmo").image;
            EditorGUILayout.Space();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUIStyle style = new GUIStyle { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = new Color(0.6f, 0.6f, 0.6f, 1f);
            GUILayout.Label(content, style, GUILayout.Height(20));
            GUILayout.Label(icon, GUILayout.Width(20), GUILayout.Height(20));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void ImageOnGUI(Texture2D _image)
        {
            if (_image == null) return;
            const int margin = 40;
            float aspectRatio = (float)_image.height / _image.width;
            float inspectorWidth = Mathf.Max(10f, EditorGUIUtility.currentViewWidth - margin);
            float imageHeight = inspectorWidth * aspectRatio;
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(_image, GUILayout.Width(inspectorWidth), GUILayout.Height(imageHeight));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4f);
        }
    }
}
