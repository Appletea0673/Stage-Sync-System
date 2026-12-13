using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public static class PerformerPortableUiWiring
    {
        private const string _performerRootObjectName = "Performer Portable UI";

        public static void SetupPerformerPortableUI(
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
            if (!ProgramAssetUtility.ArePerformerProgramAssetsReady()) return;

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
                if (StageSyncBuildProcess.IsBuildTime) return;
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
                SerializedAssignUtility.AssignIfNull(proxSO, "_performerUIController", performerUI);
                SerializedAssignUtility.AssignIfNull(proxSO, "_proximityCollider", proxCol);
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
                SerializedAssignUtility.AssignIfNull(trigSO, "_performerUIController", performerUI);
                if (holsterTrans != null) SerializedAssignUtility.AssignIfNull(trigSO, "_holsterTransform", holsterTrans);
                SerializedAssignUtility.AssignIfNull(trigSO, "_triggerVisualObject", trigMeshGO);
                SerializedAssignUtility.AssignIfNull(trigSO, "_triggerRenderer", trigRenderer);
                SerializedAssignUtility.AssignIfNull(trigSO, "_pickup", trigPickup);
                SerializedAssignUtility.AssignIfNull(trigSO, "_rigidbody", trigRb);
                SerializedAssignUtility.AssignIfNull(trigSO, "_pickupCollider", trigCol);
                trigSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(perfTrigger);
            }

            FindPerformerCanvasHierarchy(
                perfRootGO.transform,
                out Canvas perfCanvas, out GameObject standbyPanelGO, out GameObject loadingPanelGO, out GameObject playingPanelGO,
                out Text nextCueText, out Toggle ignoreThresholdToggle, out Toggle ignorePerformerToggle,
                out Toggle posLockToggle, out GameObject posUnlockIcon, out GameObject posLockIcon,
                out Text loadingLoadedCountText, out Text loadingPerfStatusText, out GameObject loadingPerfReadyObj, out GameObject loadingPerfWarningObj,
                out Text loadingDelayStatusText, out Text loadingDirText, out Text loadingPctText, out Slider loadingBarSlider, out Text loadingProgText,
                out Button forceStartBtn, out Button cancelLoadBtn,
                out Text playingLoadedCountText, out Text playingPerfStatusText, out GameObject playingPerfReadyObj, out GameObject playingPerfWarningObj,
                out Text playingDelayStatusText, out Text playingDirText, out Text playingVideoTimeText, out Slider playingBarSlider,
                out Toggle unlockStopToggle, out Button emergencyStopBtn);

            performerUISO = new SerializedObject(performerUI);
            performerUISO.Update();

            performerUISO.FindProperty("_sssCore").objectReferenceValue = sssCore;
            performerUISO.FindProperty("_mainUIController").objectReferenceValue = uiController;
            SerializedAssignUtility.AssignIfNull(performerUISO, "_performerTrigger", perfTrigger);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_proximityChecker", proxChecker);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_parentPickup", parentPickup);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_parentPickupCollider", parentCol);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_parentRigidbody", parentRb);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_targetCanvas", perfCanvas);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_standbyPanel", standbyPanelGO);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingPanel", loadingPanelGO);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingPanel", playingPanelGO);

            SerializedAssignUtility.AssignIfNull(performerUISO, "_positionLockToggle", posLockToggle);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_positionUnlockIcon", posUnlockIcon);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_positionLockIcon", posLockIcon);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_pickupBarObject", pickupBarGO);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_triggerHolsterObject", holsterGO);

            SerializedAssignUtility.AssignIfNull(performerUISO, "_nextCueText", nextCueText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_ignoreThresholdToggle", ignoreThresholdToggle);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_ignorePerformerErrorToggle", ignorePerformerToggle);

            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingLoadedPlayerCountText", loadingLoadedCountText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingPerformerStatusText", loadingPerfStatusText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingPerformerReadyObject", loadingPerfReadyObj);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingPerformerWarningObject", loadingPerfWarningObj);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingDelayStatusText", loadingDelayStatusText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingDirectionText", loadingDirText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingPercentageText", loadingPctText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingProgressBar", loadingBarSlider);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_loadingProgressText", loadingProgText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_forceStartNowButton", forceStartBtn);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_cancelLoadingButton", cancelLoadBtn);

            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingLoadedPlayerCountText", playingLoadedCountText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingPerformerStatusText", playingPerfStatusText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingPerformerReadyObject", playingPerfReadyObj);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingPerformerWarningObject", playingPerfWarningObj);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingDelayStatusText", playingDelayStatusText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingDirectionText", playingDirText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingVideoTimeText", playingVideoTimeText);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_playingProgressBar", playingBarSlider);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_unlockEmergencyStopToggle", unlockStopToggle);
            SerializedAssignUtility.AssignIfNull(performerUISO, "_emergencyStopButton", emergencyStopBtn);

            performerUISO.ApplyModifiedPropertiesWithoutUndo();

            VRC.Udon.UdonBehaviour perfUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUI);
            if (perfUdon != null)
            {
                UiEventWiringUtility.ConfigureToggleForUdon(performerUISO.FindProperty("_ignoreThresholdToggle")?.objectReferenceValue as Toggle, perfUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                UiEventWiringUtility.ConfigureToggleForUdon(performerUISO.FindProperty("_ignorePerformerErrorToggle")?.objectReferenceValue as Toggle, perfUdon, "OnForceLaunchToggleChanged", clearGroup: true);
                UiEventWiringUtility.ConfigureToggleForUdon(performerUISO.FindProperty("_positionLockToggle")?.objectReferenceValue as Toggle, perfUdon, "OnPositionLockToggleChanged", clearGroup: true);

                UiEventWiringUtility.ConfigureButtonForUdon(performerUISO.FindProperty("_forceStartNowButton")?.objectReferenceValue as Button, perfUdon, "OnForceStartNowClicked");
                UiEventWiringUtility.ConfigureButtonForUdon(performerUISO.FindProperty("_cancelLoadingButton")?.objectReferenceValue as Button, perfUdon, "OnCancelLoadingClicked");

                UiEventWiringUtility.ConfigureToggleForUdon(performerUISO.FindProperty("_unlockEmergencyStopToggle")?.objectReferenceValue as Toggle, perfUdon, "OnUnlockEmergencyStopToggleChanged", clearGroup: true);
                UiEventWiringUtility.ConfigureButtonForUdon(performerUISO.FindProperty("_emergencyStopButton")?.objectReferenceValue as Button, perfUdon, "OnEmergencyStopClicked");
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
            out Canvas canvas, out GameObject standbyPanel, out GameObject loadingPanel, out GameObject playingPanel,
            out Text nextCueText, out Toggle ignoreThresholdToggle, out Toggle ignorePerformerToggle,
            out Toggle posLockToggle, out GameObject posUnlockIcon, out GameObject posLockIcon,
            out Text loadingLoadedCountText, out Text loadingPerfStatusText, out GameObject loadingPerfReadyObj, out GameObject loadingPerfWarningObj,
            out Text loadingDelayStatusText, out Text loadingDirText, out Text loadingPctText, out Slider loadingBarSlider, out Text loadingProgText,
            out Button forceStartBtn, out Button cancelLoadBtn,
            out Text playingLoadedCountText, out Text playingPerfStatusText, out GameObject playingPerfReadyObj, out GameObject playingPerfWarningObj,
            out Text playingDelayStatusText, out Text playingDirText, out Text playingVideoTimeText, out Slider playingBarSlider,
            out Toggle unlockStopToggle, out Button emergencyStopBtn)
        {
            canvas = null; standbyPanel = null; loadingPanel = null; playingPanel = null;
            nextCueText = null; ignoreThresholdToggle = null; ignorePerformerToggle = null;
            posLockToggle = null; posUnlockIcon = null; posLockIcon = null;
            loadingLoadedCountText = null; loadingPerfStatusText = null; loadingPerfReadyObj = null; loadingPerfWarningObj = null;
            loadingDelayStatusText = null; loadingDirText = null; loadingPctText = null; loadingBarSlider = null; loadingProgText = null;
            forceStartBtn = null; cancelLoadBtn = null;
            playingLoadedCountText = null; playingPerfStatusText = null; playingPerfReadyObj = null; playingPerfWarningObj = null;
            playingDelayStatusText = null; playingDirText = null; playingVideoTimeText = null; playingBarSlider = null;
            unlockStopToggle = null; emergencyStopBtn = null;

            Transform canvasTrans = perfRoot.Find("Canvas");
            if (canvasTrans == null) return;
            canvas = canvasTrans.GetComponent<Canvas>();
            Transform panelRoot = canvasTrans.Find("Panel") ?? canvasTrans;

            posLockToggle = HierarchyFindUtility.FindComponent<Toggle>(canvasTrans, "UI Lock Toggle") ?? HierarchyFindUtility.FindComponent<Toggle>(canvasTrans, "Toggle");
            if (posLockToggle != null)
            {
                posUnlockIcon = HierarchyFindUtility.FindGameObject(posLockToggle.transform, "Toggle/Button/Unlock");
                posLockIcon = HierarchyFindUtility.FindGameObject(posLockToggle.transform, "Toggle/Button/Lock");
            }

            standbyPanel = HierarchyFindUtility.FindGameObject(panelRoot, "StandbyPanel");
            if (standbyPanel != null)
            {
                nextCueText = HierarchyFindUtility.FindComponent<Text>(standbyPanel.transform, "NextCueBanner/NextCueText");
                Transform bottomTrans = standbyPanel.transform.Find("BottomControls");
                ignorePerformerToggle = HierarchyFindUtility.FindComponent<Toggle>(standbyPanel.transform, "BottomControls/IgnorePerformerErrorToggle");
                ignoreThresholdToggle = HierarchyFindUtility.FindComponent<Toggle>(standbyPanel.transform, "BottomControls/IgnoreThresholdToggle");
                if (bottomTrans != null)
                {
                    if (ignorePerformerToggle == null && bottomTrans.childCount > 0) ignorePerformerToggle = bottomTrans.GetChild(0).GetComponent<Toggle>();
                    if (ignoreThresholdToggle == null && bottomTrans.childCount > 1) ignoreThresholdToggle = bottomTrans.GetChild(1).GetComponent<Toggle>();
                }
                if (posLockToggle == null) posLockToggle = HierarchyFindUtility.FindComponent<Toggle>(standbyPanel.transform, "BottomControls/PositionLockToggle");
            }

            loadingPanel = HierarchyFindUtility.FindGameObject(panelRoot, "LoadingPanel");
            if (loadingPanel != null)
            {
                Transform lp = loadingPanel.transform;
                loadingLoadedCountText = HierarchyFindUtility.FindComponent<Text>(lp, "Status/Loaded Player/Loaded Player num");
                loadingPerfStatusText = HierarchyFindUtility.FindComponent<Text>(lp, "Status/Performer Status/Performer Status");
                loadingPerfReadyObj = HierarchyFindUtility.FindGameObject(lp, "Status/Performer Status/Ready");
                loadingPerfWarningObj = HierarchyFindUtility.FindGameObject(lp, "Status/Performer Status/Warning");
                loadingDelayStatusText = HierarchyFindUtility.FindComponent<Text>(lp, "Status/Delay Status/Delay Status");
                loadingDirText = HierarchyFindUtility.FindComponent<Text>(lp, "Loading Status/LoadingDirectionText") ?? HierarchyFindUtility.FindComponent<Text>(lp, "LoadingDirectionText");
                loadingPctText = HierarchyFindUtility.FindComponent<Text>(lp, "Loading Status/Percentage");
                loadingBarSlider = HierarchyFindUtility.FindComponent<Slider>(lp, "Loading Bar");
                loadingProgText = HierarchyFindUtility.FindComponent<Text>(lp, "LoadingProgressText");
                forceStartBtn = HierarchyFindUtility.FindComponent<Button>(lp, "ForceStartNowButton");
                cancelLoadBtn = HierarchyFindUtility.FindComponent<Button>(lp, "CancelLoadingButton");
            }

            playingPanel = HierarchyFindUtility.FindGameObject(panelRoot, "PlayingPanel");
            if (playingPanel != null)
            {
                Transform pp = playingPanel.transform;
                playingLoadedCountText = HierarchyFindUtility.FindComponent<Text>(pp, "Status/Loaded Player/Loaded Player num");
                playingPerfStatusText = HierarchyFindUtility.FindComponent<Text>(pp, "Status/Performer Status/Performer Status");
                playingPerfReadyObj = HierarchyFindUtility.FindGameObject(pp, "Status/Performer Status/Ready");
                playingPerfWarningObj = HierarchyFindUtility.FindGameObject(pp, "Status/Performer Status/Warning");
                playingDelayStatusText = HierarchyFindUtility.FindComponent<Text>(pp, "Status/Delay Status/Delay Status");
                playingDirText = HierarchyFindUtility.FindComponent<Text>(pp, "Video Player Status/PlayingDirectionText") ?? HierarchyFindUtility.FindComponent<Text>(pp, "PlayingDirectionText");
                playingVideoTimeText = HierarchyFindUtility.FindComponent<Text>(pp, "Video Player Status/Video Time");
                playingBarSlider = HierarchyFindUtility.FindComponent<Slider>(pp, "Loading Bar");
                unlockStopToggle = HierarchyFindUtility.FindComponent<Toggle>(pp, "UnlockEmergencyStopToggle");
                emergencyStopBtn = HierarchyFindUtility.FindComponent<Button>(pp, "EmergencyStopButton");
            }
        }
    }
}
