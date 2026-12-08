using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Phase 0 + No.22 RTT 独立シャドウモード（SSSRttShadowMonitor）のセットアップ／除去メニュー。
    /// </summary>
    public static class RttShadowSetup
    {
        private const string ShadowObjectName = "[Debug] SSS RTT Shadow Monitor";

        [MenuItem("Tools/Stage Sync System/Test/Setup RTT Shadow Monitor")]
        public static void SetupMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRttShadowMonitor), "SSSRttShadowMonitor"))
            {
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null)
            {
                Debug.LogWarning("[SSSRttShadowMonitor] シーン内に SSSCore が見つかりません。");
                return;
            }

            SSSRttShadowMonitor existing = Object.FindObjectOfType<SSSRttShadowMonitor>(true);
            GameObject rootObj = existing != null ? existing.gameObject : GameObject.Find(ShadowObjectName);
            if (rootObj == null)
            {
                rootObj = new GameObject(ShadowObjectName);
            }

            SSSRttShadowMonitor monitor = rootObj.GetComponent<SSSRttShadowMonitor>();
            if (monitor == null)
            {
                monitor = rootObj.AddUdonSharpComponent<SSSRttShadowMonitor>();
            }

            SerializedObject so = new SerializedObject(monitor);
            so.Update();
            so.FindProperty("_sssCore").objectReferenceValue = core;
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(monitor);

            EditorUtility.SetDirty(rootObj);
            if (rootObj.scene.IsValid()) EditorSceneManager.MarkSceneDirty(rootObj.scene);
            Selection.activeGameObject = rootObj;
            Debug.Log($"[SSSRttShadowMonitor] '{ShadowObjectName}' をセットアップし、SSSCore へ接続しました。");
        }

        [MenuItem("Tools/Stage Sync System/Test/Remove RTT Shadow Monitor")]
        public static void RemoveMenu()
        {
            SSSRttShadowMonitor existing = Object.FindObjectOfType<SSSRttShadowMonitor>(true);
            GameObject target = existing != null ? existing.gameObject : GameObject.Find(ShadowObjectName);
            if (target != null)
            {
                string targetName = target.name;
                Undo.DestroyObjectImmediate(target);
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[SSSRttShadowMonitor] Scene から '{targetName}' を削除しました。");
            }
            else
            {
                Debug.Log($"[SSSRttShadowMonitor] Scene 上に '{ShadowObjectName}' は存在しません。");
            }
        }
    }
}
