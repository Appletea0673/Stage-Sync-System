using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Phase 1 テストリグ（Delay HUD / RTT Shadow Monitor / Mechanical Sync Trigger / Runtime Verification Suite）の
    /// 統合セットアップ／一括除去メニュー。
    /// </summary>
    public static class TestRigSetup
    {
        private const string DelayMonitorObjectName = "[Debug] SSS Delay Monitor";
        private const string DelayMonitorPrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSDelayDebugMonitor.prefab";
        private const string RttShadowObjectName = "[Debug] SSS RTT Shadow Monitor";
        private const string TriggerObjectName = "[Test] SSS Mechanical Sync Trigger";
        private const string CalibrationDirectionName = "[Test] Sync Calibration Direction";
        private const string SuiteObjectName = "SSS Runtime Verification Suite";
        private const string SuitePrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSRuntimeVerificationSuite.prefab";

        [MenuItem("Tools/Stage Sync System/Test/Setup Phase 1 Test Rig (All)")]
        public static void SetupAllMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSDelayDebugMonitor), "SSSDelayDebugMonitor") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRttShadowMonitor), "SSSRttShadowMonitor") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(SSSMechanicalSyncTrigger), "SSSMechanicalSyncTrigger") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(DirectionObject), "DirectionObject") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRuntimeVerificationSuite), "SSSRuntimeVerificationSuite"))
            {
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null)
            {
                Debug.LogWarning("[TestRigSetup] シーン内に SSSCore が見つかりません。");
                return;
            }

            SetupDelayMonitor(core);
            SetupRttShadowMonitor(core);
            SetupMechanicalTrigger(core);
            SetupRuntimeSuite(core);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[TestRigSetup] Phase 1 テストリグ一式（Delay HUD / RTT Shadow / Mechanical Trigger / Runtime Suite）をセットアップしました。");
        }

        [MenuItem("Tools/Stage Sync System/Test/Remove All Test Monitors")]
        public static void RemoveAllMenu()
        {
            int removed = 0;
            removed += DestroyIfFound(FindSceneObject<SSSDelayDebugMonitor>(DelayMonitorObjectName));
            removed += DestroyIfFound(FindSceneObject<SSSRttShadowMonitor>(RttShadowObjectName));
            removed += DestroyIfFound(FindSceneObject<SSSMechanicalSyncTrigger>(TriggerObjectName));
            removed += DestroyIfFound(GameObject.Find(CalibrationDirectionName));
            removed += DestroyIfFound(FindSceneObject<SSSRuntimeVerificationSuite>(SuiteObjectName));

            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[TestRigSetup] Scene からテストモニター関連オブジェクトを {removed} 件削除しました。");
            }
            else
            {
                Debug.Log("[TestRigSetup] Scene 上に削除対象のテストモニターは存在しません。");
            }
        }

        private static GameObject FindSceneObject<T>(string fallbackName) where T : Component
        {
            T comp = Object.FindObjectOfType<T>(true);
            return comp != null ? comp.gameObject : GameObject.Find(fallbackName);
        }

        private static int DestroyIfFound(GameObject target)
        {
            if (target == null) return 0;
            Undo.DestroyObjectImmediate(target);
            return 1;
        }

        private static void SetupDelayMonitor(SSSCore core)
        {
            SSSDelayDebugMonitor existing = Object.FindObjectOfType<SSSDelayDebugMonitor>(true);
            GameObject rootObj = existing != null ? existing.gameObject : null;
            Text uiText = null;
            if (rootObj == null)
            {
                rootObj = TestCanvasSetupUtility.InstantiateOrCreateWorldCanvas(
                    DelayMonitorObjectName,
                    DelayMonitorPrefabPath,
                    new Vector3(1.15f, 1.15f, 0.2f),
                    new Vector2(960f, 440f),
                    0.0012f,
                    "<b>[SSS Delay HUD]</b>\nWaiting for runtime initialization...",
                    out uiText
                );
            }
            else
            {
                uiText = rootObj.GetComponentInChildren<Text>(true);
            }

            RectTransform rootRect = rootObj.GetComponent<RectTransform>();
            if (rootRect != null) rootRect.sizeDelta = new Vector2(960f, 440f);
            if (rootObj.GetComponent<GraphicRaycaster>() == null) rootObj.AddComponent<GraphicRaycaster>();
            if (rootObj.GetComponent<VRCUiShape>() == null) rootObj.AddComponent<VRCUiShape>();

            if (uiText != null)
            {
                RectTransform textRect = uiText.GetComponent<RectTransform>();
                if (textRect != null) textRect.offsetMin = new Vector2(16f, 14f);
            }

            // 旧 No.18 ボタンが残っていれば除去
            string[] legacyButtons = { "AutoRotateButton", "NextCaseButton", "ResetCaseButton" };
            foreach (string btnName in legacyButtons)
            {
                Transform legacyBtn = rootObj.transform.Find(btnName);
                if (legacyBtn != null) Undo.DestroyObjectImmediate(legacyBtn.gameObject);
            }

            Image flashImage = EnsureFlashBox(rootObj.transform, "SyncFlashBox", new Vector2(-12f, -12f));
            Image videoFlashImage = EnsureFlashBox(rootObj.transform, "VideoFlashBox", new Vector2(-56f, -12f));

            SSSDelayDebugMonitor monitor = rootObj.GetComponent<SSSDelayDebugMonitor>();
            if (monitor == null) monitor = rootObj.AddUdonSharpComponent<SSSDelayDebugMonitor>();
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(monitor);
            if (backing != null) backing.SyncMethod = Networking.SyncType.None;

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            so.FindProperty("_sssCore").objectReferenceValue = core;
            if (uiText != null) so.FindProperty("_debugText").objectReferenceValue = uiText;
            if (flashImage != null) so.FindProperty("_syncFlashImage").objectReferenceValue = flashImage;
            if (videoFlashImage != null) so.FindProperty("_videoFlashImage").objectReferenceValue = videoFlashImage;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(monitor);
            EditorUtility.SetDirty(rootObj);
        }

        private static Image EnsureFlashBox(Transform parent, string name, Vector2 anchoredPos)
        {
            Transform trans = parent.Find(name);
            GameObject obj = trans != null ? trans.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (trans == null) obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(36f, 36f);
            Image img = obj.GetComponent<Image>();
            if (img != null) img.color = new Color(0.22f, 0.24f, 0.28f, 0.85f);
            return img;
        }

        private static void SetupRttShadowMonitor(SSSCore core)
        {
            SSSRttShadowMonitor existing = Object.FindObjectOfType<SSSRttShadowMonitor>(true);
            GameObject rootObj = existing != null ? existing.gameObject : GameObject.Find(RttShadowObjectName);
            if (rootObj == null)
            {
                rootObj = new GameObject(RttShadowObjectName);
                Undo.RegisterCreatedObjectUndo(rootObj, "Create SSS RTT Shadow Monitor");
            }

            SSSRttShadowMonitor monitor = rootObj.GetComponent<SSSRttShadowMonitor>();
            if (monitor == null) monitor = rootObj.AddUdonSharpComponent<SSSRttShadowMonitor>();
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(monitor);
            if (backing != null) backing.SyncMethod = Networking.SyncType.None;

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            so.FindProperty("_sssCore").objectReferenceValue = core;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(monitor);
            EditorUtility.SetDirty(rootObj);
        }

        private static void SetupMechanicalTrigger(SSSCore core)
        {
            GameObject dirObjGO = GameObject.Find(CalibrationDirectionName);
            if (dirObjGO == null)
            {
                dirObjGO = new GameObject(CalibrationDirectionName);
                Undo.RegisterCreatedObjectUndo(dirObjGO, "Create Sync Calibration Direction");
            }
            DirectionObject dirObj = dirObjGO.GetComponent<DirectionObject>();
            if (dirObj == null) dirObj = dirObjGO.AddUdonSharpComponent<DirectionObject>();
            var dirBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(dirObj);
            if (dirBacking != null) dirBacking.SyncMethod = Networking.SyncType.None;

            SerializedObject dirSO = new SerializedObject(dirObj);
            dirSO.Update();
            dirSO.FindProperty("DirectionName").stringValue = "[Test] Sync Calibration (All-Intra 60fps)";
            dirSO.FindProperty("PlayForPerformer").boolValue = false;
            dirSO.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(dirObj);

            SSSMechanicalSyncTrigger existing = Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true);
            GameObject trigGO = existing != null ? existing.gameObject : GameObject.Find(TriggerObjectName);
            if (trigGO == null)
            {
                trigGO = new GameObject(TriggerObjectName);
                Undo.RegisterCreatedObjectUndo(trigGO, "Create SSS Mechanical Sync Trigger");
            }
            SSSMechanicalSyncTrigger trigger = trigGO.GetComponent<SSSMechanicalSyncTrigger>();
            if (trigger == null) trigger = trigGO.AddUdonSharpComponent<SSSMechanicalSyncTrigger>();
            var trigBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(trigger);
            if (trigBacking != null) trigBacking.SyncMethod = Networking.SyncType.None;

            SerializedObject trigSO = new SerializedObject(trigger);
            trigSO.Update();
            trigSO.FindProperty("_sssCore").objectReferenceValue = core;
            trigSO.FindProperty("_targetDirection").objectReferenceValue = dirObj;
            trigSO.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(trigger);
        }

        private static void SetupRuntimeSuite(SSSCore core)
        {
            SSSRuntimeVerificationSuite existing = Object.FindObjectOfType<SSSRuntimeVerificationSuite>(true);
            GameObject root = existing != null ? existing.gameObject : null;
            Text uiText = null;

            if (root == null)
            {
                root = TestCanvasSetupUtility.InstantiateOrCreateWorldCanvas(
                    SuiteObjectName,
                    SuitePrefabPath,
                    new Vector3(-1.15f, 1.15f, 0.2f),
                    new Vector2(900f, 360f),
                    0.002f,
                    "[SSS-RT] Waiting for Start()...",
                    out uiText
                );
            }
            else
            {
                uiText = root.GetComponentInChildren<Text>(true);
            }

            SSSRuntimeVerificationSuite suite = root.GetComponent<SSSRuntimeVerificationSuite>();
            if (suite == null) suite = root.AddUdonSharpComponent<SSSRuntimeVerificationSuite>();
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(suite);
            if (backing != null) backing.SyncMethod = Networking.SyncType.None;

            SerializedObject so = new SerializedObject(suite);
            so.Update();
            SerializedProperty coreProp = so.FindProperty("_sssCore");
            if (coreProp != null) coreProp.objectReferenceValue = core;
            SerializedProperty textProp = so.FindProperty("_overlayText");
            if (uiText != null && textProp != null) textProp.objectReferenceValue = uiText;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(suite);
        }
    }
}
