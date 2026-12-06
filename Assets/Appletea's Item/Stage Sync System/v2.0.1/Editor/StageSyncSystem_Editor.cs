using System;
using System.Collections.Generic;
using System.IO;
#if SSS_IWASYNC
using HoshinoLabs.IwaSync3.Udon;
#endif
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
#if SSS_YAMAPLAYER
using Yamadev.YamaStream;
#endif

namespace AppleteaSystems.StageSyncSystem
{
    // Scriptに対するCustomEditorの設定
    [CustomEditor(typeof(DirectionController))]
    public class StageSyncSystem_Editor : Editor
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
        internal static void GetSyncedDirectionList(SerializedObject sssCoreSO, out List<DirectionObject> directionList)
        {
            directionList = new List<DirectionObject>();

            DirectionObject[] foundObjects = FindObjectsByType<DirectionObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            HashSet<DirectionObject> foundSet = new HashSet<DirectionObject>(foundObjects);
            HashSet<DirectionObject> addedSet = new HashSet<DirectionObject>();

            // 1. 既存の保存順序を優先して引き継ぐ
            if (sssCoreSO != null)
            {
                sssCoreSO.Update();
                SerializedProperty dirProp = sssCoreSO.FindProperty("_directions");
                if (dirProp != null)
                {
                    for (int i = 0; i < dirProp.arraySize; i++)
                    {
                        DirectionObject existing = dirProp.GetArrayElementAtIndex(i).objectReferenceValue as DirectionObject;
                        if (existing != null && foundSet.Contains(existing) && !addedSet.Contains(existing))
                        {
                            directionList.Add(existing);
                            addedSet.Add(existing);
                        }
                    }
                }
            }

            // 2. 新規追加された DirectionObject を収集（初回や複数同時追加時はHierarchy順で末尾に追加）
            List<DirectionObject> newObjects = new List<DirectionObject>();
            for (int i = 0; i < foundObjects.Length; i++)
            {
                DirectionObject candidate = foundObjects[i];
                if (candidate != null && !addedSet.Contains(candidate))
                {
                    newObjects.Add(candidate);
                    addedSet.Add(candidate);
                }
            }

            if (newObjects.Count > 0)
            {
                newObjects.Sort(CompareByHierarchyOrder);
                directionList.AddRange(newObjects);
            }
        }

        internal static int CompareByDirectionNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.directionName, y.directionName, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        internal static int CompareByDirectionNameDesc(DirectionObject x, DirectionObject y)
        {
            return -CompareByDirectionNameAsc(x, y);
        }

        internal static int CompareByGameObjectNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.gameObject.name, y.gameObject.name, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        internal static int CompareByGameObjectNameDesc(DirectionObject x, DirectionObject y)
        {
            return -CompareByGameObjectNameAsc(x, y);
        }

        internal static int CompareByHierarchyOrder(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            return CompareTransformHierarchy(x.transform, y.transform);
        }

        private static int CompareTransformHierarchy(Transform a, Transform b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            List<Transform> pathA = GetTransformPath(a);
            List<Transform> pathB = GetTransformPath(b);

            int minDepth = Mathf.Min(pathA.Count, pathB.Count);
            for (int i = 0; i < minDepth; i++)
            {
                if (pathA[i] != pathB[i])
                {
                    return pathA[i].GetSiblingIndex().CompareTo(pathB[i].GetSiblingIndex());
                }
            }

            return pathA.Count.CompareTo(pathB.Count);
        }

        private static List<Transform> GetTransformPath(Transform t)
        {
            List<Transform> path = new List<Transform>();
            Transform current = t;
            while (current != null)
            {
                path.Add(current);
                current = current.parent;
            }
            path.Reverse();
            return path;
        }

        internal static void ApplyDirectionOrder(
            DirectionController dirController,
            SerializedObject dirControllerSO,
            SSSCore sssCore,
            SerializedObject sssCoreSO,
            SSSUIController uiController,
            SerializedObject uiControllerSO,
            List<DirectionObject> directionList,
            SSSPerformerUIController performerUIController = null,
            SerializedObject performerUIControllerSO = null)
        {
            if (dirController == null || sssCore == null || directionList == null) return;

            if (performerUIController == null)
            {
                performerUIController = GetPerformerUIController(dirController);
            }
            if (performerUIController != null && performerUIControllerSO == null)
            {
                performerUIControllerSO = new SerializedObject(performerUIController);
            }

            List<GameObject> directionSWList = new List<GameObject>();
            Transform directorSWRoot = ResolveDirectionSWRoot(dirController.transform, uiControllerSO, _directionSWRootPath);
            if (directorSWRoot != null)
            {
                if (uiController != null)
                {
                    VRC.Udon.UdonBehaviour uiUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController);
                    Transform baseBtnTransform = directorSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (uiUdon != null && baseBtnTransform != null)
                    {
                        Button baseBtn = baseBtnTransform.GetComponent<Button>();
                        if (baseBtn != null)
                        {
                            ConfigureDirectionSWTemplateButton(baseBtn, uiUdon, "OnButtonClicked");
                        }
                    }
                }

                directionSWList = SyncDirectionSW(directorSWRoot, _directionSW_BaseName, directionList);
                SettingDirection_UIController(uiControllerSO, directionSWList);
            }

            // ランタイム手動並び替えドロワー (ManualSortDrawer) の構築とアイテム生成・結線
            SetupRuntimeManualSorter(dirController, sssCore, uiController, uiControllerSO, directionList);

            // 演者用操作端末 (Performer Portable UI) 側の演出予約ボタン群も同期生成・結線
            List<GameObject> performerSWList = new List<GameObject>();
            Transform performerSWRoot = ResolveDirectionSWRoot(dirController.transform, performerUIControllerSO, _performerSWRootPath);
            if (performerSWRoot != null)
            {
                if (performerUIController != null)
                {
                    VRC.Udon.UdonBehaviour perfUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUIController);
                    Transform perfBaseBtnTransform = performerSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (perfUdon != null && perfBaseBtnTransform != null)
                    {
                        Button perfBaseBtn = perfBaseBtnTransform.GetComponent<Button>();
                        if (perfBaseBtn != null)
                        {
                            ConfigureDirectionSWTemplateButton(perfBaseBtn, perfUdon, "OnButtonClicked");
                        }
                    }
                }

                performerSWList = SyncDirectionSW(performerSWRoot, _directionSW_BaseName, directionList);
                SettingDirection_UIController(performerUIControllerSO, performerSWList);
            }
            SettingDirection_Core(sssCoreSO, directionList);

            UdonSharpEditorUtility.CopyProxyToUdon(dirController);
            UdonSharpEditorUtility.CopyProxyToUdon(sssCore);
            EditorUtility.SetDirty(dirController);
            EditorUtility.SetDirty(sssCore);

            if (uiController != null)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(uiController);
                EditorUtility.SetDirty(uiController);
            }

            if (performerUIController != null)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(performerUIController);
                EditorUtility.SetDirty(performerUIController);
            }
        }

        internal static void SetVideoPlayers(Component yamaController, Component iwasyncCore, SerializedObject sssCoreSO)
        {
            sssCoreSO.Update();

            SerializedProperty yamaProp = sssCoreSO.FindProperty("YamaPlayer_controller");
            if (yamaProp != null) yamaProp.objectReferenceValue = yamaController;

            SerializedProperty iwaProp = sssCoreSO.FindProperty("Iwasync_core");
            if (iwaProp != null) iwaProp.objectReferenceValue = iwasyncCore;

            // 片方のプレイヤーのみシーンに存在する場合は自動的にそのプレイヤー種別を選択
            SerializedProperty typeProp = sssCoreSO.FindProperty("_videoPlayerType");
            if (typeProp != null)
            {
                if (yamaController != null && iwasyncCore == null)
                {
                    typeProp.enumValueIndex = (int)VideoPlayerType.YamaPlayer;
                }
                else if (iwasyncCore != null && yamaController == null)
                {
                    typeProp.enumValueIndex = (int)VideoPlayerType.IwaSync;
                }
            }

            sssCoreSO.ApplyModifiedProperties();
        }

        internal static void SetupBridges(SSSCore sssCore, Component yamaController, Component iwasyncCore, SerializedObject sssCoreSO)
        {
            if (sssCore == null || EditorUtility.IsPersistent(sssCore.gameObject)) return;

            Transform bridgeTransform = sssCore.transform.Find(_bridgeObjectName);
            GameObject bridgeGO = bridgeTransform != null ? bridgeTransform.gameObject : null;
            if (bridgeGO == null && !IsBuildTime)
            {
                bridgeGO = new GameObject(_bridgeObjectName);
                bridgeGO.transform.SetParent(sssCore.transform, false);
            }

            // YamaPlayer Bridge
            SSSYamaBridge yamaBridge = sssCore.GetComponentInChildren<SSSYamaBridge>(true);
#if SSS_YAMAPLAYER
            if (yamaBridge == null && yamaController != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSYamaBridge)) != null)
            {
                if (!IsBuildTime && bridgeGO != null)
                {
                    yamaBridge = bridgeGO.AddUdonSharpComponent<SSSYamaBridge>();
                    UdonSharpEditorUtility.GetBackingUdonBehaviour(yamaBridge).SyncMethod = Networking.SyncType.None;
                }
                else if (IsBuildTime)
                {
                    Debug.LogWarning("[Stage Sync System] SSSYamaBridge が未設定です。ビルド前に Edit モードで StageSyncSystem を選択して初期化してください。", sssCore);
                }
            }
            if (yamaBridge != null)
            {
                SerializedObject yamaBridgeSO = new SerializedObject(yamaBridge);
                yamaBridgeSO.Update();
                yamaBridgeSO.FindProperty("_sssCore").objectReferenceValue = sssCore;
                SerializedProperty ctrlProp = yamaBridgeSO.FindProperty("_controller");
                if (ctrlProp != null) ctrlProp.objectReferenceValue = yamaController;
                yamaBridgeSO.ApplyModifiedProperties();
                UdonSharpEditorUtility.CopyProxyToUdon(yamaBridge);
            }
#endif

            // IwaSync Bridge
            SSSIwaSyncBridge iwaBridge = sssCore.GetComponentInChildren<SSSIwaSyncBridge>(true);
#if SSS_IWASYNC
            if (iwaBridge == null && iwasyncCore != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSIwaSyncBridge)) != null)
            {
                if (!IsBuildTime && bridgeGO != null)
                {
                    iwaBridge = bridgeGO.AddUdonSharpComponent<SSSIwaSyncBridge>();
                    UdonSharpEditorUtility.GetBackingUdonBehaviour(iwaBridge).SyncMethod = Networking.SyncType.None;
                }
                else if (IsBuildTime)
                {
                    Debug.LogWarning("[Stage Sync System] SSSIwaSyncBridge が未設定です。ビルド前に Edit モードで StageSyncSystem を選択して初期化してください。", sssCore);
                }
            }
            if (iwaBridge != null)
            {
                SerializedObject iwaBridgeSO = new SerializedObject(iwaBridge);
                iwaBridgeSO.Update();
                iwaBridgeSO.FindProperty("_sssCore").objectReferenceValue = sssCore;
                SerializedProperty coreProp = iwaBridgeSO.FindProperty("_iwasyncCore");
                if (coreProp != null) coreProp.objectReferenceValue = iwasyncCore;
                iwaBridgeSO.ApplyModifiedProperties();
                UdonSharpEditorUtility.CopyProxyToUdon(iwaBridge);
            }
#endif

            sssCoreSO.Update();
            SerializedProperty yamaBridgeProp = sssCoreSO.FindProperty("_yamaBridge");
            if (yamaBridgeProp != null) yamaBridgeProp.objectReferenceValue = yamaBridge;
            SerializedProperty iwaBridgeProp = sssCoreSO.FindProperty("_iwaSyncBridge");
            if (iwaBridgeProp != null) iwaBridgeProp.objectReferenceValue = iwaBridge;
            sssCoreSO.ApplyModifiedProperties();
        }

        internal static void SetupUIController(
            DirectionController dirController,
            SerializedObject dirControllerSO,
            SSSCore sssCore,
            SerializedObject sssCoreSO,
            out SSSUIController uiController,
            out SerializedObject uiSO)
        {
            uiController = null;
            uiSO = null;

            if (dirController == null || EditorUtility.IsPersistent(dirController.gameObject)) return;

            uiController = dirController.GetComponentInChildren<SSSUIController>(true);
            if (uiController == null && !IsBuildTime && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSUIController)) != null)
            {
                Transform uiTransform = dirController.transform.Find(_uiObjectName);
                GameObject uiGO = uiTransform != null ? uiTransform.gameObject : dirController.gameObject;
                uiController = uiGO.AddUdonSharpComponent<SSSUIController>();
                UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController).SyncMethod = Networking.SyncType.Manual;
            }

            if (uiController == null) return;

            uiSO = new SerializedObject(uiController);
            uiSO.Update();

            SerializedProperty coreProp = uiSO.FindProperty("_sssCore");
            if (coreProp != null) coreProp.objectReferenceValue = sssCore;

            Transform root = dirController.transform;

            // Status UI
            AssignIfNull(uiSO, "_loadedPlayerCountText", FindComponent<Text>(root, "UI/Canvas/Panel/Status/Loaded Player/Loaded Player num"));
            AssignIfNull(uiSO, "_performerStatusText", FindComponent<Text>(root, "UI/Canvas/Panel/Status/Performer Status/Performer Status"));
            AssignIfNull(uiSO, "_performerLoadedObject", FindGameObject(root, "UI/Canvas/Panel/Status/Performer Status/Ready"));
            AssignIfNull(uiSO, "_performerErrorObject", FindGameObject(root, "UI/Canvas/Panel/Status/Performer Status/Warning"));
            AssignIfNull(uiSO, "_delayStatusText", FindComponent<Text>(root, "UI/Canvas/Panel/Status/Delay Status/Delay Status"));

            // Direction Sort UI
            Transform sortHorizon = root.Find("UI/Canvas/Panel/Settings Menu/Direction Sort/Horizon");
            Toggle sortHierarchyToggle = GetChildComponent<Toggle>(sortHorizon, 0);
            Toggle sortByNameToggle = GetChildComponent<Toggle>(sortHorizon, 1);
            Toggle sortManualToggle = GetChildComponent<Toggle>(sortHorizon, 2);
            AssignIfNull(uiSO, "_sortHierarchyToggle", sortHierarchyToggle);
            AssignIfNull(uiSO, "_sortByNameToggle", sortByNameToggle);
            AssignIfNull(uiSO, "_sortManualToggle", sortManualToggle);

            // Error Detection (Force Launch & Video Fallback) UI
            Transform errorVertical = root.Find("UI/Canvas/Panel/Settings Menu/Error Detection/Vertical");
            Toggle ignoreThresholdToggle = ResolveRef(uiSO, "_ignoreThresholdToggle", GetChildComponent<Toggle>(errorVertical, 0));
            Toggle ignorePerformerToggle = ResolveRef(uiSO, "_ignorePerformerErrorToggle", GetChildComponent<Toggle>(errorVertical, 1));
            Transform durationFormTransform = errorVertical != null && errorVertical.childCount > 2 ? errorVertical.GetChild(2) : null;
            Transform durationHorizon = durationFormTransform != null ? durationFormTransform.Find("Horizon") : null;
            Toggle durationOnceToggle = ResolveRef(uiSO, "_durationOnceToggle", GetChildComponent<Toggle>(durationHorizon, 0));
            Toggle durationAlwaysToggle = ResolveRef(uiSO, "_durationAlwaysToggle", GetChildComponent<Toggle>(durationHorizon, 1));
            Toggle autoUnityFallbackToggle = ResolveRef(uiSO, "_autoUnityFallbackToggle", FindComponent<Toggle>(errorVertical, "AutoUnityFallbackToggle"));
            Toggle forceUnityPlayerToggle = ResolveRef(uiSO, "_forceUnityVideoPlayerToggle", FindComponent<Toggle>(errorVertical, "ForceUnityVideoPlayerToggle"));
            AssignIfNull(uiSO, "_forceLaunchDurationForm", durationFormTransform != null ? durationFormTransform.gameObject : null);

            // Delay Calculation UI
            Transform delayHorizon = root.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation/Horizon");
            Toggle delayDefaultToggle = GetChildComponent<Toggle>(delayHorizon, 0);
            Toggle delayFallbackToggle = GetChildComponent<Toggle>(delayHorizon, 1);
            AssignIfNull(uiSO, "_delayDefaultToggle", delayDefaultToggle);
            AssignIfNull(uiSO, "_delayFallbackToggle", delayFallbackToggle);

            uiSO.ApplyModifiedProperties();

            // Backing UdonBehaviour への Toggle イベント自動結線
            VRC.Udon.UdonBehaviour uiUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController);
            if (uiUdon != null)
            {
                ConfigureToggleForUdon(uiSO.FindProperty("_sortHierarchyToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_sortByNameToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_sortByNameDescToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_sortByGameObjectNameAscToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_sortByGameObjectNameDescToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");

                // Force Launchの2つのスイッチは独立トグルのためToggleGroupを解除して結線
                ConfigureToggleForUdon(uiSO.FindProperty("_ignoreThresholdToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                ConfigureToggleForUdon(uiSO.FindProperty("_ignorePerformerErrorToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchToggleChanged", clearGroup: true);

                // 有効期間ラジオボタンは初期状態（Force Launch両方OFF）では Toggle.interactable のみ操作無効化（フォーム自体は常に表示）
                bool anyForceLaunchOn = (ignoreThresholdToggle != null && ignoreThresholdToggle.isOn) || (ignorePerformerToggle != null && ignorePerformerToggle.isOn);
                ConfigureToggleForUdon(uiSO.FindProperty("_durationOnceToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchDurationToggleChanged", clearGroup: false, interactable: anyForceLaunchOn);
                ConfigureToggleForUdon(uiSO.FindProperty("_durationAlwaysToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchDurationToggleChanged", clearGroup: false, interactable: anyForceLaunchOn);
                GameObject durationFormGO = uiSO.FindProperty("_forceLaunchDurationForm")?.objectReferenceValue as GameObject;
                if (durationFormGO != null && !durationFormGO.activeSelf)
                {
                    durationFormGO.SetActive(true);
                    EditorUtility.SetDirty(durationFormGO);
                }

                ConfigureToggleForUdon(uiSO.FindProperty("_delayDefaultToggle")?.objectReferenceValue as Toggle, uiUdon, "OnDelayCalculationToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_delayFallbackToggle")?.objectReferenceValue as Toggle, uiUdon, "OnDelayCalculationToggleChanged");
                ConfigureToggleForUdon(uiSO.FindProperty("_autoUnityFallbackToggle")?.objectReferenceValue as Toggle, uiUdon, "OnVideoFallbackToggleChanged", clearGroup: true);
                ConfigureToggleForUdon(uiSO.FindProperty("_forceUnityVideoPlayerToggle")?.objectReferenceValue as Toggle, uiUdon, "OnVideoFallbackToggleChanged", clearGroup: true);

                SetupMainUIPlaybackControls(root, uiController, uiSO, uiUdon);
                SetupOptionalUrlOverrideUI(root, uiController, uiSO, uiUdon);
                SetupBeaconAssignmentUI(root, uiController, uiSO, uiUdon);
            }

            // DirectionController と SSSCore へ UIController 参照を保存
            if (dirControllerSO != null)
            {
                dirControllerSO.Update();
                SerializedProperty dcUiProp = dirControllerSO.FindProperty("_uiController");
                if (dcUiProp != null) dcUiProp.objectReferenceValue = uiController;
                dirControllerSO.ApplyModifiedProperties();
            }

            if (sssCoreSO != null)
            {
                sssCoreSO.Update();
                SerializedProperty coreUiProp = sssCoreSO.FindProperty("_uiController");
                if (coreUiProp != null) coreUiProp.objectReferenceValue = uiController;
                sssCoreSO.ApplyModifiedProperties();
            }

            UdonSharpEditorUtility.CopyProxyToUdon(uiController);
        }

        private static T ResolveRef<T>(SerializedObject so, string propName, T pathFallback) where T : UnityEngine.Object
        {
            if (so == null) return pathFallback;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return pathFallback;
            T existing = prop.objectReferenceValue as T;
            if (existing != null) return existing;
            if (pathFallback != null)
            {
                prop.objectReferenceValue = pathFallback;
            }
            return pathFallback;
        }

        private static T[] ResolveObjectArray<T>(SerializedProperty prop, T[] fallback) where T : UnityEngine.Object
        {
            int len = fallback != null ? fallback.Length : (prop != null && prop.isArray ? prop.arraySize : 0);
            T[] result = new T[len];
            if (prop == null || !prop.isArray) return fallback ?? result;
            if (prop.arraySize != len) prop.arraySize = len;
            for (int i = 0; i < len; i++)
            {
                SerializedProperty el = prop.GetArrayElementAtIndex(i);
                T existing = el.objectReferenceValue as T;
                if (existing != null)
                {
                    result[i] = existing;
                }
                else if (fallback != null && i < fallback.Length && fallback[i] != null)
                {
                    el.objectReferenceValue = fallback[i];
                    result[i] = fallback[i];
                }
            }
            return result;
        }

        private static Transform ResolveDirectionSWRoot(Transform dirControllerRoot, SerializedObject targetUIControllerSO, string defaultPath)
        {
            if (targetUIControllerSO != null)
            {
                SerializedProperty sws = targetUIControllerSO.FindProperty("_directionSWs");
                if (sws != null && sws.isArray)
                {
                    for (int i = 0; i < sws.arraySize; i++)
                    {
                        Button btn = sws.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                        if (btn != null && btn.transform.parent != null && btn.transform.parent.parent != null)
                        {
                            return btn.transform.parent.parent;
                        }
                    }
                }
            }
            return dirControllerRoot != null ? dirControllerRoot.Find(defaultPath) : null;
        }

        private static void AssignIfNull(SerializedObject so, string propName, UnityEngine.Object targetObj)
        {
            if (so == null || targetObj == null) return;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = targetObj;
            }
        }

        internal static void SetupMainUIPlaybackControls(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiController == null || uiSO == null || uiUdon == null) return;
            Transform playlistMenu = root.Find("UI/Canvas/Panel/Playlist Menu");
            Transform controlsTrans = playlistMenu != null ? playlistMenu.Find("PlaybackControls") : null;

            uiSO.Update();
            Text stateText = ResolveRef(uiSO, "_playbackStateText", FindComponent<Text>(controlsTrans, "StateText"));
            Button playBtn = ResolveRef(uiSO, "_playButton", FindComponent<Button>(controlsTrans, "PlayButton"));
            Text playTxt = ResolveRef(uiSO, "_playButtonText", playBtn != null ? playBtn.GetComponentInChildren<Text>(true) : null);
            Button stopBtn = ResolveRef(uiSO, "_stopButton", FindComponent<Button>(controlsTrans, "StopButton"));
            Text stopTxt = ResolveRef(uiSO, "_stopButtonText", stopBtn != null ? stopBtn.GetComponentInChildren<Text>(true) : null);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            ConfigureButtonForUdon(playBtn, uiUdon, "OnPlayButtonClicked");
            ConfigureButtonForUdon(stopBtn, uiUdon, "OnStopButtonClicked");
        }

        internal static void SetupOptionalUrlOverrideUI(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiController == null || uiSO == null || uiUdon == null) return;
            Transform playlistMenu = root.Find("UI/Canvas/Panel/Playlist Menu");
            Transform barTrans = playlistMenu != null ? playlistMenu.Find("UrlOverrideBar") : null;

            uiSO.Update();
            Button toggleBtn = ResolveRef(uiSO, "_urlOverrideToggleButton", FindComponent<Button>(playlistMenu, "PlaybackControls/UrlOverrideToggleButton"));
            GameObject barPanel = ResolveRef(uiSO, "_urlOverridePanel", barTrans != null ? barTrans.gameObject : null);
            Transform resolvedBarTrans = barPanel != null ? barPanel.transform : barTrans;
            Button prevBtn = ResolveRef(uiSO, "_urlOverridePrevButton", resolvedBarTrans != null ? (FindComponent<Button>(resolvedBarTrans, "HeaderRow/PrevTargetButton") ?? FindComponent<Button>(resolvedBarTrans, "PrevTargetButton")) : null);
            Button nextBtn = ResolveRef(uiSO, "_urlOverrideNextButton", resolvedBarTrans != null ? (FindComponent<Button>(resolvedBarTrans, "HeaderRow/NextTargetButton") ?? FindComponent<Button>(resolvedBarTrans, "NextTargetButton")) : null);
            Text targetTxt = ResolveRef(uiSO, "_urlOverrideTargetText", resolvedBarTrans != null ? (FindComponent<Text>(resolvedBarTrans, "HeaderRow/TargetLabel") ?? FindComponent<Text>(resolvedBarTrans, "TargetLabel")) : null);
            VRCUrlInputField urlInput = ResolveRef(uiSO, "_urlOverrideInputField", resolvedBarTrans != null ? (FindComponent<VRCUrlInputField>(resolvedBarTrans, "InputRow/UrlInputField") ?? FindComponent<VRCUrlInputField>(resolvedBarTrans, "UrlInputField")) : null);
            Button resetBtn = ResolveRef(uiSO, "_urlOverrideResetButton", resolvedBarTrans != null ? (FindComponent<Button>(resolvedBarTrans, "InputRow/ResetUrlButton") ?? FindComponent<Button>(resolvedBarTrans, "ResetUrlButton")) : null);
            Button closeBtn = ResolveRef(uiSO, "_urlOverrideCloseButton", resolvedBarTrans != null ? (FindComponent<Button>(resolvedBarTrans, "HeaderRow/CloseUrlButton") ?? FindComponent<Button>(resolvedBarTrans, "CloseUrlButton")) : null);
            ResolveRef(uiSO, "_urlOverrideStatusBadgeText", resolvedBarTrans != null ? FindComponent<Text>(resolvedBarTrans, "HeaderRow/StatusBadge/Text") : null);
            ResolveRef(uiSO, "_urlOverrideStatusBadgeBg", resolvedBarTrans != null ? FindComponent<Image>(resolvedBarTrans, "HeaderRow/StatusBadge") : null);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            ConfigureButtonForUdon(toggleBtn, uiUdon, "OnUrlOverrideToggleClicked");
            ConfigureButtonForUdon(prevBtn, uiUdon, "OnUrlOverridePrevTargetClicked");
            ConfigureButtonForUdon(nextBtn, uiUdon, "OnUrlOverrideNextTargetClicked");
            ConfigureButtonForUdon(resetBtn, uiUdon, "OnUrlOverrideResetClicked");
            ConfigureButtonForUdon(closeBtn, uiUdon, "OnUrlOverrideCloseClicked");
            ConfigureUrlInputForUdon(urlInput, uiUdon, "OnUrlOverrideInputEndEdit");
        }

        private static void ConfigureUrlInputForUdon(VRCUrlInputField urlInput, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (urlInput == null || targetUdon == null) return;
            SerializedObject inputSO = new SerializedObject(urlInput);
            inputSO.Update();
            EnsurePersistentSendCustomEvent(inputSO, "m_OnEndEdit.m_PersistentCalls.m_Calls", targetUdon, eventName);
            inputSO.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetupBeaconAssignmentUI(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiController == null || uiSO == null || uiUdon == null) return;
            Transform delayCalcRoot = root.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation");
            Transform secTrans = delayCalcRoot != null ? delayCalcRoot.Find("BeaconAssignmentSection") : null;

            Button[] slotBtns = new Button[3];
            Text[] slotValueTexts = new Text[3];
            Image[] slotBgImages = new Image[3];
            Button[] clearBtns = new Button[3];

            for (int s = 0; s < 3; s++)
            {
                Transform cardTrans = secTrans != null ? FindDescendantByName(secTrans, $"SlotCard_{s}") : null;
                if (cardTrans == null) continue;

                slotBgImages[s] = cardTrans.GetComponent<Image>();
                slotBtns[s] = cardTrans.GetComponent<Button>();
                slotValueTexts[s] = FindComponent<Text>(cardTrans, "SlotValue");
                clearBtns[s] = FindComponent<Button>(cardTrans, "ClearButton");
            }

            Transform actTrans = secTrans != null ? (secTrans.Find("ActionRow") ?? FindDescendantByName(secTrans, "ActionRow")) : null;
            Text hdrTxt = actTrans != null ? FindComponent<Text>(actTrans, "PickerHeader") : null;
            Button selfBtn = actTrans != null ? FindComponent<Button>(actTrans, "AssignSelfBtn") : null;
            Button resetBtn = actTrans != null ? FindComponent<Button>(actTrans, "ResetAllBtn") : null;
            Button refreshBtn = actTrans != null ? FindComponent<Button>(actTrans, "RefreshBtn") : null;

            Button[] playerBtns = new Button[8];
            Text[] playerBtnTexts = new Text[8];
            for (int r = 0; r < 8; r++)
            {
                Transform rowTrans = secTrans != null ? FindDescendantByName(secTrans, $"PlayerRow_{r}") : null;
                if (rowTrans == null) continue;
                Button rowBtn = rowTrans.GetComponent<Button>();
                playerBtns[r] = rowBtn;
                playerBtnTexts[r] = rowBtn != null ? rowBtn.GetComponentInChildren<Text>(true) : null;
            }

            Transform pageRowTrans = secTrans != null ? (secTrans.Find("PaginationRow") ?? FindDescendantByName(secTrans, "PaginationRow")) : null;
            Button prevBtn = pageRowTrans != null ? FindComponent<Button>(pageRowTrans, "PrevPageBtn") : null;
            Text pageTxt = pageRowTrans != null ? FindComponent<Text>(pageRowTrans, "PageText") : null;
            Button nextBtn = pageRowTrans != null ? FindComponent<Button>(pageRowTrans, "NextPageBtn") : null;

            uiSO.Update();
            slotBtns = ResolveObjectArray(uiSO.FindProperty("_beaconSlotButtons"), slotBtns);
            ResolveObjectArray(uiSO.FindProperty("_beaconSlotValueTexts"), slotValueTexts);
            ResolveObjectArray(uiSO.FindProperty("_beaconSlotBgImages"), slotBgImages);
            clearBtns = ResolveObjectArray(uiSO.FindProperty("_beaconClearButtons"), clearBtns);
            ResolveRef(uiSO, "_beaconPickerHeaderText", hdrTxt);
            ResolveRef(uiSO, "_beaconPageText", pageTxt);
            selfBtn = ResolveRef(uiSO, "_beaconAssignSelfButton", selfBtn);
            resetBtn = ResolveRef(uiSO, "_beaconResetAllButton", resetBtn);
            refreshBtn = ResolveRef(uiSO, "_beaconRefreshButton", refreshBtn);
            prevBtn = ResolveRef(uiSO, "_beaconPrevPageButton", prevBtn);
            nextBtn = ResolveRef(uiSO, "_beaconNextPageButton", nextBtn);
            playerBtns = ResolveObjectArray(uiSO.FindProperty("_beaconPlayerButtons"), playerBtns);
            ResolveObjectArray(uiSO.FindProperty("_beaconPlayerButtonTexts"), playerBtnTexts);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            for (int s = 0; s < 3; s++)
            {
                ConfigureButtonForUdon(slotBtns[s], uiUdon, $"OnSelectBeaconSlot{s}");
                ConfigureButtonForUdon(clearBtns[s], uiUdon, $"OnClearBeaconSlot{s}");
            }
            ConfigureButtonForUdon(selfBtn, uiUdon, "OnBeaconAssignSelfClicked");
            ConfigureButtonForUdon(resetBtn, uiUdon, "OnBeaconResetAllClicked");
            ConfigureButtonForUdon(refreshBtn, uiUdon, "OnBeaconRefreshClicked");
            for (int r = 0; r < playerBtns.Length; r++)
            {
                ConfigureDirectionSWTemplateButton(playerBtns[r], uiUdon, "OnBeaconPlayerButtonClicked");
            }
            ConfigureButtonForUdon(prevBtn, uiUdon, "OnBeaconPrevPageClicked");
            ConfigureButtonForUdon(nextBtn, uiUdon, "OnBeaconNextPageClicked");

            // Delay Calculation タブ / Settings Menu 切替時にレイアウト再計算とリスト更新を走らせる
            Transform settingTabs = root.Find("UI/Canvas/Panel/Settings Menu/Setting Tabs");
            if (settingTabs != null)
            {
                Toggle delayTabToggle = FindToggleTargetingObject(settingTabs, delayCalcRoot != null ? delayCalcRoot.gameObject : null)
                    ?? GetChildComponent<Toggle>(settingTabs, 2);
                if (delayTabToggle != null)
                {
                    SerializedObject tabSO = new SerializedObject(delayTabToggle);
                    tabSO.Update();
                    EnsurePersistentSendCustomEvent(tabSO, "onValueChanged.m_PersistentCalls.m_Calls", uiUdon, "OnDelayCalculationTabChanged");
                    tabSO.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Transform windowSwitch = root.Find("UI/Canvas/Panel/Window Switch");
            Transform settingsMenuTrans = root.Find("UI/Canvas/Panel/Settings Menu");
            if (windowSwitch != null && settingsMenuTrans != null)
            {
                Toggle settingsSwitchToggle = FindToggleTargetingObject(windowSwitch, settingsMenuTrans.gameObject);
                if (settingsSwitchToggle != null)
                {
                    SerializedObject swSO = new SerializedObject(settingsSwitchToggle);
                    swSO.Update();
                    EnsurePersistentSendCustomEvent(swSO, "onValueChanged.m_PersistentCalls.m_Calls", uiUdon, "OnDelayCalculationTabChanged");
                    swSO.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == targetName) return child;
                Transform found = FindDescendantByName(child, targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Toggle FindToggleTargetingObject(Transform parent, GameObject targetObj)
        {
            if (parent == null || targetObj == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Toggle toggle = parent.GetChild(i).GetComponent<Toggle>();
                if (toggle == null) continue;
                int count = toggle.onValueChanged.GetPersistentEventCount();
                for (int c = 0; c < count; c++)
                {
                    if (toggle.onValueChanged.GetPersistentTarget(c) == targetObj)
                    {
                        return toggle;
                    }
                }
            }
            return null;
        }

        private static void AssignObjectArray(SerializedProperty prop, UnityEngine.Object[] objs)
        {
            if (prop == null || !prop.isArray || objs == null) return;
            prop.arraySize = objs.Length;
            for (int i = 0; i < objs.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = objs[i];
            }
        }

        private static T FindComponent<T>(Transform root, string relativePath) where T : Component
        {
            if (root == null) return null;
            Transform t = root.Find(relativePath);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static GameObject FindGameObject(Transform root, string relativePath)
        {
            if (root == null) return null;
            Transform t = root.Find(relativePath);
            return t != null ? t.gameObject : null;
        }

        private static T GetChildComponent<T>(Transform parent, int childIndex) where T : Component
        {
            if (parent == null || childIndex < 0 || childIndex >= parent.childCount) return null;
            return parent.GetChild(childIndex).GetComponent<T>();
        }

        private static void ConfigureToggleForUdon(Toggle toggle, VRC.Udon.UdonBehaviour targetUdon, string eventName, bool clearGroup = false, bool? interactable = null)
        {
            if (toggle == null || targetUdon == null) return;

            SerializedObject toggleSO = new SerializedObject(toggle);
            toggleSO.Update();

            SerializedProperty groupProp = toggleSO.FindProperty("m_Group");
            if (clearGroup)
            {
                if (groupProp != null && groupProp.objectReferenceValue != null)
                {
                    groupProp.objectReferenceValue = null;
                }
            }
            else if (groupProp != null)
            {
                ToggleGroup tg = groupProp.objectReferenceValue as ToggleGroup;
                if (tg != null)
                {
                    SerializedObject tgSO = new SerializedObject(tg);
                    tgSO.Update();
                    SerializedProperty allowOffProp = tgSO.FindProperty("m_AllowSwitchOff");
                    if (allowOffProp != null && allowOffProp.boolValue)
                    {
                        allowOffProp.boolValue = false;
                        tgSO.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            if (interactable.HasValue)
            {
                SerializedProperty interactableProp = toggleSO.FindProperty("m_Interactable");
                if (interactableProp != null) interactableProp.boolValue = interactable.Value;
            }

            SerializedProperty targetGraphicProp = toggleSO.FindProperty("m_TargetGraphic");
            if (targetGraphicProp != null && targetGraphicProp.objectReferenceValue == null)
            {
                Transform slideBg = toggle.transform.Find("Toggle");
                if (slideBg != null)
                {
                    Graphic g = slideBg.GetComponent<Graphic>();
                    if (g != null) targetGraphicProp.objectReferenceValue = g;
                }
            }

            EnsurePersistentSendCustomEvent(toggleSO, "onValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            toggleSO.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsurePersistentSendCustomEvent(SerializedObject so, string callsPath, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (so == null || targetUdon == null || string.IsNullOrEmpty(eventName)) return;
            SerializedProperty callsProp = so.FindProperty(callsPath);
            if (callsProp == null || !callsProp.isArray) return;

            for (int i = 0; i < callsProp.arraySize; i++)
            {
                SerializedProperty call = callsProp.GetArrayElementAtIndex(i);
                SerializedProperty methodProp = call.FindPropertyRelative("m_MethodName");
                SerializedProperty strArgProp = call.FindPropertyRelative("m_Arguments.m_StringArgument");
                if (methodProp != null && methodProp.stringValue == "SendCustomEvent" &&
                    strArgProp != null && strArgProp.stringValue == eventName)
                {
                    SerializedProperty targetProp = call.FindPropertyRelative("m_Target");
                    if (targetProp != null && targetProp.objectReferenceValue != targetUdon)
                    {
                        targetProp.objectReferenceValue = targetUdon;
                    }
                    return;
                }
            }

            int newIdx = callsProp.arraySize;
            callsProp.InsertArrayElementAtIndex(newIdx);
            SerializedProperty newCall = callsProp.GetArrayElementAtIndex(newIdx);
            newCall.FindPropertyRelative("m_Target").objectReferenceValue = targetUdon;
            newCall.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(VRC.Udon.UdonBehaviour).AssemblyQualifiedName;
            newCall.FindPropertyRelative("m_MethodName").stringValue = "SendCustomEvent";
            newCall.FindPropertyRelative("m_Mode").intValue = 5; // PersistentListenerMode.String
            newCall.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
            newCall.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
            newCall.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
            newCall.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
            newCall.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = eventName;
            newCall.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
            newCall.FindPropertyRelative("m_CallState").intValue = 2; // UnityEventCallState.RuntimeOnly
        }

        private static void ConfigureButtonForUdon(Button button, VRC.Udon.UdonBehaviour targetUdon, string eventName, bool? interactable = null)
        {
            if (button == null || targetUdon == null) return;

            SerializedObject btnSO = new SerializedObject(button);
            btnSO.Update();

            if (interactable.HasValue)
            {
                SerializedProperty interactableProp = btnSO.FindProperty("m_Interactable");
                if (interactableProp != null) interactableProp.boolValue = interactable.Value;
            }

            EnsurePersistentSendCustomEvent(btnSO, "m_OnClick.m_PersistentCalls.m_Calls", targetUdon, eventName);
            btnSO.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureDirectionSWTemplateButton(Button baseBtn, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (baseBtn == null || targetUdon == null) return;

            SerializedObject baseBtnSO = new SerializedObject(baseBtn);
            baseBtnSO.Update();

            SerializedProperty callsProp = baseBtnSO.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (callsProp != null && callsProp.isArray)
            {
                callsProp.ClearArray();

                // Call 0: baseBtn.enabled = false (FindSender識別用)
                callsProp.InsertArrayElementAtIndex(0);
                SerializedProperty call0 = callsProp.GetArrayElementAtIndex(0);
                call0.FindPropertyRelative("m_Target").objectReferenceValue = baseBtn;
                call0.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(Behaviour).AssemblyQualifiedName;
                call0.FindPropertyRelative("m_MethodName").stringValue = "set_enabled";
                call0.FindPropertyRelative("m_Mode").intValue = 6; // PersistentListenerMode.Bool
                call0.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call0.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call0.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call0.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call0.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = "";
                call0.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
                call0.FindPropertyRelative("m_CallState").intValue = 2;

                // Call 1: targetUdon.SendCustomEvent(eventName)
                callsProp.InsertArrayElementAtIndex(1);
                SerializedProperty call1 = callsProp.GetArrayElementAtIndex(1);
                call1.FindPropertyRelative("m_Target").objectReferenceValue = targetUdon;
                call1.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(VRC.Udon.UdonBehaviour).AssemblyQualifiedName;
                call1.FindPropertyRelative("m_MethodName").stringValue = "SendCustomEvent";
                call1.FindPropertyRelative("m_Mode").intValue = 5; // PersistentListenerMode.String
                call1.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call1.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call1.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call1.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call1.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = eventName;
                call1.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
                call1.FindPropertyRelative("m_CallState").intValue = 2;

                // Call 2: baseBtn.enabled = true
                callsProp.InsertArrayElementAtIndex(2);
                SerializedProperty call2 = callsProp.GetArrayElementAtIndex(2);
                call2.FindPropertyRelative("m_Target").objectReferenceValue = baseBtn;
                call2.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(Behaviour).AssemblyQualifiedName;
                call2.FindPropertyRelative("m_MethodName").stringValue = "set_enabled";
                call2.FindPropertyRelative("m_Mode").intValue = 6; // PersistentListenerMode.Bool
                call2.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call2.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call2.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call2.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call2.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = "";
                call2.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = true;
                call2.FindPropertyRelative("m_CallState").intValue = 2;
            }

            baseBtnSO.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static bool EnsurePerformerProgramAssetsReady()
        {
            bool allReady = true;
            allReady &= EnsureSingleProgramAssetReady(typeof(SSSPerformerUIController), "SSSPerformerUIController");
            allReady &= EnsureSingleProgramAssetReady(typeof(SSSPerformerTrigger), "SSSPerformerTrigger");
            allReady &= EnsureSingleProgramAssetReady(typeof(SSSPerformerProximityChecker), "SSSPerformerProximityChecker");
            allReady &= EnsureSingleProgramAssetReady(typeof(SSSManualSortItem), "SSSManualSortItem");
            allReady &= EnsureSingleProgramAssetReady(typeof(SSSRuntimeManualSorter), "SSSRuntimeManualSorter");
            return allReady;
        }

        private static void ConfigureSliderForUdon(Slider slider, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (slider == null || targetUdon == null) return;
            SerializedObject sliderSO = new SerializedObject(slider);
            sliderSO.Update();
            EnsurePersistentSendCustomEvent(sliderSO, "m_OnValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            sliderSO.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureScrollbarForUdon(Scrollbar scrollbar, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (scrollbar == null || targetUdon == null) return;
            SerializedObject sbSO = new SerializedObject(scrollbar);
            sbSO.Update();
            EnsurePersistentSendCustomEvent(sbSO, "m_OnValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            sbSO.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureEventTriggerForUdon(EventTrigger trigger, EventTriggerType triggerType, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (trigger == null || targetUdon == null || string.IsNullOrEmpty(eventName)) return;

            SerializedObject trigSO = new SerializedObject(trigger);
            trigSO.Update();

            SerializedProperty delegatesProp = trigSO.FindProperty("m_Delegates");
            if (delegatesProp == null || !delegatesProp.isArray) return;

            int entryIdx = -1;
            for (int i = 0; i < delegatesProp.arraySize; i++)
            {
                SerializedProperty entry = delegatesProp.GetArrayElementAtIndex(i);
                SerializedProperty idProp = entry.FindPropertyRelative("eventID");
                if (idProp != null && idProp.intValue == (int)triggerType)
                {
                    entryIdx = i;
                    break;
                }
            }

            if (entryIdx < 0)
            {
                entryIdx = delegatesProp.arraySize;
                delegatesProp.InsertArrayElementAtIndex(entryIdx);
                SerializedProperty newEntry = delegatesProp.GetArrayElementAtIndex(entryIdx);
                newEntry.FindPropertyRelative("eventID").intValue = (int)triggerType;
                SerializedProperty calls = newEntry.FindPropertyRelative("callback.m_PersistentCalls.m_Calls");
                if (calls != null && calls.isArray)
                {
                    calls.ClearArray();
                }
            }

            EnsurePersistentSendCustomEvent(
                trigSO,
                $"m_Delegates.Array.data[{entryIdx}].callback.m_PersistentCalls.m_Calls",
                targetUdon,
                eventName
            );
            trigSO.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetupRuntimeManualSorter(
            DirectionController dirController,
            SSSCore sssCore,
            SSSUIController uiController,
            SerializedObject uiControllerSO,
            List<DirectionObject> directionList)
        {
            if (dirController == null || sssCore == null || uiController == null || directionList == null) return;
            if (EditorUtility.IsPersistent(dirController.gameObject)) return;
            if (!EnsureSingleProgramAssetReady(typeof(SSSRuntimeManualSorter), "SSSRuntimeManualSorter") ||
                !EnsureSingleProgramAssetReady(typeof(SSSManualSortItem), "SSSManualSortItem"))
            {
                return;
            }

            SSSRuntimeManualSorter sorter = uiControllerSO != null
                ? uiControllerSO.FindProperty("_runtimeManualSorter")?.objectReferenceValue as SSSRuntimeManualSorter
                : null;
            if (sorter == null)
            {
                sorter = dirController.GetComponentInChildren<SSSRuntimeManualSorter>(true);
            }
            if (sorter == null)
            {
                Transform directionSortRoot = dirController.transform.Find("UI/Canvas/Panel/Settings Menu/Direction Sort");
                Transform drawerTrans = directionSortRoot != null ? directionSortRoot.Find("ManualSortDrawer") : null;
                if (drawerTrans != null)
                {
                    sorter = drawerTrans.GetComponent<SSSRuntimeManualSorter>();
                    if (sorter == null && !IsBuildTime)
                    {
                        sorter = drawerTrans.gameObject.AddUdonSharpComponent<SSSRuntimeManualSorter>();
                        VRC.Udon.UdonBehaviour sorterBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(sorter);
                        if (sorterBacking != null) sorterBacking.SyncMethod = Networking.SyncType.None;
                    }
                }
            }
            if (sorter == null) return;
            GameObject drawerGO = sorter.gameObject;

            SerializedObject sorterSO = new SerializedObject(sorter);
            sorterSO.Update();

            Transform scrollTrans = drawerGO.transform.Find("SortScrollView");
            Transform vpTrans = scrollTrans != null ? scrollTrans.Find("Viewport") : null;
            Transform contentTrans = vpTrans != null ? vpTrans.Find("Content") : null;
            Transform phTrans = contentTrans != null ? contentTrans.Find("PlaceholderBar") : null;
            Transform overlayTrans = scrollTrans != null ? scrollTrans.Find("DragInputOverlaySlider") : null;
            Transform sbTrans = scrollTrans != null ? scrollTrans.Find("VerticalScrollbar") : null;

            RectTransform vpRect = ResolveRef(sorterSO, "_sortViewportRect", vpTrans != null ? vpTrans.GetComponent<RectTransform>() : null);
            RectTransform contentRect = ResolveRef(sorterSO, "_sortContentRect", contentTrans != null ? contentTrans.GetComponent<RectTransform>() : null);
            RectTransform phRect = ResolveRef(sorterSO, "_placeholderBarRect", phTrans != null ? phTrans.GetComponent<RectTransform>() : null);
            Slider overlaySlider = ResolveRef(sorterSO, "_dragOverlaySlider", overlayTrans != null ? overlayTrans.GetComponent<Slider>() : null);
            Scrollbar verticalScrollbar = ResolveRef(sorterSO, "_verticalScrollbar", sbTrans != null ? sbTrans.GetComponent<Scrollbar>() : null);
            EventTrigger overlayTrigger = overlaySlider != null ? overlaySlider.GetComponent<EventTrigger>() : null;

            if (contentRect == null)
            {
                sorterSO.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("[Stage Sync System] 'ManualSortDrawer/SortScrollView/Viewport/Content' が見つかりません。", drawerGO);
                return;
            }
            contentTrans = contentRect.transform;
            if (phRect != null) phTrans = phRect.transform;

            const float itemHeight = 68f;
            const float itemSpacing = 8f;
            const float stride = itemHeight + itemSpacing;
            int count = directionList.Count;
            if (contentRect != null)
            {
                float totalContentHeight = count > 0 ? (count * itemHeight) + (Mathf.Max(0, count - 1) * itemSpacing) : 0f;
                contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, totalContentHeight);
            }

            // 既存の SortItem_* を再利用し、レイアウト・スタイルは上書きせずテキストと結線のみ更新する
            List<GameObject> existingSortItems = new List<GameObject>();
            for (int i = 0; i < contentTrans.childCount; i++)
            {
                Transform child = contentTrans.GetChild(i);
                if (phTrans == null || child != phTrans)
                {
                    existingSortItems.Add(child.gameObject);
                }
            }
            if (!IsBuildTime)
            {
                for (int i = existingSortItems.Count - 1; i >= count; i--)
                {
                    if (!PrefabUtility.IsPartOfPrefabInstance(existingSortItems[i]))
                    {
                        DestroyImmediate(existingSortItems[i]);
                    }
                    else
                    {
                        existingSortItems[i].SetActive(false);
                    }
                    existingSortItems.RemoveAt(i);
                }
            }

            if (existingSortItems.Count == 0 && count > 0 && !IsBuildTime)
            {
                GameObject defaultTemplate = CreateDefaultSortItemTemplate(contentTrans, itemHeight);
                if (defaultTemplate != null)
                {
                    existingSortItems.Add(defaultTemplate);
                }
            }

            List<SSSManualSortItem> generatedItems = new List<SSSManualSortItem>(count);
            for (int i = 0; i < count; i++)
            {
                DirectionObject dirObj = directionList[i];
                string dirTitle = dirObj != null ? dirObj.directionName : $"Direction {i + 1}";

                GameObject itemGO = null;
                if (i < existingSortItems.Count && existingSortItems[i] != null)
                {
                    itemGO = existingSortItems[i];
                }
                else if (!IsBuildTime && existingSortItems.Count > 0 && existingSortItems[0] != null)
                {
                    itemGO = Instantiate(existingSortItems[0], contentTrans, false);
                    itemGO.name = $"SortItem_{i}";
                }
                if (itemGO == null) continue;

                itemGO.SetActive(true);
                RectTransform itemRect = itemGO.GetComponent<RectTransform>();
                if (itemRect != null)
                {
                    itemRect.anchoredPosition = new Vector2(itemRect.anchoredPosition.x, -i * stride);
                }

                SSSManualSortItem sortItem = itemGO.GetComponent<SSSManualSortItem>();
                if (sortItem == null)
                {
                    if (IsBuildTime) continue;
                    sortItem = itemGO.AddUdonSharpComponent<SSSManualSortItem>();
                }
                VRC.Udon.UdonBehaviour itemUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(sortItem);
                if (itemUdon != null) itemUdon.SyncMethod = Networking.SyncType.None;

                SerializedObject itemSO = new SerializedObject(sortItem);
                itemSO.Update();
                itemSO.FindProperty("_sorter").objectReferenceValue = sorter;
                itemSO.FindProperty("_objectIndex").intValue = i;
                ResolveRef(itemSO, "_rectTransform", itemRect);
                ResolveRef(itemSO, "_bgImage", itemGO.GetComponent<Image>());
                string rankText = (i + 1) < 10 ? $"0{i + 1}" : (i + 1).ToString();
                Text orderNumText = ResolveRef(itemSO, "_orderNumberText", FindComponent<Text>(itemGO.transform, "OrderNumberText"));
                if (orderNumText != null) orderNumText.text = rankText;
                Text titleText = ResolveRef(itemSO, "_directionTitleText", FindComponent<Text>(itemGO.transform, "DirectionTitleText"));
                if (titleText != null) titleText.text = dirTitle;
                Button upBtn = ResolveRef(itemSO, "_moveUpButton", FindComponent<Button>(itemGO.transform, "MoveUpButton"));
                Button downBtn = ResolveRef(itemSO, "_moveDownButton", FindComponent<Button>(itemGO.transform, "MoveDownButton"));
                ResolveRef(itemSO, "_dragHandleImage", FindComponent<Image>(itemGO.transform, "DragHandleIcon"));
                itemSO.ApplyModifiedPropertiesWithoutUndo();

                if (itemUdon != null)
                {
                    ConfigureButtonForUdon(upBtn, itemUdon, "OnMoveUpClicked", interactable: i > 0);
                    ConfigureButtonForUdon(downBtn, itemUdon, "OnMoveDownClicked", interactable: i < count - 1);
                }

                UdonSharpEditorUtility.CopyProxyToUdon(sortItem);
                generatedItems.Add(sortItem);
            }

            sorterSO.FindProperty("_sssCore").objectReferenceValue = sssCore;
            sorterSO.FindProperty("_uiController").objectReferenceValue = uiController;
            AssignIfNull(sorterSO, "_sortViewportRect", vpRect);
            AssignIfNull(sorterSO, "_sortContentRect", contentRect);
            AssignIfNull(sorterSO, "_placeholderBarRect", phRect);
            AssignIfNull(sorterSO, "_dragOverlaySlider", overlaySlider);
            AssignIfNull(sorterSO, "_verticalScrollbar", verticalScrollbar);

            SerializedProperty itemsProp = sorterSO.FindProperty("_itemsByObjectIndex");
            if (itemsProp != null)
            {
                itemsProp.arraySize = generatedItems.Count;
                for (int i = 0; i < generatedItems.Count; i++)
                {
                    itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = generatedItems[i];
                }
            }
            sorterSO.ApplyModifiedPropertiesWithoutUndo();

            VRC.Udon.UdonBehaviour sorterUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(sorter);
            if (sorterUdon != null)
            {
                ConfigureSliderForUdon(overlaySlider, sorterUdon, "OnDragSliderValueChanged");
                ConfigureEventTriggerForUdon(overlayTrigger, EventTriggerType.PointerDown, sorterUdon, "OnDragSliderPointerDown");
                ConfigureEventTriggerForUdon(overlayTrigger, EventTriggerType.PointerUp, sorterUdon, "OnDragSliderPointerUp");
                ConfigureScrollbarForUdon(verticalScrollbar, sorterUdon, "OnVerticalScrollbarValueChanged");
            }

            UdonSharpEditorUtility.CopyProxyToUdon(sorter);

            // 初期表示状態は Manual トグルがONの場合のみ Active、それ以外は非表示
            Toggle manualToggle = uiControllerSO != null ? uiControllerSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle : null;
            bool isManualOn = manualToggle != null && manualToggle.isOn;
            drawerGO.SetActive(isManualOn);

            if (uiControllerSO != null)
            {
                uiControllerSO.Update();
                SerializedProperty sorterRefProp = uiControllerSO.FindProperty("_runtimeManualSorter");
                if (sorterRefProp != null) sorterRefProp.objectReferenceValue = sorter;
                uiControllerSO.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static bool EnsureSingleProgramAssetReady(Type scriptType, string scriptName)
        {
            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(scriptType);
            if (programAsset == null)
            {
                string[] guids = AssetDatabase.FindAssets($"{scriptName} t:MonoScript");
                MonoScript targetScript = null;
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (ms != null && ms.GetClass() == scriptType)
                    {
                        targetScript = ms;
                        break;
                    }
                }
                if (targetScript == null) return false;

                string scriptPath = AssetDatabase.GetAssetPath(targetScript);
                if (string.IsNullOrEmpty(scriptPath)) return false;

                string assetPath = Path.ChangeExtension(scriptPath, ".asset");
                programAsset = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath);
                if (programAsset == null)
                {
                    programAsset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                    programAsset.sourceCsScript = targetScript;
                    AssetDatabase.CreateAsset(programAsset, assetPath);
                    AssetDatabase.SaveAssets();
                    UdonSharpProgramAsset.CompileAllCsPrograms(true);
                    return false;
                }
            }

            // UdonSharpのコンパイルエラーが存在する場合は再コンパイルを繰り返し要求しない
            if (UdonSharpProgramAsset.AnyUdonSharpScriptHasError())
            {
                return false;
            }

            if (programAsset.ScriptVersion < UdonSharpProgramVersion.CurrentVersion ||
                programAsset.CompiledVersion < UdonSharpProgramVersion.CurrentVersion)
            {
                UdonSharpProgramAsset.CompileAllCsPrograms(true);
                return false;
            }

            return true;
        }

        internal static void SetupPerformerPortableUI(
            DirectionController dirController,
            SerializedObject dirControllerSO,
            SSSCore sssCore,
            SerializedObject sssCoreSO,
            SSSUIController uiController,
            SerializedObject uiControllerSO,
            out SSSPerformerUIController performerUI,
            out SerializedObject performerUISO)
        {
            performerUI = null;
            performerUISO = null;

            if (dirController == null || sssCore == null || EditorUtility.IsPersistent(dirController.gameObject)) return;
            if (!EnsurePerformerProgramAssetsReady()) return;

            Transform root = dirController.transform;
            Transform perfRootTrans = root.Find(_performerRootObjectName);
            if (perfRootTrans == null)
            {
                Debug.LogWarning("[Stage Sync System] 'Performer Portable UI' が見つかりません。Prefab内のUIを使用してください。", root);
                return;
            }
            GameObject perfRootGO = perfRootTrans.gameObject;

            Rigidbody parentRb = perfRootGO.GetComponent<Rigidbody>();
            BoxCollider parentCol = perfRootGO.GetComponent<BoxCollider>();
            VRCPickup parentPickup = perfRootGO.GetComponent<VRCPickup>();
            performerUI = perfRootGO.GetComponent<SSSPerformerUIController>();
            if (performerUI == null)
            {
                if (IsBuildTime) return;
                performerUI = perfRootGO.AddUdonSharpComponent<SSSPerformerUIController>();
                VRC.Udon.UdonBehaviour perfBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUI);
                if (perfBacking != null) perfBacking.SyncMethod = Networking.SyncType.None;
            }

            Transform proxTrans = perfRootGO.transform.Find("ProximityChecker");
            SphereCollider proxCol = proxTrans != null ? proxTrans.GetComponent<SphereCollider>() : null;
            SSSPerformerProximityChecker proxChecker = proxTrans != null ? proxTrans.GetComponent<SSSPerformerProximityChecker>() : null;
            if (proxChecker != null)
            {
                SerializedObject proxSO = new SerializedObject(proxChecker);
                proxSO.Update();
                AssignIfNull(proxSO, "_performerUIController", performerUI);
                AssignIfNull(proxSO, "_proximityCollider", proxCol);
                proxSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(proxChecker);
            }

            Transform pickupBarTrans = perfRootGO.transform.Find("Pickup Bar");
            GameObject pickupBarGO = pickupBarTrans != null ? pickupBarTrans.gameObject : null;

            Transform holsterTrans = perfRootGO.transform.Find("TriggerHolster");
            GameObject holsterGO = holsterTrans != null ? holsterTrans.gameObject : null;

            Transform trigTrans = perfRootGO.transform.Find("PerformerTrigger");
            GameObject trigGO = trigTrans != null ? trigTrans.gameObject : null;
            Rigidbody trigRb = trigGO != null ? trigGO.GetComponent<Rigidbody>() : null;
            SphereCollider trigCol = trigGO != null ? trigGO.GetComponent<SphereCollider>() : null;
            VRCPickup trigPickup = trigGO != null ? trigGO.GetComponent<VRCPickup>() : null;
            Transform trigMeshTrans = trigGO != null ? trigGO.transform.Find("TriggerMesh") : null;
            GameObject trigMeshGO = trigMeshTrans != null ? trigMeshTrans.gameObject : null;
            Renderer trigRenderer = trigMeshGO != null ? trigMeshGO.GetComponentInChildren<Renderer>(true) : null;
            SSSPerformerTrigger perfTrigger = trigGO != null ? trigGO.GetComponent<SSSPerformerTrigger>() : null;
            if (perfTrigger != null)
            {
                SerializedObject trigSO = new SerializedObject(perfTrigger);
                trigSO.Update();
                AssignIfNull(trigSO, "_performerUIController", performerUI);
                if (holsterTrans != null) AssignIfNull(trigSO, "_holsterTransform", holsterTrans);
                AssignIfNull(trigSO, "_triggerVisualObject", trigMeshGO);
                AssignIfNull(trigSO, "_triggerRenderer", trigRenderer);
                AssignIfNull(trigSO, "_pickup", trigPickup);
                AssignIfNull(trigSO, "_rigidbody", trigRb);
                AssignIfNull(trigSO, "_pickupCollider", trigCol);
                trigSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(perfTrigger);
            }

            FindPerformerCanvasHierarchy(
                perfRootGO.transform,
                out Canvas perfCanvas,
                out GameObject standbyPanelGO,
                out GameObject loadingPanelGO,
                out GameObject playingPanelGO,
                out Text nextCueText,
                out Toggle ignoreThresholdToggle,
                out Toggle ignorePerformerToggle,
                out Toggle posLockToggle,
                out GameObject posUnlockIcon,
                out GameObject posLockIcon,
                out Text loadingLoadedCountText,
                out Text loadingPerfStatusText,
                out GameObject loadingPerfReadyObj,
                out GameObject loadingPerfWarningObj,
                out Text loadingDelayStatusText,
                out Text loadingDirText,
                out Text loadingPctText,
                out Slider loadingBarSlider,
                out Text loadingProgText,
                out Button forceStartBtn,
                out Button cancelLoadBtn,
                out Text playingLoadedCountText,
                out Text playingPerfStatusText,
                out GameObject playingPerfReadyObj,
                out GameObject playingPerfWarningObj,
                out Text playingDelayStatusText,
                out Text playingDirText,
                out Text playingVideoTimeText,
                out Slider playingBarSlider,
                out Toggle unlockStopToggle,
                out Button emergencyStopBtn);

            performerUISO = new SerializedObject(performerUI);
            performerUISO.Update();

            performerUISO.FindProperty("_sssCore").objectReferenceValue = sssCore;
            performerUISO.FindProperty("_mainUIController").objectReferenceValue = uiController;
            AssignIfNull(performerUISO, "_performerTrigger", perfTrigger);
            AssignIfNull(performerUISO, "_proximityChecker", proxChecker);
            AssignIfNull(performerUISO, "_parentPickup", parentPickup);
            AssignIfNull(performerUISO, "_parentPickupCollider", parentCol);
            AssignIfNull(performerUISO, "_parentRigidbody", parentRb);
            AssignIfNull(performerUISO, "_targetCanvas", perfCanvas);
            AssignIfNull(performerUISO, "_standbyPanel", standbyPanelGO);
            AssignIfNull(performerUISO, "_loadingPanel", loadingPanelGO);
            AssignIfNull(performerUISO, "_playingPanel", playingPanelGO);

            AssignIfNull(performerUISO, "_positionLockToggle", posLockToggle);
            AssignIfNull(performerUISO, "_positionUnlockIcon", posUnlockIcon);
            AssignIfNull(performerUISO, "_positionLockIcon", posLockIcon);
            AssignIfNull(performerUISO, "_pickupBarObject", pickupBarGO);
            AssignIfNull(performerUISO, "_triggerHolsterObject", holsterGO);

            AssignIfNull(performerUISO, "_nextCueText", nextCueText);
            AssignIfNull(performerUISO, "_ignoreThresholdToggle", ignoreThresholdToggle);
            AssignIfNull(performerUISO, "_ignorePerformerErrorToggle", ignorePerformerToggle);

            AssignIfNull(performerUISO, "_loadingLoadedPlayerCountText", loadingLoadedCountText);
            AssignIfNull(performerUISO, "_loadingPerformerStatusText", loadingPerfStatusText);
            AssignIfNull(performerUISO, "_loadingPerformerReadyObject", loadingPerfReadyObj);
            AssignIfNull(performerUISO, "_loadingPerformerWarningObject", loadingPerfWarningObj);
            AssignIfNull(performerUISO, "_loadingDelayStatusText", loadingDelayStatusText);
            AssignIfNull(performerUISO, "_loadingDirectionText", loadingDirText);
            AssignIfNull(performerUISO, "_loadingPercentageText", loadingPctText);
            AssignIfNull(performerUISO, "_loadingProgressBar", loadingBarSlider);
            AssignIfNull(performerUISO, "_loadingProgressText", loadingProgText);
            AssignIfNull(performerUISO, "_forceStartNowButton", forceStartBtn);
            AssignIfNull(performerUISO, "_cancelLoadingButton", cancelLoadBtn);

            AssignIfNull(performerUISO, "_playingLoadedPlayerCountText", playingLoadedCountText);
            AssignIfNull(performerUISO, "_playingPerformerStatusText", playingPerfStatusText);
            AssignIfNull(performerUISO, "_playingPerformerReadyObject", playingPerfReadyObj);
            AssignIfNull(performerUISO, "_playingPerformerWarningObject", playingPerfWarningObj);
            AssignIfNull(performerUISO, "_playingDelayStatusText", playingDelayStatusText);
            AssignIfNull(performerUISO, "_playingDirectionText", playingDirText);
            AssignIfNull(performerUISO, "_playingVideoTimeText", playingVideoTimeText);
            AssignIfNull(performerUISO, "_playingProgressBar", playingBarSlider);
            AssignIfNull(performerUISO, "_unlockEmergencyStopToggle", unlockStopToggle);
            AssignIfNull(performerUISO, "_emergencyStopButton", emergencyStopBtn);

            performerUISO.ApplyModifiedPropertiesWithoutUndo();

            VRC.Udon.UdonBehaviour perfUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUI);
            if (perfUdon != null)
            {
                ConfigureToggleForUdon(performerUISO.FindProperty("_ignoreThresholdToggle")?.objectReferenceValue as Toggle, perfUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                ConfigureToggleForUdon(performerUISO.FindProperty("_ignorePerformerErrorToggle")?.objectReferenceValue as Toggle, perfUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                ConfigureToggleForUdon(performerUISO.FindProperty("_positionLockToggle")?.objectReferenceValue as Toggle, perfUdon, "OnPositionLockToggleChanged", clearGroup: true);

                ConfigureButtonForUdon(performerUISO.FindProperty("_forceStartNowButton")?.objectReferenceValue as Button, perfUdon, "OnForceStartNowClicked");
                ConfigureButtonForUdon(performerUISO.FindProperty("_cancelLoadingButton")?.objectReferenceValue as Button, perfUdon, "OnCancelLoadingClicked");

                ConfigureToggleForUdon(performerUISO.FindProperty("_unlockEmergencyStopToggle")?.objectReferenceValue as Toggle, perfUdon, "OnUnlockEmergencyStopToggleChanged", clearGroup: true);
                ConfigureButtonForUdon(performerUISO.FindProperty("_emergencyStopButton")?.objectReferenceValue as Button, perfUdon, "OnEmergencyStopClicked");
            }

            if (dirControllerSO != null)
            {
                dirControllerSO.Update();
                SerializedProperty dcPerfProp = dirControllerSO.FindProperty("_performerUIController");
                if (dcPerfProp != null) dcPerfProp.objectReferenceValue = performerUI;
                dirControllerSO.ApplyModifiedPropertiesWithoutUndo();
            }

            if (sssCoreSO != null)
            {
                sssCoreSO.Update();
                SerializedProperty corePerfProp = sssCoreSO.FindProperty("_performerUIController");
                if (corePerfProp != null) corePerfProp.objectReferenceValue = performerUI;
                sssCoreSO.ApplyModifiedPropertiesWithoutUndo();
            }

            if (uiControllerSO != null && uiController != null)
            {
                uiControllerSO.Update();
                SerializedProperty uiPerfProp = uiControllerSO.FindProperty("_performerUIController");
                if (uiPerfProp != null) uiPerfProp.objectReferenceValue = performerUI;
                uiControllerSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(uiController);
            }

            UdonSharpEditorUtility.CopyProxyToUdon(performerUI);
        }

        private static void FindPerformerCanvasHierarchy(
            Transform perfRoot,
            out Canvas canvas,
            out GameObject standbyPanel,
            out GameObject loadingPanel,
            out GameObject playingPanel,
            out Text nextCueText,
            out Toggle ignoreThresholdToggle,
            out Toggle ignorePerformerToggle,
            out Toggle posLockToggle,
            out GameObject posUnlockIcon,
            out GameObject posLockIcon,
            out Text loadingLoadedCountText,
            out Text loadingPerfStatusText,
            out GameObject loadingPerfReadyObj,
            out GameObject loadingPerfWarningObj,
            out Text loadingDelayStatusText,
            out Text loadingDirText,
            out Text loadingPctText,
            out Slider loadingBarSlider,
            out Text loadingProgText,
            out Button forceStartBtn,
            out Button cancelLoadBtn,
            out Text playingLoadedCountText,
            out Text playingPerfStatusText,
            out GameObject playingPerfReadyObj,
            out GameObject playingPerfWarningObj,
            out Text playingDelayStatusText,
            out Text playingDirText,
            out Text playingVideoTimeText,
            out Slider playingBarSlider,
            out Toggle unlockStopToggle,
            out Button emergencyStopBtn)
        {
            canvas = null;
            standbyPanel = null;
            loadingPanel = null;
            playingPanel = null;
            nextCueText = null;
            ignoreThresholdToggle = null;
            ignorePerformerToggle = null;
            posLockToggle = null;
            posUnlockIcon = null;
            posLockIcon = null;
            loadingLoadedCountText = null;
            loadingPerfStatusText = null;
            loadingPerfReadyObj = null;
            loadingPerfWarningObj = null;
            loadingDelayStatusText = null;
            loadingDirText = null;
            loadingPctText = null;
            loadingBarSlider = null;
            loadingProgText = null;
            forceStartBtn = null;
            cancelLoadBtn = null;
            playingLoadedCountText = null;
            playingPerfStatusText = null;
            playingPerfReadyObj = null;
            playingPerfWarningObj = null;
            playingDelayStatusText = null;
            playingDirText = null;
            playingVideoTimeText = null;
            playingBarSlider = null;
            unlockStopToggle = null;
            emergencyStopBtn = null;

            Transform canvasTrans = perfRoot.Find("Canvas");
            if (canvasTrans == null) return;
            canvas = canvasTrans.GetComponent<Canvas>();

            Transform panelRoot = canvasTrans.Find("Panel") ?? canvasTrans;

            posLockToggle = FindComponent<Toggle>(canvasTrans, "UI Lock Toggle") ?? FindComponent<Toggle>(canvasTrans, "Toggle");
            if (posLockToggle != null)
            {
                posUnlockIcon = FindGameObject(posLockToggle.transform, "Toggle/Button/Unlock");
                posLockIcon = FindGameObject(posLockToggle.transform, "Toggle/Button/Lock");
            }

            standbyPanel = FindGameObject(panelRoot, "StandbyPanel");
            if (standbyPanel != null)
            {
                nextCueText = FindComponent<Text>(standbyPanel.transform, "NextCueBanner/NextCueText");
                Transform bottomTrans = standbyPanel.transform.Find("BottomControls");
                ignorePerformerToggle = FindComponent<Toggle>(standbyPanel.transform, "BottomControls/IgnorePerformerErrorToggle");
                ignoreThresholdToggle = FindComponent<Toggle>(standbyPanel.transform, "BottomControls/IgnoreThresholdToggle");
                if (bottomTrans != null)
                {
                    if (ignorePerformerToggle == null && bottomTrans.childCount > 0) ignorePerformerToggle = bottomTrans.GetChild(0).GetComponent<Toggle>();
                    if (ignoreThresholdToggle == null && bottomTrans.childCount > 1) ignoreThresholdToggle = bottomTrans.GetChild(1).GetComponent<Toggle>();
                }
                if (posLockToggle == null)
                {
                    posLockToggle = FindComponent<Toggle>(standbyPanel.transform, "BottomControls/PositionLockToggle");
                }
            }

            loadingPanel = FindGameObject(panelRoot, "LoadingPanel");
            if (loadingPanel != null)
            {
                Transform lp = loadingPanel.transform;
                loadingLoadedCountText = FindComponent<Text>(lp, "Status/Loaded Player/Loaded Player num");
                loadingPerfStatusText = FindComponent<Text>(lp, "Status/Performer Status/Performer Status");
                loadingPerfReadyObj = FindGameObject(lp, "Status/Performer Status/Ready");
                loadingPerfWarningObj = FindGameObject(lp, "Status/Performer Status/Warning");
                loadingDelayStatusText = FindComponent<Text>(lp, "Status/Delay Status/Delay Status");
                loadingDirText = FindComponent<Text>(lp, "Loading Status/LoadingDirectionText") ?? FindComponent<Text>(lp, "LoadingDirectionText");
                loadingPctText = FindComponent<Text>(lp, "Loading Status/Percentage");
                loadingBarSlider = FindComponent<Slider>(lp, "Loading Bar");
                loadingProgText = FindComponent<Text>(lp, "LoadingProgressText");
                forceStartBtn = FindComponent<Button>(lp, "ForceStartNowButton");
                cancelLoadBtn = FindComponent<Button>(lp, "CancelLoadingButton");
            }

            playingPanel = FindGameObject(panelRoot, "PlayingPanel");
            if (playingPanel != null)
            {
                Transform pp = playingPanel.transform;
                playingLoadedCountText = FindComponent<Text>(pp, "Status/Loaded Player/Loaded Player num");
                playingPerfStatusText = FindComponent<Text>(pp, "Status/Performer Status/Performer Status");
                playingPerfReadyObj = FindGameObject(pp, "Status/Performer Status/Ready");
                playingPerfWarningObj = FindGameObject(pp, "Status/Performer Status/Warning");
                playingDelayStatusText = FindComponent<Text>(pp, "Status/Delay Status/Delay Status");
                playingDirText = FindComponent<Text>(pp, "Video Player Status/PlayingDirectionText") ?? FindComponent<Text>(pp, "PlayingDirectionText");
                playingVideoTimeText = FindComponent<Text>(pp, "Video Player Status/Video Time");
                playingBarSlider = FindComponent<Slider>(pp, "Loading Bar");
                unlockStopToggle = FindComponent<Toggle>(pp, "UnlockEmergencyStopToggle");
                emergencyStopBtn = FindComponent<Button>(pp, "EmergencyStopButton");
            }
        }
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

        internal static void DeleteDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName)
        {
            if (DirectorSWRoot == null || IsBuildTime) return;
            for (int i = DirectorSWRoot.childCount - 1; 0 <= i; i--)
            {
                Transform item = DirectorSWRoot.GetChild(i);
                if (item.name == directionSW_BaseName)
                    continue;
                if (!PrefabUtility.IsPartOfPrefabInstance(item.gameObject))
                {
                    DestroyImmediate(item.gameObject);
                }
                else
                {
                    item.gameObject.SetActive(false);
                }
            }
        }

        internal static List<GameObject> GenerateDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName, List<DirectionObject> directionList)
        {
            return SyncDirectionSW(DirectorSWRoot, directionSW_BaseName, directionList);
        }

        private static GameObject CreateDefaultSortItemTemplate(Transform contentTrans, float itemHeight)
        {
            if (contentTrans == null) return null;
            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            GameObject root = new GameObject("SortItem_0", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(contentTrans, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, itemHeight);
            root.GetComponent<Image>().color = new Color(0.16f, 0.18f, 0.23f, 0.95f);

            GameObject handleGO = new GameObject("DragHandleIcon", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(root.transform, false);
            RectTransform hRt = handleGO.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0.5f);
            hRt.anchorMax = new Vector2(0f, 0.5f);
            hRt.anchoredPosition = new Vector2(22f, 0f);
            hRt.sizeDelta = new Vector2(20f, 20f);
            handleGO.GetComponent<Image>().color = new Color(0.6f, 0.65f, 0.72f, 0.8f);

            GameObject numGO = new GameObject("OrderNumberText", typeof(RectTransform), typeof(Text));
            numGO.transform.SetParent(root.transform, false);
            RectTransform nRt = numGO.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0f, 0f);
            nRt.anchorMax = new Vector2(0f, 1f);
            nRt.anchoredPosition = new Vector2(62f, 0f);
            nRt.sizeDelta = new Vector2(44f, 0f);
            Text nTxt = numGO.GetComponent<Text>();
            nTxt.font = defaultFont;
            nTxt.fontSize = 18;
            nTxt.alignment = TextAnchor.MiddleCenter;
            nTxt.color = new Color(0.75f, 0.82f, 0.95f, 1f);
            nTxt.text = "01";

            GameObject titleGO = new GameObject("DirectionTitleText", typeof(RectTransform), typeof(Text));
            titleGO.transform.SetParent(root.transform, false);
            RectTransform tRt = titleGO.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = new Vector2(96f, 4f);
            tRt.offsetMax = new Vector2(-120f, -4f);
            Text tTxt = titleGO.GetComponent<Text>();
            tTxt.font = defaultFont;
            tTxt.fontSize = 18;
            tTxt.alignment = TextAnchor.MiddleLeft;
            tTxt.color = Color.white;
            tTxt.text = "Direction";

            CreateSortStepButton("MoveUpButton", root.transform, "▲", new Vector2(-78f, 0f), defaultFont);
            CreateSortStepButton("MoveDownButton", root.transform, "▼", new Vector2(-34f, 0f), defaultFont);
            return root;
        }

        private static void CreateSortStepButton(string name, Transform parent, string label, Vector2 pos, Font font)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);
            RectTransform bRt = btnGO.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = pos;
            bRt.sizeDelta = new Vector2(36f, 36f);
            btnGO.GetComponent<Image>().color = new Color(0.24f, 0.27f, 0.34f, 1f);

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            txtGO.transform.SetParent(btnGO.transform, false);
            RectTransform tRt = txtGO.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            Text txt = txtGO.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 16;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
        }

        internal static void SettingDirection_UIController(SerializedObject targetUIControllerSO, in List<GameObject> directionSWList)
        {
            if (targetUIControllerSO == null || directionSWList == null) return;
            targetUIControllerSO.Update();
            SerializedProperty DirectionSWs = targetUIControllerSO.FindProperty("_directionSWs");
            if (DirectionSWs == null) return;

            DirectionSWs.arraySize = directionSWList.Count;

            for (int i = 0; i < directionSWList.Count; i++)
            {
                SerializedProperty element = DirectionSWs.GetArrayElementAtIndex(i);
                Transform btnTrans = directionSWList[i] != null ? directionSWList[i].transform.Find("Button") : null;
                element.objectReferenceValue = btnTrans != null
                    ? btnTrans.GetComponent<Button>()
                    : (directionSWList[i] != null ? directionSWList[i].GetComponentInChildren<Button>(true) : null);
            }
            targetUIControllerSO.ApplyModifiedProperties();
        }

        internal static void SettingDirection_Core(SerializedObject Core, in List<DirectionObject> directionList)
        {
            if (Core == null) return;
            Core.Update();
            SerializedProperty Directions = Core.FindProperty("_directions");

            if (directionList == null)
            {
                Directions.arraySize = 0;
                Core.ApplyModifiedProperties();
                return;
            }
            Directions.arraySize = directionList.Count;

            for (int i = 0; i < directionList.Count; i++)
            {
                SerializedProperty element = Directions.GetArrayElementAtIndex(i);
                element.objectReferenceValue = directionList[i];
            }
            Core.ApplyModifiedProperties();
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

    // Playモード突入時およびワールドビルド時に自動的にプレイヤー参照・Bridge・UIController・演出リストをセットアップ
    public class StageSyncSystemBuildProcess : IProcessSceneWithReport
    {
        // YamaPlayerBuildProcess (-10) より前に実行して親子関係変更前にControllerを確実に捕捉する
        public int callbackOrder => -20;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            bool prev = StageSyncSystem_Editor.IsProcessingSceneBuild;
            StageSyncSystem_Editor.IsProcessingSceneBuild = prev || report != null || BuildPipeline.isBuildingPlayer;
            try
            {
                SSSCore sssCore = StageSyncSystem_Editor.GetSSSCore();
                if (sssCore == null) return;

                Component yamaController = StageSyncSystem_Editor.GetYamaPlayerController();
                Component iwasyncCore = StageSyncSystem_Editor.GetIwasyncCore();

                SerializedObject sssCoreSO = new SerializedObject(sssCore);
                StageSyncSystem_Editor.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
                StageSyncSystem_Editor.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);

                StageSyncSystem_Editor.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
                DirectionController dirController = sssCore.GetComponentInParent<DirectionController>();

                sssCoreSO.Update();
                StageSyncSystem_Editor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerEnableObjects"), sssCore, dirController);
                StageSyncSystem_Editor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerDisableObjects"), sssCore, dirController);
                sssCoreSO.ApplyModifiedProperties();

                if (dirController != null)
                {
                    SerializedObject dirControllerSO = new SerializedObject(dirController);
                    StageSyncSystem_Editor.SetupUIController(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        out SSSUIController uiController,
                        out SerializedObject uiControllerSO);
                    StageSyncSystem_Editor.SetupPerformerPortableUI(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        uiController,
                        uiControllerSO,
                        out SSSPerformerUIController performerUI,
                        out SerializedObject performerUISO);
                    StageSyncSystem_Editor.ApplyDirectionOrder(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        uiController,
                        uiControllerSO,
                        directions,
                        performerUI,
                        performerUISO);
                }
                else if (directions != null && directions.Count > 0)
                {
                    StageSyncSystem_Editor.SettingDirection_Core(sssCoreSO, directions);
                    UdonSharpEditorUtility.CopyProxyToUdon(sssCore);
                }
            }
            finally
            {
                StageSyncSystem_Editor.IsProcessingSceneBuild = prev;
            }
        }
    }

    /// <summary>
    /// シーン上に Stage Sync System が存在する場合、新規UdonSharpProgramAssetの生成・コンパイル完了後に
    /// 演者用操作端末 (Performer Portable UI) のHierarchy構築および演出リスト結線を自動実行するエディタ初期化クラス。
    /// </summary>
    [InitializeOnLoad]
    public static class SSSPerformerPortableUI_AutoSetup
    {
        static SSSPerformerPortableUI_AutoSetup()
        {
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || modifications == null) return modifications;

            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification pm = modifications[i].currentValue;
                if (pm != null && pm.target is Toggle && pm.propertyPath == "m_IsOn")
                {
                    EditorApplication.delayCall -= SyncManualSortDrawerVisibilityInEditMode;
                    EditorApplication.delayCall += SyncManualSortDrawerVisibilityInEditMode;
                    break;
                }
            }
            return modifications;
        }

        private static void SyncManualSortDrawerVisibilityInEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            SSSUIController[] uiControllers = UnityEngine.Object.FindObjectsByType<SSSUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (SSSUIController ui in uiControllers)
            {
                if (ui == null || EditorUtility.IsPersistent(ui.gameObject)) continue;

                SerializedObject uiSO = new SerializedObject(ui);
                Toggle manualToggle = uiSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle;
                SSSRuntimeManualSorter sorter = uiSO.FindProperty("_runtimeManualSorter")?.objectReferenceValue as SSSRuntimeManualSorter;
                if (manualToggle == null || sorter == null) continue;

                bool show = manualToggle.isOn;
                GameObject drawerGO = sorter.gameObject;
                if (drawerGO.activeSelf != show)
                {
                    Undo.RecordObject(drawerGO, "Toggle Manual Sort Drawer");
                    drawerGO.SetActive(show);
                    EditorUtility.SetDirty(drawerGO);
                    if (drawerGO.scene.IsValid())
                    {
                        EditorSceneManager.MarkSceneDirty(drawerGO.scene);
                    }
                }
            }
        }

        [MenuItem("Tools/Stage Sync System/Rebind UI References (No Layout Changes)")]
        public static void RebindUIReferencesMenu()
        {
            DirectionController dirController = UnityEngine.Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            if (!StageSyncSystem_Editor.EnsurePerformerProgramAssetsReady())
            {
                Debug.LogWarning("[Stage Sync System] UdonSharp プログラムのコンパイル完了後に再度実行してください。");
                return;
            }

            SSSCore sssCore = StageSyncSystem_Editor.GetSSSCore(dirController);
            if (sssCore == null) return;

            SerializedObject dirControllerSO = new SerializedObject(dirController);
            SerializedObject sssCoreSO = new SerializedObject(sssCore);

            Component yamaController = StageSyncSystem_Editor.GetYamaPlayerController();
            Component iwasyncCore = StageSyncSystem_Editor.GetIwasyncCore();

            StageSyncSystem_Editor.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
            StageSyncSystem_Editor.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);
            StageSyncSystem_Editor.SetupUIController(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                out SSSUIController uiController,
                out SerializedObject uiControllerSO);
            StageSyncSystem_Editor.SetupPerformerPortableUI(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                uiController,
                uiControllerSO,
                out SSSPerformerUIController performerUI,
                out SerializedObject performerUISO);

            StageSyncSystem_Editor.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
            StageSyncSystem_Editor.ApplyDirectionOrder(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                uiController,
                uiControllerSO,
                directions,
                performerUI,
                performerUISO);

            Debug.Log("[Stage Sync System] UI参照およびUdonイベントの再結線を完了しました（レイアウト変更なし）。");
        }
    }
}