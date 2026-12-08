using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Phase 1 テストリグ（Delay HUD / RTT Shadow Monitor / Mechanical Sync Trigger / Runtime Verification Suite）の
    /// 統合セットアップ／一括除去メニュー、および配置済みテストシーンの自動同期。
    /// </summary>
    [InitializeOnLoad]
    public static class TestRigSetup
    {
        private const string DelayMonitorObjectName = "[Debug] SSS Delay Monitor";
        private const string DelayMonitorPrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSDelayDebugMonitor.prefab";
        private const string RttShadowObjectName = "[Debug] SSS RTT Shadow Monitor";
        private const string TriggerObjectName = "[Test] SSS Mechanical Sync Trigger";
        private const string CalibrationDirectionName = "[Test] Sync Calibration Direction";
        private const string SuiteObjectName = "SSS Runtime Verification Suite";
        private const string SuitePrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSRuntimeVerificationSuite.prefab";

        static TestRigSetup()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += AutoSyncActiveSceneIfPresent;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += AutoSyncActiveSceneIfPresent;
        }

        private static void AutoSyncActiveSceneIfPresent()
        {
            if (BuildPipeline.isBuildingPlayer || StageSyncBuildProcess.IsBuildTime ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;

            bool hasAnyMonitor =
                Object.FindObjectOfType<SSSDelayDebugMonitor>(true) != null ||
                Object.FindObjectOfType<SSSRttShadowMonitor>(true) != null ||
                Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true) != null ||
                Object.FindObjectOfType<SSSRuntimeVerificationSuite>(true) != null;
            if (!hasAnyMonitor) return;

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null) return;

            if (!AreAllProgramAssetsReady()) return;

            if (SyncAllMonitors(core, forceApply: false))
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                Debug.Log($"[TestRigSetup] シーン '{activeScene.name}' のデバッグシステムを最新構成へ自動更新しました（シーンを保存してください）。");
            }
        }

        [MenuItem("Tools/Stage Sync System/Test/Setup Phase 1 Test Rig (All)")]
        public static void SetupAllMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!AreAllProgramAssetsReady()) return;

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null)
            {
                Debug.LogWarning("[TestRigSetup] シーン内に SSSCore が見つかりません。");
                return;
            }

            SyncAllMonitors(core, forceApply: true);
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

        private static bool AreAllProgramAssetsReady()
        {
            return ProgramAssetUtility.IsProgramAssetReady(typeof(SSSDelayDebugMonitor), "SSSDelayDebugMonitor") &&
                   ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRttShadowMonitor), "SSSRttShadowMonitor") &&
                   ProgramAssetUtility.IsProgramAssetReady(typeof(SSSMechanicalSyncTrigger), "SSSMechanicalSyncTrigger") &&
                   ProgramAssetUtility.IsProgramAssetReady(typeof(DirectionObject), "DirectionObject") &&
                   ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRuntimeVerificationSuite), "SSSRuntimeVerificationSuite");
        }

        private static bool SyncAllMonitors(SSSCore core, bool forceApply)
        {
            bool changed = false;
            changed |= SetupDelayMonitor(core, forceApply);
            changed |= SetupRttShadowMonitor(core, forceApply);
            changed |= SetupMechanicalTrigger(core, forceApply);
            changed |= SetupRuntimeSuite(core, forceApply);
            return changed;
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

        private static bool SetupDelayMonitor(SSSCore core, bool forceApply)
        {
            bool changed = false;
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
                changed = true;
            }
            else
            {
                uiText = rootObj.GetComponentInChildren<Text>(true);
            }

            RectTransform rootRect = rootObj.GetComponent<RectTransform>();
            Vector2 targetSize = new Vector2(960f, 440f);
            if (rootRect != null && rootRect.sizeDelta != targetSize)
            {
                rootRect.sizeDelta = targetSize;
                changed = true;
            }
            if (rootObj.GetComponent<GraphicRaycaster>() == null) { rootObj.AddComponent<GraphicRaycaster>(); changed = true; }
            if (rootObj.GetComponent<VRCUiShape>() == null) { rootObj.AddComponent<VRCUiShape>(); changed = true; }

            if (uiText != null)
            {
                RectTransform textRect = uiText.GetComponent<RectTransform>();
                Vector2 targetOffsetMin = new Vector2(16f, 64f);
                if (textRect != null && textRect.offsetMin != targetOffsetMin)
                {
                    textRect.offsetMin = targetOffsetMin;
                    changed = true;
                }
            }

            string[] legacyButtons = { "AutoRotateButton", "NextCaseButton", "ResetCaseButton" };
            foreach (string btnName in legacyButtons)
            {
                Transform legacyBtn = rootObj.transform.Find(btnName);
                if (legacyBtn != null)
                {
                    Undo.DestroyObjectImmediate(legacyBtn.gameObject);
                    changed = true;
                }
            }

            Image flashImage = EnsureFlashBox(rootObj.transform, "SyncFlashBox", new Vector2(-12f, -12f), ref changed);
            Image videoFlashImage = EnsureFlashBox(rootObj.transform, "VideoFlashBox", new Vector2(-56f, -12f), ref changed);
            EnsurePopCorrToggleButton(rootObj.transform, ref changed, out Button popToggleBtn, out Text popToggleTxt, out Image popToggleImg);

            SSSDelayDebugMonitor monitor = rootObj.GetComponent<SSSDelayDebugMonitor>();
            if (monitor == null) { monitor = rootObj.AddUdonSharpComponent<SSSDelayDebugMonitor>(); changed = true; }
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(monitor);
            if (backing != null && backing.SyncMethod != Networking.SyncType.None)
            {
                backing.SyncMethod = Networking.SyncType.None;
                changed = true;
            }
            if (popToggleBtn != null && backing != null)
            {
                UiEventWiringUtility.ConfigureButtonForUdon(popToggleBtn, backing, "OnTogglePopulationCorrectionClicked");
            }

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            bool propChanged = false;
            propChanged |= SetObjectRefIfChanged(so, "_sssCore", core);
            if (uiText != null) propChanged |= SetObjectRefIfChanged(so, "_debugText", uiText);
            if (flashImage != null) propChanged |= SetObjectRefIfChanged(so, "_syncFlashImage", flashImage);
            if (videoFlashImage != null) propChanged |= SetObjectRefIfChanged(so, "_videoFlashImage", videoFlashImage);
            if (popToggleBtn != null) propChanged |= SetObjectRefIfChanged(so, "_popCorrToggleButton", popToggleBtn);
            if (popToggleTxt != null) propChanged |= SetObjectRefIfChanged(so, "_popCorrToggleButtonText", popToggleTxt);
            if (popToggleImg != null) propChanged |= SetObjectRefIfChanged(so, "_popCorrToggleButtonImage", popToggleImg);
            if (propChanged || forceApply)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(monitor);
                EditorUtility.SetDirty(rootObj);
                changed |= propChanged;
            }
            else if (changed)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(monitor);
                EditorUtility.SetDirty(rootObj);
            }
            return changed;
        }

        private static void EnsurePopCorrToggleButton(Transform parent, ref bool changed, out Button btn, out Text label, out Image bg)
        {
            const string btnName = "PopCorrToggleButton";
            Transform trans = parent.Find(btnName);
            GameObject obj = trans != null ? trans.gameObject : new GameObject(btnName, typeof(RectTransform), typeof(Image), typeof(Button));
            if (trans == null)
            {
                obj.transform.SetParent(parent, false);
                changed = true;
            }

            RectTransform rt = obj.GetComponent<RectTransform>();
            if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.zero || rt.pivot != Vector2.zero ||
                rt.anchoredPosition != new Vector2(16f, 12f) || rt.sizeDelta != new Vector2(340f, 40f))
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                rt.anchoredPosition = new Vector2(16f, 12f);
                rt.sizeDelta = new Vector2(340f, 40f);
                changed = true;
            }

            bg = obj.GetComponent<Image>();
            if (bg == null) { bg = obj.AddComponent<Image>(); changed = true; }
            btn = obj.GetComponent<Button>();
            if (btn == null) { btn = obj.AddComponent<Button>(); changed = true; }

            Transform labelTrans = obj.transform.Find("Text");
            GameObject labelObj = labelTrans != null ? labelTrans.gameObject : new GameObject("Text", typeof(RectTransform), typeof(Text));
            if (labelTrans == null)
            {
                labelObj.transform.SetParent(obj.transform, false);
                changed = true;
            }

            RectTransform lrt = labelObj.GetComponent<RectTransform>();
            if (lrt.anchorMin != Vector2.zero || lrt.anchorMax != Vector2.one || lrt.offsetMin != Vector2.zero || lrt.offsetMax != Vector2.zero)
            {
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;
                changed = true;
            }

            label = labelObj.GetComponent<Text>();
            if (label == null) { label = labelObj.AddComponent<Text>(); changed = true; }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font != null && label.font == null) label.font = font;
            if (label.fontSize != 18) { label.fontSize = 18; changed = true; }
            if (label.alignment != TextAnchor.MiddleCenter) { label.alignment = TextAnchor.MiddleCenter; changed = true; }
            if (label.color != Color.white) { label.color = Color.white; changed = true; }
            if (string.IsNullOrEmpty(label.text)) { label.text = "人数補正: OFF (クリックでON)"; changed = true; }
        }

        private static Image EnsureFlashBox(Transform parent, string name, Vector2 anchoredPos, ref bool changed)
        {
            Transform trans = parent.Find(name);
            GameObject obj = trans != null ? trans.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (trans == null)
            {
                obj.transform.SetParent(parent, false);
                changed = true;
            }
            RectTransform rt = obj.GetComponent<RectTransform>();
            if (rt.anchorMin != Vector2.one || rt.anchorMax != Vector2.one || rt.pivot != Vector2.one ||
                rt.anchoredPosition != anchoredPos || rt.sizeDelta != new Vector2(36f, 36f))
            {
                rt.anchorMin = Vector2.one;
                rt.anchorMax = Vector2.one;
                rt.pivot = Vector2.one;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = new Vector2(36f, 36f);
                changed = true;
            }
            Image img = obj.GetComponent<Image>();
            Color idleColor = new Color(0.22f, 0.24f, 0.28f, 0.85f);
            if (img != null && img.color != idleColor)
            {
                img.color = idleColor;
                changed = true;
            }
            return img;
        }

        private static bool SetupRttShadowMonitor(SSSCore core, bool forceApply)
        {
            bool changed = false;
            SSSRttShadowMonitor existing = Object.FindObjectOfType<SSSRttShadowMonitor>(true);
            GameObject rootObj = existing != null ? existing.gameObject : GameObject.Find(RttShadowObjectName);
            if (rootObj == null)
            {
                rootObj = new GameObject(RttShadowObjectName);
                Undo.RegisterCreatedObjectUndo(rootObj, "Create SSS RTT Shadow Monitor");
                changed = true;
            }

            SSSRttShadowMonitor monitor = rootObj.GetComponent<SSSRttShadowMonitor>();
            if (monitor == null) { monitor = rootObj.AddUdonSharpComponent<SSSRttShadowMonitor>(); changed = true; }
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(monitor);
            if (backing != null && backing.SyncMethod != Networking.SyncType.None)
            {
                backing.SyncMethod = Networking.SyncType.None;
                changed = true;
            }

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            bool propChanged = SetObjectRefIfChanged(so, "_sssCore", core);
            if (propChanged || forceApply)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(monitor);
                EditorUtility.SetDirty(rootObj);
                changed |= propChanged;
            }
            else if (changed)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(monitor);
                EditorUtility.SetDirty(rootObj);
            }
            return changed;
        }

        private static bool SetupMechanicalTrigger(SSSCore core, bool forceApply)
        {
            bool changed = false;
            GameObject dirObjGO = GameObject.Find(CalibrationDirectionName);
            if (dirObjGO == null)
            {
                dirObjGO = new GameObject(CalibrationDirectionName);
                Undo.RegisterCreatedObjectUndo(dirObjGO, "Create Sync Calibration Direction");
                changed = true;
            }
            DirectionObject dirObj = dirObjGO.GetComponent<DirectionObject>();
            if (dirObj == null) { dirObj = dirObjGO.AddUdonSharpComponent<DirectionObject>(); changed = true; }
            var dirBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(dirObj);
            if (dirBacking != null && dirBacking.SyncMethod != Networking.SyncType.None)
            {
                dirBacking.SyncMethod = Networking.SyncType.None;
                changed = true;
            }

            SerializedObject dirSO = new SerializedObject(dirObj);
            dirSO.Update();
            bool dirPropChanged = false;
            dirPropChanged |= SetStringIfChanged(dirSO, "DirectionName", "[Test] Sync Calibration (All-Intra 60fps)");
            dirPropChanged |= SetBoolIfChanged(dirSO, "PlayForPerformer", false);
            if (dirPropChanged || forceApply)
            {
                dirSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(dirObj);
                changed |= dirPropChanged;
            }

            SSSMechanicalSyncTrigger existing = Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true);
            GameObject trigGO = existing != null ? existing.gameObject : GameObject.Find(TriggerObjectName);
            if (trigGO == null)
            {
                trigGO = new GameObject(TriggerObjectName);
                Undo.RegisterCreatedObjectUndo(trigGO, "Create SSS Mechanical Sync Trigger");
                changed = true;
            }
            SSSMechanicalSyncTrigger trigger = trigGO.GetComponent<SSSMechanicalSyncTrigger>();
            if (trigger == null) { trigger = trigGO.AddUdonSharpComponent<SSSMechanicalSyncTrigger>(); changed = true; }
            var trigBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(trigger);
            if (trigBacking != null && trigBacking.SyncMethod != Networking.SyncType.None)
            {
                trigBacking.SyncMethod = Networking.SyncType.None;
                changed = true;
            }

            SerializedObject trigSO = new SerializedObject(trigger);
            trigSO.Update();
            bool trigPropChanged = false;
            trigPropChanged |= SetObjectRefIfChanged(trigSO, "_sssCore", core);
            trigPropChanged |= SetObjectRefIfChanged(trigSO, "_targetDirection", dirObj);
            if (trigPropChanged || forceApply)
            {
                trigSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(trigger);
                changed |= trigPropChanged;
            }
            return changed;
        }

        private static bool SetupRuntimeSuite(SSSCore core, bool forceApply)
        {
            bool changed = false;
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
                changed = true;
            }
            else
            {
                uiText = root.GetComponentInChildren<Text>(true);
            }

            SSSRuntimeVerificationSuite suite = root.GetComponent<SSSRuntimeVerificationSuite>();
            if (suite == null) { suite = root.AddUdonSharpComponent<SSSRuntimeVerificationSuite>(); changed = true; }
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(suite);
            if (backing != null && backing.SyncMethod != Networking.SyncType.None)
            {
                backing.SyncMethod = Networking.SyncType.None;
                changed = true;
            }

            SerializedObject so = new SerializedObject(suite);
            so.Update();
            bool propChanged = false;
            propChanged |= SetObjectRefIfChanged(so, "_sssCore", core);
            if (uiText != null) propChanged |= SetObjectRefIfChanged(so, "_overlayText", uiText);
            if (propChanged || forceApply)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(suite);
                EditorUtility.SetDirty(root);
                changed |= propChanged;
            }
            return changed;
        }

        private static bool SetObjectRefIfChanged(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || prop.objectReferenceValue == value) return false;
            prop.objectReferenceValue = value;
            return true;
        }

        private static bool SetStringIfChanged(SerializedObject so, string propName, string value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || prop.stringValue == value) return false;
            prop.stringValue = value;
            return true;
        }

        private static bool SetBoolIfChanged(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || prop.boolValue == value) return false;
            prop.boolValue = value;
            return true;
        }
    }
}
