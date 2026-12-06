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
using VRC.SDKBase;
using UdonSharp;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public partial class StageSyncSystem_Editor
    {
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

        internal static Transform FindDescendantByName(Transform root, string targetName)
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
    }
}
