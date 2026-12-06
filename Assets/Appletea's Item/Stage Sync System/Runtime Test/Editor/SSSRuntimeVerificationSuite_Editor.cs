using System.IO;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    [InitializeOnLoad]
    public static class SSSRuntimeVerificationSuite_Editor
    {
        static SSSRuntimeVerificationSuite_Editor()
        {
            EditorApplication.delayCall += EnsureProgramAssetOnLoad;
        }

        private static void EnsureProgramAssetOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EnsureProgramAssetReady(triggerCompile: false);
        }

        internal static bool EnsureProgramAssetReady(bool triggerCompile = true)
        {
            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSRuntimeVerificationSuite));
            if (programAsset == null)
            {
                string[] guids = AssetDatabase.FindAssets("SSSRuntimeVerificationSuite t:MonoScript");
                MonoScript targetScript = null;
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (ms != null && ms.GetClass() == typeof(SSSRuntimeVerificationSuite))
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
                    if (triggerCompile)
                    {
                        UdonSharpProgramAsset.CompileAllCsPrograms(true);
                    }
                    return false;
                }
            }

            if (UdonSharpProgramAsset.AnyUdonSharpScriptHasError())
            {
                return false;
            }

            if (programAsset.ScriptVersion < UdonSharpProgramVersion.CurrentVersion ||
                programAsset.CompiledVersion < UdonSharpProgramVersion.CurrentVersion)
            {
                if (triggerCompile)
                {
                    UdonSharpProgramAsset.CompileAllCsPrograms(true);
                }
                return false;
            }

            return true;
        }

        [MenuItem("Tools/Stage Sync System/Create Runtime Verification Suite in Scene")]
        public static void CreateInScene()
        {
            if (!EnsureProgramAssetReady(triggerCompile: true))
            {
                Debug.Log("[Stage Sync System] SSSRuntimeVerificationSuite の UdonSharp プログラムをコンパイル中です。完了後に自動でシーンへ配置します...");
                EditorApplication.delayCall += DeferredCreateInScene;
                return;
            }

            CreateOrRepairInScene();
        }

        private static void DeferredCreateInScene()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += DeferredCreateInScene;
                return;
            }

            if (!EnsureProgramAssetReady(triggerCompile: false))
            {
                Debug.LogWarning("[Stage Sync System] SSSRuntimeVerificationSuite の UdonSharp コンパイルが完了していません。Console にエラーがないか確認し、再実行してください。");
                return;
            }

            CreateOrRepairInScene();
        }

        private static void CreateOrRepairInScene()
        {
            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSRuntimeVerificationSuite));
            if (programAsset == null)
            {
                Debug.LogError("[Stage Sync System] SSSRuntimeVerificationSuite の UdonSharpProgramAsset が見つかりません。");
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            SSSRuntimeVerificationSuite existing = Object.FindObjectOfType<SSSRuntimeVerificationSuite>(true);
            if (existing != null)
            {
                var existingUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(existing);
                if (existingUdon != null)
                {
                    if (existingUdon.programSource == null)
                    {
                        existingUdon.programSource = programAsset;
                    }
                    existingUdon.SyncMethod = Networking.SyncType.None;
                }

                SerializedObject existingSO = new SerializedObject(existing);
                existingSO.Update();
                if (existingSO.FindProperty("_sssCore").objectReferenceValue == null && core != null)
                {
                    existingSO.FindProperty("_sssCore").objectReferenceValue = core;
                }
                if (existingSO.FindProperty("_overlayText").objectReferenceValue == null)
                {
                    Text existingTxt = existing.GetComponentInChildren<Text>(true);
                    if (existingTxt != null) existingSO.FindProperty("_overlayText").objectReferenceValue = existingTxt;
                }
                existingSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(existing);
                if (existing.gameObject.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
                }

                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[Stage Sync System] SSSRuntimeVerificationSuite already exists in scene (verified & rebound).");
                return;
            }

            GameObject root = new GameObject("SSS Runtime Verification Suite");
            SSSRuntimeVerificationSuite suite = root.AddUdonSharpComponent<SSSRuntimeVerificationSuite>();
            var udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(suite);
            if (udon != null)
            {
                if (udon.programSource == null) udon.programSource = programAsset;
                udon.SyncMethod = Networking.SyncType.None;
            }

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
            txt.text = "[SSS-RT] Waiting for Start()...";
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

            if (root.scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(root.scene);
            }

            Selection.activeGameObject = root;
            Debug.Log("[Stage Sync System] Created SSSRuntimeVerificationSuite in scene.");
        }
    }
}
