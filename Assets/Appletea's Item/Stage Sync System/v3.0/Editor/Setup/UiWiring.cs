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
                SetupHostOffloadUI(root, uiSO, uiUdon);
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

        public static void SetupHostOffloadUI(Transform root, SerializedObject uiSO, VRC.Udon.UdonBehaviour uiUdon)
        {
            if (root == null || uiSO == null) return;
            Transform secTrans = root.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation/BeaconAssignmentSection");
            if (secTrans == null) return;

            uiSO.Update();

            Transform slot0 = secTrans.Find("SlotCard_0");
            if (slot0 != null)
            {
                SetPropIfNull(uiSO, "_hostSlotButton", slot0.GetComponent<Button>());
                SetPropIfNull(uiSO, "_hostSlotBgImage", slot0.GetComponent<Image>());
                Transform valTrans = slot0.Find("Value");
                if (valTrans != null) SetPropIfNull(uiSO, "_hostSlotValueText", valTrans.GetComponent<Text>());
                Transform clrTrans = slot0.Find("ClearButton");
                if (clrTrans != null)
                {
                    Button clrBtn = clrTrans.GetComponent<Button>();
                    SetPropIfNull(uiSO, "_hostClearButton", clrBtn);
                    WireButton(clrBtn, uiUdon, "OnClearBeaconSlot0");
                }
                WireButton(slot0.GetComponent<Button>(), uiUdon, "OnSelectBeaconSlot0");
            }

            Transform slot1 = secTrans.Find("SlotCard_1");
            if (slot1 != null) SetPropIfNull(uiSO, "_unusedSlotCard1", slot1.gameObject);
            Transform slot2 = secTrans.Find("SlotCard_2");
            if (slot2 != null) SetPropIfNull(uiSO, "_unusedSlotCard2", slot2.gameObject);

            Transform headerTrans = secTrans.Find("PickerHeader");
            if (headerTrans != null) SetPropIfNull(uiSO, "_beaconPickerHeaderText", headerTrans.GetComponent<Text>());

            Transform actionRow = secTrans.Find("ActionRow");
            if (actionRow != null)
            {
                WireActionButton(actionRow, "AssignSelfButton", "_beaconAssignSelfButton", uiSO, uiUdon, "OnBeaconAssignSelfClicked");
                WireActionButton(actionRow, "ResetAllButton", "_beaconResetAllButton", uiSO, uiUdon, "OnBeaconResetAllClicked");
                WireActionButton(actionRow, "RefreshButton", "_beaconRefreshButton", uiSO, uiUdon, "OnBeaconRefreshClicked");
            }

            Transform pageRow = secTrans.Find("PaginationRow");
            if (pageRow != null)
            {
                WireActionButton(pageRow, "PrevButton", "_beaconPrevPageButton", uiSO, uiUdon, "OnBeaconPrevPageClicked");
                WireActionButton(pageRow, "NextButton", "_beaconNextPageButton", uiSO, uiUdon, "OnBeaconNextPageClicked");
                Transform pageTxt = pageRow.Find("PageText");
                if (pageTxt != null) SetPropIfNull(uiSO, "_beaconPageText", pageTxt.GetComponent<Text>());
            }

            SerializedProperty btnsProp = uiSO.FindProperty("_beaconPlayerButtons");
            SerializedProperty txtsProp = uiSO.FindProperty("_beaconPlayerButtonTexts");
            if (btnsProp != null && txtsProp != null)
            {
                btnsProp.arraySize = 8;
                txtsProp.arraySize = 8;
                for (int i = 0; i < 8; i++)
                {
                    Transform row = secTrans.Find($"PlayerRow_{i}");
                    if (row == null) continue;
                    Button btn = row.GetComponent<Button>();
                    Text txt = row.GetComponentInChildren<Text>(true);
                    btnsProp.GetArrayElementAtIndex(i).objectReferenceValue = btn;
                    txtsProp.GetArrayElementAtIndex(i).objectReferenceValue = txt;
                    WireButton(btn, uiUdon, $"OnBeaconPlayer{i}Clicked");
                }
            }

            uiSO.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetPropIfNull(SerializedObject so, string propName, Object value)
        {
            if (value == null) return;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = value;
            }
        }

        private static void WireActionButton(Transform parent, string childName, string propName, SerializedObject so, VRC.Udon.UdonBehaviour udon, string eventName)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            Button btn = t.GetComponent<Button>();
            SetPropIfNull(so, propName, btn);
            WireButton(btn, udon, eventName);
        }

        private static void WireButton(Button btn, VRC.Udon.UdonBehaviour udon, string eventName)
        {
            if (btn == null || udon == null) return;
            for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
            {
                if (btn.onClick.GetPersistentTarget(i) == udon && btn.onClick.GetPersistentMethodName(i) == "SendCustomEvent")
                {
                    return;
                }
            }
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(btn.onClick, udon.SendCustomEvent, eventName);
        }
    }
}
