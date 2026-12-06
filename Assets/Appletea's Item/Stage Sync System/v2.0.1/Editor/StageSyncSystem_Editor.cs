using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using UdonSharp;
using UdonSharpEditor;
#if SSS_YAMAPLAYER
using Yamadev.YamaStream;
#endif
#if SSS_IWASYNC
using HoshinoLabs.IwaSync3.Udon;
#endif

namespace AppleteaSystems.StageSyncSystem
{
    // Scriptに対するCustomEditorの設定
    [CustomEditor(typeof(DirectionController))]
    public partial class StageSyncSystem_Editor : Editor
    {
        // SerializedObjectでScriptのInstanceを管理
        SerializedObject SSS_Core;
        SerializedObject directionController;
        SerializedObject uiControllerSO;
        SerializedObject performerUIControllerSO;

        Texture2D Thumbnail;
        SSSCore _SSSCore;
        DirectionController _directionController;
        SSSUIController _uiController;
        SSSPerformerUIController _performerUIController;

#if SSS_YAMAPLAYER
        Controller _YamaPlayer_Controller = null;
#else
        Component _YamaPlayer_Controller = null;
#endif
#if SSS_IWASYNC
        VideoCore _Iwasync_Core = null;
#else
        Component _Iwasync_Core = null;
#endif
        List<DirectionObject> _directionList = new List<DirectionObject>();
        ReorderableList _reorderableList;

        const string _directionSWRootPath = "UI/Canvas/Panel/Playlist Menu/Scroll View/Scroll View/Viewport/Content";
        const string _performerSWRootPath = "Performer Portable UI/Canvas/Panel/StandbyPanel/Scroll View/Viewport/Content";
        const string _directionSW_BaseName = "DirectionSW";
        const string _bridgeObjectName = "Bridge";
        const string _uiObjectName = "UI";
        const string _performerRootObjectName = "Performer Portable UI";
        const string _logoTextureGuid = "8542a6d9111f0564fbefc0f19b061cf5";
        const string _logoFallbackPath = "Assets/Appletea's Item/Stage Sync System/v2.0.1/Texture/Stage Sync System Logo v1.5.png";

        bool isFoldout = true;
        bool isManualParamsFoldout = true;

        internal static bool IsProcessingSceneBuild { get; set; }
        private static bool IsBuildTime => IsProcessingSceneBuild || BuildPipeline.isBuildingPlayer;
        int _pendingMoveFrom = -1;
        int _pendingMoveTo = -1;

        internal static Texture2D LoadLogoTexture()
        {
            string path = AssetDatabase.GUIDToAssetPath(_logoTextureGuid);
            if (string.IsNullOrEmpty(path))
            {
                path = _logoFallbackPath;
            }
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

            // Coreの取得
            _SSSCore = GetSSSCore(_directionController);
            if (_SSSCore == null) return;

            SSS_Core = new SerializedObject(_SSSCore);

            // 各動画プレイヤーの取得・設定
            _YamaPlayer_Controller = GetYamaPlayerController();
            _Iwasync_Core = GetIwasyncCore();

            SetVideoPlayers(_YamaPlayer_Controller, _Iwasync_Core, SSS_Core);
            SetSSSCore(directionController, _SSSCore);

            // シーン上のオブジェクトである場合、Bridge・UIController・PerformerPortableUIの自動構成とUIスイッチの生成を実行
            if (!EditorUtility.IsPersistent(_directionController.gameObject))
            {
                SetupBridges(_SSSCore, _YamaPlayer_Controller, _Iwasync_Core, SSS_Core);
                SetupUIController(_directionController, directionController, _SSSCore, SSS_Core, out _uiController, out uiControllerSO);
                SetupPerformerPortableUI(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, out _performerUIController, out performerUIControllerSO);

                GetSyncedDirectionList(SSS_Core, out _directionList);
                ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
                SetupReorderableList();
            }
            else
            {
                _uiController = GetUIController(_directionController);
                if (_uiController != null)
                {
                    uiControllerSO = new SerializedObject(_uiController);
                }
                _performerUIController = GetPerformerUIController(_directionController);
                if (_performerUIController != null)
                {
                    performerUIControllerSO = new SerializedObject(_performerUIController);
                }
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
                ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
            };
        }

#if SSS_YAMAPLAYER
        internal static Controller GetYamaPlayerController()
        {
            Controller[] controllers = FindObjectsByType<Controller>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (controllers != null && controllers.Length > 0) return controllers[0];
            return null;
        }
#else
        internal static Component GetYamaPlayerController()
        {
            return null;
        }
#endif

#if SSS_IWASYNC
        internal static VideoCore GetIwasyncCore()
        {
            VideoCore[] coreTemp = FindObjectsByType<VideoCore>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (coreTemp != null && coreTemp.Length > 0) return coreTemp[0];
            return null;
        }
#else
        internal static Component GetIwasyncCore()
        {
            return null;
        }
#endif

        internal static SSSCore GetSSSCore(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSCore childCore = dirController.GetComponentInChildren<SSSCore>(true);
                if (childCore != null) return childCore;
            }
            SSSCore[] coreTemp = FindObjectsByType<SSSCore>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (coreTemp != null && coreTemp.Length > 0) return coreTemp[0];
            return null;
        }

        internal static SSSUIController GetUIController(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSUIController childUI = dirController.GetComponentInChildren<SSSUIController>(true);
                if (childUI != null) return childUI;
            }
            SSSUIController[] uiTemp = FindObjectsByType<SSSUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (uiTemp != null && uiTemp.Length > 0) return uiTemp[0];
            return null;
        }

        internal static SSSPerformerUIController GetPerformerUIController(DirectionController dirController = null)
        {
            if (dirController != null)
            {
                SSSPerformerUIController childPerfUI = dirController.GetComponentInChildren<SSSPerformerUIController>(true);
                if (childPerfUI != null) return childPerfUI;
            }
            SSSPerformerUIController[] perfTemp = FindObjectsByType<SSSPerformerUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (perfTemp != null && perfTemp.Length > 0) return perfTemp[0];
            return null;
        }

        /// <summary>
        /// SSSCore._directions に保存されている既存の並び順を保持しつつ、
        /// シーン上に新規追加された DirectionObject を末尾へ追加し、削除されたものを除外したリストを取得する。
        /// </summary>

        private void SetSSSCore(SerializedObject dirControllerSO, SSSCore sssCore)
        {
            dirControllerSO.Update();
            dirControllerSO.FindProperty("SSS_core").objectReferenceValue = sssCore;
            dirControllerSO.ApplyModifiedProperties();
        }

        internal static List<GameObject> SyncDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName, List<DirectionObject> directionList)
        {
            List<GameObject> tempList = new List<GameObject>();
            if (DirectorSWRoot == null || directionList == null) return tempList;

            Transform baseTransform = DirectorSWRoot.Find(directionSW_BaseName);
            GameObject directionSW_Base = baseTransform != null ? baseTransform.gameObject : null;

            List<GameObject> existing = new List<GameObject>();
            for (int i = 0; i < DirectorSWRoot.childCount; i++)
            {
                Transform child = DirectorSWRoot.GetChild(i);
                if (child.name == directionSW_BaseName) continue;
                existing.Add(child.gameObject);
            }

            for (int i = 0; i < directionList.Count; i++)
            {
                if (directionList[i] == null) continue;

                GameObject itemGO = null;
                if (i < existing.Count && existing[i] != null)
                {
                    itemGO = existing[i];
                }
                else if (!IsBuildTime && directionSW_Base != null)
                {
                    // Prefabから生成しない理由として、Buttonコンポーネントの設定項目がPrefabにすると消えてしまう為
                    itemGO = Instantiate(directionSW_Base, DirectorSWRoot, false);
                }
                if (itemGO == null) continue;

                itemGO.SetActive(true);
                Transform btnTrans = itemGO.transform.Find("Button");
                Button itemBtn = btnTrans != null ? btnTrans.GetComponent<Button>() : itemGO.GetComponentInChildren<Button>(true);
                Transform titleTrans = itemGO.transform.Find("Button/Text");
                Text title = titleTrans != null
                    ? titleTrans.GetComponent<Text>()
                    : (itemBtn != null ? itemBtn.GetComponentInChildren<Text>(true) : itemGO.GetComponentInChildren<Text>(true));
                if (title != null) title.text = directionList[i].directionName;
                tempList.Add(itemGO);
            }

            for (int i = existing.Count - 1; i >= directionList.Count; i--)
            {
                GameObject excess = existing[i];
                if (excess == null) continue;
                if (!IsBuildTime && !PrefabUtility.IsPartOfPrefabInstance(excess))
                {
                    DestroyImmediate(excess);
                }
                else
                {
                    excess.SetActive(false);
                }
            }

            return tempList;
        }


        private void SortDirections(Comparison<DirectionObject> comparison)
        {
            if (_directionList == null || _directionList.Count <= 1) return;
            _directionList.Sort(comparison);
            ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
        }

        public override void OnInspectorGUI()
        {
            // サムネイル・ロゴ表示
            if (Thumbnail == null)
            {
                Thumbnail = LoadLogoTexture();
            }
            if (Thumbnail != null)
            {
                ImageOnGUI(Thumbnail);
            }

            base.OnInspectorGUI();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Cannot edit properties in Play mode", MessageType.Warning);
                return;
            }

            if (_SSSCore == null || SSS_Core == null) return;

            SSS_Core.Update();
            bool isJapanese = Application.systemLanguage == SystemLanguage.Japanese;

            // Inspectorに表示される内容をOverride
            EditorGUILayout.BeginVertical(GUI.skin.box);

            // 使用動画プレイヤー選択
            EditorGUILayout.BeginVertical(GUI.skin.box);
            SerializedProperty playerTypeProp = SSS_Core.FindProperty("_videoPlayerType");
            if (playerTypeProp != null)
            {
                string modeLabel = isJapanese ? "使用動画プレイヤー" : "Target Video Player";
                EditorGUILayout.PropertyField(playerTypeProp, new GUIContent(modeLabel));
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // YamaPlayer 連携状況
#if SSS_YAMAPLAYER
            DrawIntegrationStatusBox(
                isJapanese ? "YamaPlayer連携状況" : "YamaPlayer Integration Status",
                _YamaPlayer_Controller != null
            );
#else
            DrawNotInstalledStatusBox("YamaPlayer", isJapanese);
#endif

            EditorGUILayout.Space();

            // iwaSync 連携状況
#if SSS_IWASYNC
            DrawIntegrationStatusBox(
                isJapanese ? "iwaSync連携状況" : "iwaSync Integration Status",
                _Iwasync_Core != null
            );
#else
            DrawNotInstalledStatusBox("iwaSync", isJapanese);
#endif

            EditorGUILayout.Space();

            // 演者専用オブジェクト切り替え設定
            EditorGUILayout.BeginVertical(GUI.skin.box);
            EditorGUILayout.LabelField(
                isJapanese ? "演者専用オブジェクト切り替え (Performer Object Toggle)" : "Performer Object Toggle",
                EditorStyles.boldLabel
            );
            EditorGUI.indentLevel++;
            SerializedProperty enableObjsProp = SSS_Core.FindProperty("_performerEnableObjects");
            if (enableObjsProp != null)
            {
                string enableLabel = isJapanese
                    ? "演者のみ有効化するオブジェクト"
                    : "Objects Enabled Only for Performers";
                EditorGUILayout.PropertyField(enableObjsProp, new GUIContent(enableLabel), true);
                SanitizePerformerObjectArray(enableObjsProp, _SSSCore, _directionController);
            }
            SerializedProperty disableObjsProp = SSS_Core.FindProperty("_performerDisableObjects");
            if (disableObjsProp != null)
            {
                string disableLabel = isJapanese
                    ? "演者のみ無効化するオブジェクト"
                    : "Objects Disabled Only for Performers";
                EditorGUILayout.PropertyField(disableObjsProp, new GUIContent(disableLabel), true);
                SanitizePerformerObjectArray(disableObjsProp, _SSSCore, _directionController);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // システムパラメータ設定 (Manual Parameters)
            EditorGUILayout.BeginVertical(GUI.skin.box);
            string manualParamsLabel = isJapanese
                ? "パラメータ設定 (Manual Parameters)"
                : "Manual Parameters";
            isManualParamsFoldout = EditorGUILayout.Foldout(isManualParamsFoldout, manualParamsLabel, true);
            if (isManualParamsFoldout)
            {
                EditorGUI.indentLevel++;

                SerializedProperty baseDelayProp = SSS_Core.FindProperty("BaseSystemDelay");
                if (baseDelayProp != null)
                {
                    string label = isJapanese ? "基本システム遅延 (ms)" : "Base System Delay (ms)";
                    string tip = isJapanese
                        ? "動的遅延計算時に加算されるVRChatアバターIK補間およびパイプライン基本遅延 (ミリ秒)"
                        : "Milliseconds (VRChat avatar IK interpolation & pipeline base delay added to dynamic latency calculation)";
                    EditorGUILayout.PropertyField(baseDelayProp, new GUIContent(label, tip));
                    if (baseDelayProp.intValue < 0) baseDelayProp.intValue = 0;
                }

                SerializedProperty audienceDelayProp = SSS_Core.FindProperty("AudienceDelays");
                if (audienceDelayProp != null)
                {
                    string label = isJapanese ? "フォールバック遅延 (ms)" : "Fallback Audience Delay (ms)";
                    string tip = isJapanese
                        ? "動的遅延計算が利用不可またはFallback使用時の観客・演者間遅延 (ミリ秒)"
                        : "Milliseconds (Fallback delay when dynamic latency calculation is unavailable or forced to fallback)";
                    EditorGUILayout.PropertyField(audienceDelayProp, new GUIContent(label, tip));
                    if (audienceDelayProp.intValue < 0) audienceDelayProp.intValue = 0;
                }

                SerializedProperty syncAccuracyProp = SSS_Core.FindProperty("SyncAccuracy");
                if (syncAccuracyProp != null)
                {
                    string label = isJapanese ? "同期許容誤差 (秒)" : "Sync Drift Threshold (s)";
                    string tip = isJapanese
                        ? "動画プレイヤーと演出タイムラインのズレ許容閾値 (秒)"
                        : "Timeline sync drift threshold in seconds";
                    EditorGUILayout.PropertyField(syncAccuracyProp, new GUIContent(label, tip));
                    if (syncAccuracyProp.floatValue < 0.001f) syncAccuracyProp.floatValue = 0.001f;
                }

                SerializedProperty readyTimeoutProp = SSS_Core.FindProperty("ReadyTimeout");
                if (readyTimeoutProp != null)
                {
                    string label = isJapanese ? "ロード待機タイムアウト (秒)" : "Ready Timeout (s)";
                    string tip = isJapanese
                        ? "全員の動画読み込み完了を待機する最大秒数 (秒)"
                        : "Maximum seconds to wait for all players to finish loading the video";
                    EditorGUILayout.PropertyField(readyTimeoutProp, new GUIContent(label, tip));
                    if (readyTimeoutProp.floatValue < 1.0f) readyTimeoutProp.floatValue = 1.0f;
                }

                SerializedProperty errorThresholdProp = SSS_Core.FindProperty("ErrorAbortThreshold");
                if (errorThresholdProp != null)
                {
                    string label = isJapanese ? "上演中断エラー率閾値 (%)" : "Error Abort Threshold (%)";
                    string tip = isJapanese
                        ? "動画読み込み失敗により上演を中断するプレイヤーの割合閾値 (0-100%)"
                        : "Percentage of players failing to load required to abort stage playback (0-100%)";
                    EditorGUILayout.PropertyField(errorThresholdProp, new GUIContent(label, tip));
                    errorThresholdProp.floatValue = Mathf.Clamp(errorThresholdProp.floatValue, 0f, 100f);
                }

                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(isJapanese ? "デフォルトに戻す" : "Reset to Defaults", GUILayout.Width(140f)))
                {
                    if (baseDelayProp != null) baseDelayProp.intValue = 260;
                    if (audienceDelayProp != null) audienceDelayProp.intValue = 370;
                    if (syncAccuracyProp != null) syncAccuracyProp.floatValue = 0.04f;
                    if (readyTimeoutProp != null) readyTimeoutProp.floatValue = 25.0f;
                    if (errorThresholdProp != null) errorThresholdProp.floatValue = 50.0f;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            // 演出一覧（ソート＆手動並び替え対応）
            EditorGUILayout.BeginVertical(GUI.skin.box);
            int dirCount = _directionList != null ? _directionList.Count : 0;
            string listLabel = isJapanese ? $"演出一覧 ({dirCount})" : $"Direction List ({dirCount})";
            isFoldout = EditorGUILayout.Foldout(isFoldout, listLabel, true);
            if (isFoldout && _directionList != null)
            {
                EditorGUILayout.Space(2f);

                // ソートボタン群
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(isJapanese ? "ソート (並び替え)" : "Sort Directions", EditorStyles.miniBoldLabel);

                // 1. 演出名ソート
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(isJapanese ? "演出名" : "Direction Name", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "昇順 (A→Z)" : "Asc (A→Z)"))
                {
                    SortDirections(CompareByDirectionNameAsc);
                }
                if (GUILayout.Button(isJapanese ? "降順 (Z→A)" : "Desc (Z→A)"))
                {
                    SortDirections(CompareByDirectionNameDesc);
                }
                EditorGUILayout.EndHorizontal();

                // 2. GameObject名ソート
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(isJapanese ? "GameObject名" : "GameObject Name", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "昇順 (A→Z)" : "Asc (A→Z)"))
                {
                    SortDirections(CompareByGameObjectNameAsc);
                }
                if (GUILayout.Button(isJapanese ? "降順 (Z→A)" : "Desc (Z→A)"))
                {
                    SortDirections(CompareByGameObjectNameDesc);
                }
                EditorGUILayout.EndHorizontal();

                // 3. Hierarchy順ソート
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(isJapanese ? "Hierarchy" : "Hierarchy", GUILayout.Width(105f));
                if (GUILayout.Button(isJapanese ? "Hierarchy順でソート" : "Sort by Hierarchy Order"))
                {
                    SortDirections(CompareByHierarchyOrder);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(4f);

                // 手動並び替えリスト (ReorderableList + ▲/▼ボタン)
                if (_reorderableList == null)
                {
                    SetupReorderableList();
                }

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
                    ApplyDirectionOrder(_directionController, directionController, _SSSCore, SSS_Core, _uiController, uiControllerSO, _directionList, _performerUIController, performerUIControllerSO);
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
                    Debug.LogWarning(
                        $"[Stage Sync System] '{obj.name}' はSSSの主要機能（または動画プレイヤー・演出オブジェクト）を含むため、" +
                        "演者専用オブジェクト切り替えの対象には設定できません。登録を解除しました。",
                        obj
                    );
                    elem.objectReferenceValue = null;
                }
            }
        }

        internal static bool IsProtectedSystemObject(GameObject obj, SSSCore sssCore, DirectionController dirController)
        {
            if (obj == null) return false;
            Transform t = obj.transform;

            // 1. SSSCore自身・子階層（Bridge等）・親階層の保護
            if (sssCore != null)
            {
                Transform coreTransform = sssCore.transform;
                if (t == coreTransform || coreTransform.IsChildOf(t) || t.IsChildOf(coreTransform)) return true;
            }

            // 2. DirectionControllerルート・UI階層・演者端末階層の保護
            if (dirController != null)
            {
                Transform dcTransform = dirController.transform;
                if (t == dcTransform || dcTransform.IsChildOf(t)) return true;

                Transform uiRoot = dcTransform.Find("UI");
                if (uiRoot != null && (t == uiRoot || uiRoot.IsChildOf(t) || t.IsChildOf(uiRoot))) return true;

                Transform perfUiRoot = dcTransform.Find(_performerRootObjectName);
                if (perfUiRoot != null && (t == perfUiRoot || perfUiRoot.IsChildOf(t) || t.IsChildOf(perfUiRoot))) return true;
            }

            // 3. SSS主要コンポーネント・動画プレイヤー・演出コンポーネントを含むオブジェクト（または親・子階層）の保護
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
            GUIStyle style = new GUIStyle
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };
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
            string title = isJapanese ? $"{playerName}連携状況" : $"{playerName} Integration Status";
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

            GUIContent content = new GUIContent(isJapanese ? "未導入 (Non-installed)" : "Not Installed");
            Texture icon = EditorGUIUtility.IconContent("sv_icon_dot6_pix16_gizmo").image;

            EditorGUILayout.Space();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUIStyle style = new GUIStyle
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };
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
