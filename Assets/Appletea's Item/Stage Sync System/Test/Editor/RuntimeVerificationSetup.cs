using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// ランタイム検証スイート（SSSRuntimeVerificationSuite）の明示的セットアップ／除去メニュー。
    /// InitializeOnLoad によるシーン自動変更は行わない。
    /// </summary>
    public static class RuntimeVerificationSetup
    {
        private const string SuiteObjectName = "SSS Runtime Verification Suite";
        private const string SuitePrefabPath = "Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSRuntimeVerificationSuite.prefab";

        [MenuItem("Tools/Stage Sync System/Test/Setup Runtime Verification Suite")]
        public static void SetupMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRuntimeVerificationSuite), "SSSRuntimeVerificationSuite"))
            {
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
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
            if (suite == null)
            {
                suite = root.AddUdonSharpComponent<SSSRuntimeVerificationSuite>();
            }
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(suite);
            if (backing != null)
            {
                backing.SyncMethod = Networking.SyncType.None;
            }

            SerializedObject so = new SerializedObject(suite);
            so.Update();
            SerializedProperty coreProp = so.FindProperty("_sssCore");
            if (core != null && coreProp != null) coreProp.objectReferenceValue = core;
            SerializedProperty textProp = so.FindProperty("_overlayText");
            if (uiText != null && textProp != null) textProp.objectReferenceValue = uiText;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(suite);

            if (root.scene.IsValid()) EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[Stage Sync System] SSSRuntimeVerificationSuite をセットアップしました。");
        }

        [MenuItem("Tools/Stage Sync System/Test/Remove Runtime Verification Suite")]
        public static void RemoveMenu()
        {
            SSSRuntimeVerificationSuite existing = Object.FindObjectOfType<SSSRuntimeVerificationSuite>(true);
            GameObject target = existing != null ? existing.gameObject : GameObject.Find(SuiteObjectName);
            if (target != null)
            {
                string targetName = target.name;
                Undo.DestroyObjectImmediate(target);
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[Stage Sync System] Scene から '{targetName}' を削除しました。");
            }
            else
            {
                Debug.Log($"[Stage Sync System] Scene 上に '{SuiteObjectName}' は存在しません。");
            }
        }
    }
}
