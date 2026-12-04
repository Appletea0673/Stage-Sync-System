using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    public static class SSSRuntimeVerificationSuite_Editor
    {
        [MenuItem("Tools/Stage Sync System/Create Runtime Verification Suite in Scene")]
        public static void CreateInScene()
        {
            SSSRuntimeVerificationSuite existing = Object.FindObjectOfType<SSSRuntimeVerificationSuite>(true);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[Stage Sync System] SSSRuntimeVerificationSuite already exists in scene.");
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            GameObject root = new GameObject("SSS Runtime Verification Suite");
            SSSRuntimeVerificationSuite suite = root.AddUdonSharpComponent<SSSRuntimeVerificationSuite>();
            var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(suite);
            if (udon != null) udon.SyncMethod = Networking.SyncType.None;

            GameObject canvasGO = new GameObject("Canvas");
            canvasGO.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform canvasRect = canvasGO.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(900f, 360f);
            canvasRect.localScale = Vector3.one * 0.002f;

            GameObject textGO = new GameObject("ReportText");
            textGO.transform.SetParent(canvasGO.transform, false);
            Text txt = textGO.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            txt.fontSize = 20;
            txt.color = Color.white;
            txt.text = "[SSS-RT-SUMMARY] Waiting for stage lifecycle...";
            RectTransform txtRect = txt.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            SerializedObject so = new SerializedObject(suite);
            so.Update();
            so.FindProperty("_sssCore").objectReferenceValue = core;
            so.FindProperty("_overlayText").objectReferenceValue = txt;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(suite);

            Selection.activeGameObject = root;
            Debug.Log("[Stage Sync System] Created SSSRuntimeVerificationSuite in scene.");
        }
    }
}
