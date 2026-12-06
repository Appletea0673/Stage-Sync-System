using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// メンテナンス用オプトインツール。
    /// 自動実行・ドメインリロード実行・ビルド時実行は一切行わない。
    /// </summary>
    public static class AssetHealthMaintenance
    {
        private const string MainPrefabPath = "Assets/Appletea's Item/Stage Sync System/v3.0/Stage Sync System.prefab";

        [MenuItem("Tools/Stage Sync System/Maintenance/Repair Missing UdonSharp Program Assets")]
        public static void RepairMissingProgramAssetsMenu()
        {
            int created = ProgramAssetUtility.RepairMissingProgramAssets();
            Debug.Log($"[Stage Sync System] UdonSharpProgramAsset 修復を完了しました（新規生成: {created} 件）。");
        }

        [MenuItem("Tools/Stage Sync System/Maintenance/Revert Stale Layout Overrides on Open Scene (Opt-In)")]
        public static void RevertStaleLayoutOverridesOnOpenScene()
        {
            DirectionController dirController = Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            Transform delayCalc = dirController.transform.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation");
            if (delayCalc == null)
            {
                Debug.LogWarning("[Stage Sync System] Delay Calculation が見つかりません。");
                return;
            }

            string[] targetNames =
            {
                "BeaconAssignmentSection", "Slot", "SlotCard_0", "SlotCard_1", "SlotCard_2",
                "PlayerList", "PlayerRow_0", "PlayerRow_1", "PlayerRow_2", "PlayerRow_3",
                "PlayerRow_4", "PlayerRow_5", "PlayerRow_6", "PlayerRow_7"
            };
            string[] props = { "m_SizeDelta", "m_AnchorMin", "m_AnchorMax", "m_AnchoredPosition" };

            int reverted = 0;
            foreach (string name in targetNames)
            {
                Transform t = HierarchyFindUtility.FindDescendantByName(delayCalc, name);
                if (t == null) continue;
                RectTransform rt = t.GetComponent<RectTransform>();
                if (rt == null || !PrefabUtility.IsPartOfPrefabInstance(rt)) continue;

                SerializedObject so = new SerializedObject(rt);
                foreach (string propName in props)
                {
                    SerializedProperty prop = so.FindProperty(propName);
                    if (prop != null && prop.prefabOverride)
                    {
                        PrefabUtility.RevertPropertyOverride(prop, InteractionMode.UserAction);
                        reverted++;
                    }
                }
            }

            if (reverted > 0)
            {
                EditorSceneManager.MarkSceneDirty(dirController.gameObject.scene);
            }
            Debug.Log($"[Stage Sync System] シーン上の古い Layout オーバーライドを {reverted} 件 Revert しました。");
        }

        [MenuItem("Tools/Stage Sync System/Maintenance/Harden Beacon Layout & Unify Delay Layers in Prefab (Opt-In)")]
        public static void HardenBeaconLayoutAndUnifyLayersInPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(MainPrefabPath);
            if (root == null)
            {
                Debug.LogWarning($"[Stage Sync System] Prefab を読み込めませんでした: {MainPrefabPath}");
                return;
            }

            try
            {
                Transform canvasTrans = root.transform.Find("UI/Canvas");
                int targetLayer = canvasTrans != null ? canvasTrans.gameObject.layer : 13;

                Transform delayCalc = root.transform.Find("UI/Canvas/Panel/Settings Menu/Delay Calculation");
                if (delayCalc != null)
                {
                    UnifyLayerRecursive(delayCalc, targetLayer);

                    EnsureLayoutElementHeight(HierarchyFindUtility.FindDescendantByName(delayCalc, "Slot"), 200f);
                    for (int s = 0; s < 3; s++)
                    {
                        EnsureLayoutElementHeight(HierarchyFindUtility.FindDescendantByName(delayCalc, $"SlotCard_{s}"), 60f);
                    }
                    EnsureLayoutElementHeight(HierarchyFindUtility.FindDescendantByName(delayCalc, "PlayerList"), 400f);
                    for (int r = 0; r < 8; r++)
                    {
                        EnsureLayoutElementHeight(HierarchyFindUtility.FindDescendantByName(delayCalc, $"PlayerRow_{r}"), 48f);
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, MainPrefabPath);
                Debug.Log($"[Stage Sync System] Prefab の Beacon LayoutElement 明示化と Delay Calculation レイヤー統一 (Layer={targetLayer}) を完了しました。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Tools/Stage Sync System/Maintenance/Audit Large Assets & Package Boundaries")]
        public static void AuditLargeAssetsAndPackageBoundaries()
        {
            string[] paths =
            {
                MainPrefabPath,
                "Assets/Appletea's Item/Stage Sync System/v3.0/Demo Direction/Timing Test/TimeLine and Animation/Timing Test.playable",
                "Assets/Appletea's Item/Stage Sync System/v3.0/Sample Directions.prefab"
            };
            foreach (string p in paths)
            {
                if (File.Exists(p))
                {
                    long bytes = new FileInfo(p).Length;
                    Debug.Log($"[SSS-Audit] {p}: {bytes / 1024.0:F1} KB");
                }
            }
        }

        private static void UnifyLayerRecursive(Transform t, int layer)
        {
            if (t == null) return;
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
            {
                UnifyLayerRecursive(t.GetChild(i), layer);
            }
        }

        private static void EnsureLayoutElementHeight(Transform t, float height)
        {
            if (t == null) return;
            LayoutElement le = t.GetComponent<LayoutElement>();
            if (le == null) le = t.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
        }
    }
}
