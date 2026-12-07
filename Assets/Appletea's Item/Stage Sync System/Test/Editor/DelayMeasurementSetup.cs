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
    /// 遅延測定 HUD（SSSDelayDebugMonitor）の明示的セットアップ／除去メニュー。
    /// InitializeOnLoad によるシーン自動変更は行わない。
    /// </summary>
    public static class DelayMeasurementSetup
    {
        private const string MonitorObjectName = "[Debug] SSS Delay Monitor";
        private const string MonitorPrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSDelayDebugMonitor.prefab";

        [MenuItem("Tools/Stage Sync System/Test/Setup Delay Measurement HUD")]
        public static void SetupMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSDelayDebugMonitor), "SSSDelayDebugMonitor"))
            {
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null)
            {
                Debug.LogWarning("[SSSDelayDebugMonitor] シーン内に SSSCore が見つかりません。");
                return;
            }

            GameObject rootObj = TestCanvasSetupUtility.InstantiateOrCreateWorldCanvas(
                MonitorObjectName,
                MonitorPrefabPath,
                new Vector3(1.15f, 1.15f, 0.2f),
                new Vector2(960f, 500f),
                0.0012f,
                "<b>[SSS Delay HUD]</b>\nWaiting for runtime initialization...",
                out Text uiText
            );

            RectTransform rootRect = rootObj.GetComponent<RectTransform>();
            if (rootRect != null) rootRect.sizeDelta = new Vector2(960f, 500f);
            if (rootObj.GetComponent<GraphicRaycaster>() == null) rootObj.AddComponent<GraphicRaycaster>();
            if (rootObj.GetComponent<VRCUiShape>() == null) rootObj.AddComponent<VRCUiShape>();

            if (uiText != null)
            {
                RectTransform textRect = uiText.GetComponent<RectTransform>();
                if (textRect != null) textRect.offsetMin = new Vector2(16f, 56f);
            }

            Transform flashTrans = rootObj.transform.Find("SyncFlashBox");
            GameObject flashObj = flashTrans != null ? flashTrans.gameObject : new GameObject("SyncFlashBox", typeof(RectTransform), typeof(Image));
            if (flashTrans == null) flashObj.transform.SetParent(rootObj.transform, false);
            RectTransform flashRect = flashObj.GetComponent<RectTransform>();
            flashRect.anchorMin = new Vector2(1f, 1f);
            flashRect.anchorMax = new Vector2(1f, 1f);
            flashRect.pivot = new Vector2(1f, 1f);
            flashRect.anchoredPosition = new Vector2(-12f, -12f);
            flashRect.sizeDelta = new Vector2(36f, 36f);
            Image flashImage = flashObj.GetComponent<Image>();
            if (flashImage != null) flashImage.color = new Color(0.22f, 0.24f, 0.28f, 0.85f);

            Transform vFlashTrans = rootObj.transform.Find("VideoFlashBox");
            GameObject vFlashObj = vFlashTrans != null ? vFlashTrans.gameObject : new GameObject("VideoFlashBox", typeof(RectTransform), typeof(Image));
            if (vFlashTrans == null) vFlashObj.transform.SetParent(rootObj.transform, false);
            RectTransform vFlashRect = vFlashObj.GetComponent<RectTransform>();
            vFlashRect.anchorMin = new Vector2(1f, 1f);
            vFlashRect.anchorMax = new Vector2(1f, 1f);
            vFlashRect.pivot = new Vector2(1f, 1f);
            vFlashRect.anchoredPosition = new Vector2(-56f, -12f);
            vFlashRect.sizeDelta = new Vector2(36f, 36f);
            Image videoFlashImage = vFlashObj.GetComponent<Image>();
            if (videoFlashImage != null) videoFlashImage.color = new Color(0.22f, 0.24f, 0.28f, 0.85f);

            SSSDelayDebugMonitor monitor = rootObj.GetComponent<SSSDelayDebugMonitor>();
            if (monitor == null)
            {
                monitor = rootObj.AddUdonSharpComponent<SSSDelayDebugMonitor>();
            }
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(monitor);
            if (backing != null)
            {
                backing.SyncMethod = Networking.SyncType.Manual;
            }

            Button autoBtn = EnsureHudButton(rootObj.transform, "AutoRotateButton", "Auto: ON", new Vector2(16f, 12f), new Vector2(150f, 36f), out Text autoBtnText);
            Button nextBtn = EnsureHudButton(rootObj.transform, "NextCaseButton", "Next Case", new Vector2(178f, 12f), new Vector2(150f, 36f), out _);
            Button resetBtn = EnsureHudButton(rootObj.transform, "ResetCaseButton", "Reset (1/3)", new Vector2(340f, 12f), new Vector2(150f, 36f), out _);

            if (backing != null)
            {
                UiEventWiringUtility.ConfigureButtonForUdon(autoBtn, backing, "OnToggleAutoRotateClicked");
                UiEventWiringUtility.ConfigureButtonForUdon(nextBtn, backing, "OnNextTestCaseClicked");
                UiEventWiringUtility.ConfigureButtonForUdon(resetBtn, backing, "OnResetTestCaseClicked");
            }

            SSSMechanicalSyncTrigger mechTrigger = Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true);

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            so.FindProperty("_sssCore").objectReferenceValue = core;
            if (mechTrigger != null) so.FindProperty("_mechanicalTrigger").objectReferenceValue = mechTrigger;
            if (uiText != null) so.FindProperty("_debugText").objectReferenceValue = uiText;
            if (flashImage != null) so.FindProperty("_syncFlashImage").objectReferenceValue = flashImage;
            if (videoFlashImage != null) so.FindProperty("_videoFlashImage").objectReferenceValue = videoFlashImage;
            if (autoBtnText != null) so.FindProperty("_autoRotateButtonText").objectReferenceValue = autoBtnText;
            if (nextBtn != null) so.FindProperty("_nextCaseButton").objectReferenceValue = nextBtn;
            if (resetBtn != null) so.FindProperty("_resetCaseButton").objectReferenceValue = resetBtn;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(monitor);

            EditorUtility.SetDirty(rootObj);
            if (rootObj.scene.IsValid()) EditorSceneManager.MarkSceneDirty(rootObj.scene);
            Selection.activeGameObject = rootObj;
            Debug.Log($"[SSSDelayDebugMonitor] '{MonitorObjectName}' をセットアップし、SSSCore へ接続しました。");
        }

        [MenuItem("Tools/Stage Sync System/Test/Remove Delay Measurement HUD")]
        public static void RemoveMenu()
        {
            SSSDelayDebugMonitor existing = Object.FindObjectOfType<SSSDelayDebugMonitor>(true);
            GameObject target = existing != null ? existing.gameObject : GameObject.Find(MonitorObjectName);
            if (target != null)
            {
                string targetName = target.name;
                Undo.DestroyObjectImmediate(target);
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[SSSDelayDebugMonitor] Scene から '{targetName}' を削除しました。");
            }
            else
            {
                Debug.Log($"[SSSDelayDebugMonitor] Scene 上に '{MonitorObjectName}' は存在しません。");
            }
        }

        private static Button EnsureHudButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, out Text labelText)
        {
            Transform existing = parent.Find(name);
            GameObject btnGO = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            if (existing == null) btnGO.transform.SetParent(parent, false);

            RectTransform rt = btnGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnGO.GetComponent<Image>();
            if (img != null) img.color = new Color(0.18f, 0.24f, 0.34f, 0.95f);

            Transform txtTrans = btnGO.transform.Find("Text");
            GameObject txtGO = txtTrans != null ? txtTrans.gameObject : new GameObject("Text", typeof(RectTransform), typeof(Text));
            if (txtTrans == null) txtGO.transform.SetParent(btnGO.transform, false);

            RectTransform txtRt = txtGO.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            labelText = txtGO.GetComponent<Text>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font != null) labelText.font = font;
            labelText.fontSize = 18;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = Color.white;
            labelText.text = label;

            return btnGO.GetComponent<Button>();
        }
    }
}
