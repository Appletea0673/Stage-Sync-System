using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public static class UiWiring
    {
        private const string _bridgeObjectName = "Bridge";
        private const string _uiObjectName = "UI";

        public static void SetVideoPlayers(Component yamaController, Component iwasyncCore, SerializedObject sssCoreSO)
        {
            sssCoreSO.Update();
            SerializedProperty yamaProp = sssCoreSO.FindProperty("YamaPlayer_controller");
            if (yamaProp != null) yamaProp.objectReferenceValue = yamaController;

            SerializedProperty iwaProp = sssCoreSO.FindProperty("Iwasync_core");
            if (iwaProp != null) iwaProp.objectReferenceValue = iwasyncCore;

            SerializedProperty typeProp = sssCoreSO.FindProperty("_videoPlayerType");
            if (typeProp != null)
            {
                if (yamaController != null && iwasyncCore == null) typeProp.enumValueIndex = (int)VideoPlayerType.YamaPlayer;
                else if (iwasyncCore != null && yamaController == null) typeProp.enumValueIndex = (int)VideoPlayerType.IwaSync;
            }
            sssCoreSO.ApplyModifiedProperties();
        }

        public static void SetupBridges(SSSCore sssCore, Component yamaController, Component iwasyncCore, SerializedObject sssCoreSO)
        {
            if (sssCore == null || EditorUtility.IsPersistent(sssCore.gameObject)) return;

            Transform bridgeTransform = sssCore.transform.Find(_bridgeObjectName);
            GameObject bridgeGO = bridgeTransform != null ? bridgeTransform.gameObject : null;
            if (bridgeGO == null && !StageSyncBuildProcess.IsBuildTime)
            {
                bridgeGO = new GameObject(_bridgeObjectName);
                bridgeGO.transform.SetParent(sssCore.transform, false);
            }

            SSSYamaBridge yamaBridge = sssCore.GetComponentInChildren<SSSYamaBridge>(true);
#if SSS_YAMAPLAYER
            if (yamaBridge == null && yamaController != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSYamaBridge)) != null)
            {
                if (!StageSyncBuildProcess.IsBuildTime && bridgeGO != null)
                {
                    yamaBridge = bridgeGO.AddUdonSharpComponent<SSSYamaBridge>();
                    UdonSharpEditorUtility.GetBackingUdonBehaviour(yamaBridge).SyncMethod = Networking.SyncType.None;
                }
                else if (StageSyncBuildProcess.IsBuildTime)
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

            SSSIwaSyncBridge iwaBridge = sssCore.GetComponentInChildren<SSSIwaSyncBridge>(true);
#if SSS_IWASYNC
            if (iwaBridge == null && iwasyncCore != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSIwaSyncBridge)) != null)
            {
                if (!StageSyncBuildProcess.IsBuildTime && bridgeGO != null)
                {
                    iwaBridge = bridgeGO.AddUdonSharpComponent<SSSIwaSyncBridge>();
                    UdonSharpEditorUtility.GetBackingUdonBehaviour(iwaBridge).SyncMethod = Networking.SyncType.None;
                }
                else if (StageSyncBuildProcess.IsBuildTime)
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

        public static void SetupUIController(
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
            if (uiController == null && !StageSyncBuildProcess.IsBuildTime && UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSUIController)) != null)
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

            SerializedAssignUtility.AssignIfNull(uiSO, "_loadedPlayerCountText", HierarchyFindUtility.FindComponent<Text>(root, "UI/Canvas/Panel/Status/Loaded Player/Loaded Player num"));
            SerializedAssignUtility.AssignIfNull(uiSO, "_performerStatusText", HierarchyFindUtility.FindComponent<Text>(root, "UI/Canvas/Panel/Status/Performer Status/Performer Status"));
            SerializedAssignUtility.AssignIfNull(uiSO, "_performerLoadedObject", HierarchyFindUtility.FindGameObject(root, "UI/Canvas/Panel/Status/Performer Status/Ready"));
            SerializedAssignUtility.AssignIfNull(uiSO, "_performerErrorObject", HierarchyFindUtility.FindGameObject(root, "UI/Canvas/Panel/Status/Performer Status/Warning"));
            SerializedAssignUtility.AssignIfNull(uiSO, "_delayStatusText", HierarchyFindUtility.FindComponent<Text>(root, "UI/Canvas/Panel/Status/Delay Status/Delay Status"));

            Transform sortHorizon = root.Find("UI/Canvas/Panel/Settings Menu/Direction Sort/Horizon");
            SerializedAssignUtility.AssignIfNull(uiSO, "_sortHierarchyToggle", HierarchyFindUtility.GetChildComponent<Toggle>(sortHorizon, 0));
            SerializedAssignUtility.AssignIfNull(uiSO, "_sortByNameToggle", HierarchyFindUtility.GetChildComponent<Toggle>(sortHorizon, 1));
            SerializedAssignUtility.AssignIfNull(uiSO, "_sortManualToggle", HierarchyFindUtility.GetChildComponent<Toggle>(sortHorizon, 2));

            Transform errorVertical = root.Find("UI/Canvas/Panel/Settings Menu/Error Detection/Vertical");
            Toggle ignoreThresholdToggle = SerializedAssignUtility.ResolveRef(uiSO, "_ignoreThresholdToggle", HierarchyFindUtility.GetChildComponent<Toggle>(errorVertical, 0));
            Toggle ignorePerformerToggle = SerializedAssignUtility.ResolveRef(uiSO, "_ignorePerformerErrorToggle", HierarchyFindUtility.GetChildComponent<Toggle>(errorVertical, 1));
            Transform durationFormTransform = errorVertical != null && errorVertical.childCount > 2 ? errorVertical.GetChild(2) : null;
            Transform durationHorizon = durationFormTransform != null ? durationFormTransform.Find("Horizon") : null;
            SerializedAssignUtility.ResolveRef(uiSO, "_durationOnceToggle", HierarchyFindUtility.GetChildComponent<Toggle>(durationHorizon, 0));
            SerializedAssignUtility.ResolveRef(uiSO, "_durationAlwaysToggle", HierarchyFindUtility.GetChildComponent<Toggle>(durationHorizon, 1));
            SerializedAssignUtility.ResolveRef(uiSO, "_autoUnityFallbackToggle", HierarchyFindUtility.FindComponent<Toggle>(errorVertical, "AutoUnityFallbackToggle"));
            SerializedAssignUtility.ResolveRef(uiSO, "_forceUnityVideoPlayerToggle", HierarchyFindUtility.FindComponent<Toggle>(errorVertical, "ForceUnityVideoPlayerToggle"));
            SerializedAssignUtility.AssignIfNull(uiSO, "_forceLaunchDurationForm", durationFormTransform != null ? durationFormTransform.gameObject : null);

            Transform delayHorizon = root.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation/Horizon");
            SerializedAssignUtility.AssignIfNull(uiSO, "_delayDefaultToggle", HierarchyFindUtility.GetChildComponent<Toggle>(delayHorizon, 0));
            SerializedAssignUtility.AssignIfNull(uiSO, "_delayFallbackToggle", HierarchyFindUtility.GetChildComponent<Toggle>(delayHorizon, 1));

            uiSO.ApplyModifiedProperties();

            VRC.Udon.UdonBehaviour uiUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController);
            if (uiUdon != null)
            {
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortHierarchyToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortByNameToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortByNameDescToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortByGameObjectNameAscToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_sortByGameObjectNameDescToggle")?.objectReferenceValue as Toggle, uiUdon, "OnSortToggleChanged");

                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_ignoreThresholdToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_ignorePerformerErrorToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchToggleChanged", clearGroup: true);

                bool anyForceLaunchOn = (ignoreThresholdToggle != null && ignoreThresholdToggle.isOn) || (ignorePerformerToggle != null && ignorePerformerToggle.isOn);
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_durationOnceToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchDurationToggleChanged", clearGroup: false, interactable: anyForceLaunchOn);
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_durationAlwaysToggle")?.objectReferenceValue as Toggle, uiUdon, "OnForceLaunchDurationToggleChanged", clearGroup: false, interactable: anyForceLaunchOn);
                GameObject durationFormGO = uiSO.FindProperty("_forceLaunchDurationForm")?.objectReferenceValue as GameObject;
                if (durationFormGO != null && !durationFormGO.activeSelf)
                {
                    durationFormGO.SetActive(true);
                    EditorUtility.SetDirty(durationFormGO);
                }

                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_delayDefaultToggle")?.objectReferenceValue as Toggle, uiUdon, "OnDelayCalculationToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_delayFallbackToggle")?.objectReferenceValue as Toggle, uiUdon, "OnDelayCalculationToggleChanged");
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_autoUnityFallbackToggle")?.objectReferenceValue as Toggle, uiUdon, "OnVideoFallbackToggleChanged", clearGroup: true);
                UiEventWiringUtility.ConfigureToggleForUdon(uiSO.FindProperty("_forceUnityVideoPlayerToggle")?.objectReferenceValue as Toggle, uiUdon, "OnVideoFallbackToggleChanged", clearGroup: true);

                SetupMainUIPlaybackControls(root, uiController, uiSO, uiUdon);
                SetupOptionalUrlOverrideUI(root, uiController, uiSO, uiUdon);
                SetupBeaconAssignmentUI(root, uiController, uiSO, uiUdon);
            }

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

        public static void SetupMainUIPlaybackControls(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiController == null || uiSO == null || uiUdon == null) return;
            Transform controlsTrans = root.Find("UI/Canvas/Panel/Playlist Menu/PlaybackControls");

            uiSO.Update();
            SerializedAssignUtility.ResolveRef(uiSO, "_playbackStateText", HierarchyFindUtility.FindComponent<Text>(controlsTrans, "StateText"));
            Button playBtn = SerializedAssignUtility.ResolveRef(uiSO, "_playButton", HierarchyFindUtility.FindComponent<Button>(controlsTrans, "PlayButton"));
            SerializedAssignUtility.ResolveRef(uiSO, "_playButtonText", playBtn != null ? playBtn.GetComponentInChildren<Text>(true) : null);
            Button stopBtn = SerializedAssignUtility.ResolveRef(uiSO, "_stopButton", HierarchyFindUtility.FindComponent<Button>(controlsTrans, "StopButton"));
            SerializedAssignUtility.ResolveRef(uiSO, "_stopButtonText", stopBtn != null ? stopBtn.GetComponentInChildren<Text>(true) : null);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            UiEventWiringUtility.ConfigureButtonForUdon(playBtn, uiUdon, "OnPlayButtonClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(stopBtn, uiUdon, "OnStopButtonClicked");
        }

        public static void SetupOptionalUrlOverrideUI(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiController == null || uiSO == null || uiUdon == null) return;
            Transform playlistMenu = root.Find("UI/Canvas/Panel/Playlist Menu");
            Transform barTrans = playlistMenu != null ? playlistMenu.Find("UrlOverrideBar") : null;

            uiSO.Update();
            Button toggleBtn = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideToggleButton", HierarchyFindUtility.FindComponent<Button>(playlistMenu, "PlaybackControls/UrlOverrideToggleButton"));
            GameObject barPanel = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverridePanel", barTrans != null ? barTrans.gameObject : null);
            Transform resolvedBarTrans = barPanel != null ? barPanel.transform : barTrans;
            Button prevBtn = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverridePrevButton", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "HeaderRow/PrevTargetButton") ?? HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "PrevTargetButton")) : null);
            Button nextBtn = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideNextButton", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "HeaderRow/NextTargetButton") ?? HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "NextTargetButton")) : null);
            SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideTargetText", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<Text>(resolvedBarTrans, "HeaderRow/TargetLabel") ?? HierarchyFindUtility.FindComponent<Text>(resolvedBarTrans, "TargetLabel")) : null);
            VRCUrlInputField urlInput = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideInputField", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<VRCUrlInputField>(resolvedBarTrans, "InputRow/UrlInputField") ?? HierarchyFindUtility.FindComponent<VRCUrlInputField>(resolvedBarTrans, "UrlInputField")) : null);
            Button resetBtn = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideResetButton", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "InputRow/ResetUrlButton") ?? HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "ResetUrlButton")) : null);
            Button closeBtn = SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideCloseButton", resolvedBarTrans != null ? (HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "HeaderRow/CloseUrlButton") ?? HierarchyFindUtility.FindComponent<Button>(resolvedBarTrans, "CloseUrlButton")) : null);
            SerializedAssignUtility.ResolveRef(uiSO, "_urlOverrideStatusBadgeText", resolvedBarTrans != null ? HierarchyFindUtility.FindComponent<Text>(resolvedBarTrans, "HeaderRow/StatusBadge/Text") : null);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            UiEventWiringUtility.ConfigureButtonForUdon(toggleBtn, uiUdon, "OnUrlOverrideToggleClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(prevBtn, uiUdon, "OnUrlOverridePrevTargetClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(nextBtn, uiUdon, "OnUrlOverrideNextTargetClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(resetBtn, uiUdon, "OnUrlOverrideResetClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(closeBtn, uiUdon, "OnUrlOverrideCloseClicked");
            UiEventWiringUtility.ConfigureUrlInputForUdon(urlInput, uiUdon, "OnUrlOverrideInputEndEdit");
        }

        public static void SetupBeaconAssignmentUI(Transform root, SSSUIController uiController, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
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
                Transform cardTrans = secTrans != null ? HierarchyFindUtility.FindDescendantByName(secTrans, $"SlotCard_{s}") : null;
                if (cardTrans == null) continue;
                slotBgImages[s] = cardTrans.GetComponent<Image>();
                slotBtns[s] = cardTrans.GetComponent<Button>();
                slotValueTexts[s] = HierarchyFindUtility.FindComponent<Text>(cardTrans, "SlotValue");
                clearBtns[s] = HierarchyFindUtility.FindComponent<Button>(cardTrans, "ClearButton");
            }

            Transform actTrans = secTrans != null ? (secTrans.Find("ActionRow") ?? HierarchyFindUtility.FindDescendantByName(secTrans, "ActionRow")) : null;
            Text hdrTxt = actTrans != null ? HierarchyFindUtility.FindComponent<Text>(actTrans, "PickerHeader") : null;
            Button selfBtn = actTrans != null ? HierarchyFindUtility.FindComponent<Button>(actTrans, "AssignSelfBtn") : null;
            Button resetBtn = actTrans != null ? HierarchyFindUtility.FindComponent<Button>(actTrans, "ResetAllBtn") : null;
            Button refreshBtn = actTrans != null ? HierarchyFindUtility.FindComponent<Button>(actTrans, "RefreshBtn") : null;

            Button[] playerBtns = new Button[8];
            Text[] playerBtnTexts = new Text[8];
            for (int r = 0; r < 8; r++)
            {
                Transform rowTrans = secTrans != null ? HierarchyFindUtility.FindDescendantByName(secTrans, $"PlayerRow_{r}") : null;
                if (rowTrans == null) continue;
                Button rowBtn = rowTrans.GetComponent<Button>();
                playerBtns[r] = rowBtn;
                playerBtnTexts[r] = rowBtn != null ? rowBtn.GetComponentInChildren<Text>(true) : null;
            }

            Transform pageRowTrans = secTrans != null ? (secTrans.Find("PaginationRow") ?? HierarchyFindUtility.FindDescendantByName(secTrans, "PaginationRow")) : null;
            Button prevBtn = pageRowTrans != null ? HierarchyFindUtility.FindComponent<Button>(pageRowTrans, "PrevPageBtn") : null;
            Text pageTxt = pageRowTrans != null ? HierarchyFindUtility.FindComponent<Text>(pageRowTrans, "PageText") : null;
            Button nextBtn = pageRowTrans != null ? HierarchyFindUtility.FindComponent<Button>(pageRowTrans, "NextPageBtn") : null;

            uiSO.Update();
            slotBtns = SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconSlotButtons"), slotBtns);
            SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconSlotValueTexts"), slotValueTexts);
            SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconSlotBgImages"), slotBgImages);
            clearBtns = SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconClearButtons"), clearBtns);
            SerializedAssignUtility.ResolveRef(uiSO, "_beaconPickerHeaderText", hdrTxt);
            SerializedAssignUtility.ResolveRef(uiSO, "_beaconPageText", pageTxt);
            selfBtn = SerializedAssignUtility.ResolveRef(uiSO, "_beaconAssignSelfButton", selfBtn);
            resetBtn = SerializedAssignUtility.ResolveRef(uiSO, "_beaconResetAllButton", resetBtn);
            refreshBtn = SerializedAssignUtility.ResolveRef(uiSO, "_beaconRefreshButton", refreshBtn);
            prevBtn = SerializedAssignUtility.ResolveRef(uiSO, "_beaconPrevPageButton", prevBtn);
            nextBtn = SerializedAssignUtility.ResolveRef(uiSO, "_beaconNextPageButton", nextBtn);
            playerBtns = SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconPlayerButtons"), playerBtns);
            SerializedAssignUtility.ResolveObjectArray(uiSO.FindProperty("_beaconPlayerButtonTexts"), playerBtnTexts);
            uiSO.ApplyModifiedPropertiesWithoutUndo();

            for (int s = 0; s < 3; s++)
            {
                UiEventWiringUtility.ConfigureButtonForUdon(slotBtns[s], uiUdon, $"OnSelectBeaconSlot{s}");
                UiEventWiringUtility.ConfigureButtonForUdon(clearBtns[s], uiUdon, $"OnClearBeaconSlot{s}");
            }
            UiEventWiringUtility.ConfigureButtonForUdon(selfBtn, uiUdon, "OnBeaconAssignSelfClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(resetBtn, uiUdon, "OnBeaconResetAllClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(refreshBtn, uiUdon, "OnBeaconRefreshClicked");
            for (int r = 0; r < playerBtns.Length; r++)
            {
                UiEventWiringUtility.ConfigureDirectionSWTemplateButton(playerBtns[r], uiUdon, "OnBeaconPlayerButtonClicked");
            }
            UiEventWiringUtility.ConfigureButtonForUdon(prevBtn, uiUdon, "OnBeaconPrevPageClicked");
            UiEventWiringUtility.ConfigureButtonForUdon(nextBtn, uiUdon, "OnBeaconNextPageClicked");

            Transform settingTabs = root.Find("UI/Canvas/Panel/Settings Menu/Setting Tabs");
            if (settingTabs != null)
            {
                Toggle delayTabToggle = HierarchyFindUtility.FindToggleTargetingObject(settingTabs, delayCalcRoot != null ? delayCalcRoot.gameObject : null)
                    ?? HierarchyFindUtility.GetChildComponent<Toggle>(settingTabs, 2);
                if (delayTabToggle != null)
                {
                    SerializedObject tabSO = new SerializedObject(delayTabToggle);
                    tabSO.Update();
                    UiEventWiringUtility.EnsurePersistentSendCustomEvent(tabSO, "onValueChanged.m_PersistentCalls.m_Calls", uiUdon, "OnDelayCalculationTabChanged");
                    tabSO.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Transform windowSwitch = root.Find("UI/Canvas/Panel/Window Switch");
            Transform settingsMenuTrans = root.Find("UI/Canvas/Panel/Settings Menu");
            if (windowSwitch != null && settingsMenuTrans != null)
            {
                Toggle settingsSwitchToggle = HierarchyFindUtility.FindToggleTargetingObject(windowSwitch, settingsMenuTrans.gameObject);
                if (settingsSwitchToggle != null)
                {
                    SerializedObject swSO = new SerializedObject(settingsSwitchToggle);
                    swSO.Update();
                    UiEventWiringUtility.EnsurePersistentSendCustomEvent(swSO, "onValueChanged.m_PersistentCalls.m_Calls", uiUdon, "OnDelayCalculationTabChanged");
                    swSO.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
    }
}
