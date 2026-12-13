using System;
using System.Collections.Generic;
using System.IO;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// 配布用 UnityPackage エクスポートおよび Prefab 内の作者環境固有の演出キャッシュ除去ユーティリティ。
    /// Test/ フォルダを除外し、v3.0 / v3.1 等のバージョンフォルダを自動検出して動作します。
    /// </summary>
    public static class PackageExporter
    {
        private const string SystemRootPath = "Assets/Appletea's Item/Stage Sync System";
        private const string MainPlaylistContentPath = "UI/Canvas/Panel/Playlist Menu/Scroll View/Scroll View/Viewport/Content";
        private const string PerformerPlaylistContentPath = "Performer Portable UI/Canvas/Panel/StandbyPanel/Scroll View/Viewport/Content";
        private const string ManualSortContentPath = "UI/Canvas/Panel/Settings Menu/Direction Sort/ManualSortDrawer/SortScrollView/Viewport/Content";

        [MenuItem("Tools/Stage Sync System/Maintenance/Sanitize Prefab for Distribution (Clear Baked Directions)")]
        public static void SanitizePrefabForDistributionMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string versionFolder = ResolveVersionFolderPath();
            if (string.IsNullOrEmpty(versionFolder))
            {
                Debug.LogError("[PackageExporter] Stage Sync System.prefab が見つかりません。");
                return;
            }

            string prefabPath = $"{versionFolder}/Stage Sync System.prefab";
            if (!SanitizePrefab(prefabPath))
            {
                Debug.LogWarning("[PackageExporter] Prefab のクリーンアップをスキップまたは失敗しました。");
                return;
            }

            Debug.Log($"[PackageExporter] 配布用に Prefab をクリーンアップしました: {prefabPath}");
        }

        [MenuItem("Tools/Stage Sync System/Export/Export UnityPackage (Exclude Test)")]
        public static void ExportUnityPackageMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string versionFolder = ResolveVersionFolderPath();
            if (string.IsNullOrEmpty(versionFolder))
            {
                EditorUtility.DisplayDialog("Export Error", "Stage Sync System.prefab が見つかりません。", "OK");
                return;
            }

            string prefabPath = $"{versionFolder}/Stage Sync System.prefab";
            if (HasBakedDirectionsInPrefab(prefabPath))
            {
                bool shouldSanitize = EditorUtility.DisplayDialog(
                    "配布用 Prefab クリーンアップ確認",
                    "Stage Sync System.prefab 内にテスト/作者環境用の演出ボタンやソート項目が焼き込まれています。\n" +
                    "エクスポート前に Prefab 内の焼き込みデータをクリーンアップしますか？（推奨）",
                    "クリーンアップしてエクスポート",
                    "そのままエクスポート"
                );
                if (shouldSanitize)
                {
                    SanitizePrefab(prefabPath);
                }
            }

            string versionName = Path.GetFileName(versionFolder);
            string defaultFileName = $"StageSyncSystem_{versionName}.unitypackage";
            string savePath = EditorUtility.SaveFilePanel(
                "Export Stage Sync System UnityPackage (Exclude Test)",
                "",
                defaultFileName,
                "unitypackage"
            );
            if (string.IsNullOrEmpty(savePath)) return;

            string[] assetPaths = CollectExportAssetPaths(versionFolder);
            if (assetPaths.Length == 0)
            {
                EditorUtility.DisplayDialog("Export Error", "エクスポート対象のアセットが見つかりませんでした。", "OK");
                return;
            }

            AssetDatabase.ExportPackage(assetPaths, savePath, ExportPackageOptions.Default);
            Debug.Log($"[PackageExporter] UnityPackage をエクスポートしました ({assetPaths.Length} assets, Test除外): {savePath}");
            EditorUtility.RevealInFinder(savePath);
        }

        internal static string ResolveVersionFolderPath()
        {
            string[] guids = AssetDatabase.FindAssets("Stage Sync System t:Prefab", new[] { SystemRootPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (path.EndsWith("/Stage Sync System.prefab", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("/Test/"))
                {
                    return Path.GetDirectoryName(path).Replace('\\', '/');
                }
            }
            return null;
        }

        internal static string[] CollectExportAssetPaths(string versionFolder)
        {
            string[] guids = AssetDatabase.FindAssets("", new[] { versionFolder });
            List<string> results = new List<string>(guids.Length);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(path)) continue;
                if (path.Contains("/Test/") || path.EndsWith("/Test", StringComparison.OrdinalIgnoreCase)) continue;
                if (AssetDatabase.IsValidFolder(path)) continue;
                if (seen.Add(path))
                {
                    results.Add(path);
                }
            }
            return results.ToArray();
        }

        private static bool HasBakedDirectionsInPrefab(string prefabPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return false;
            try
            {
                Transform mainContent = root.transform.Find(MainPlaylistContentPath);
                if (mainContent != null && mainContent.childCount > 1) return true;

                Transform perfContent = root.transform.Find(PerformerPlaylistContentPath);
                if (perfContent != null && perfContent.childCount > 1) return true;

                Transform sortContent = root.transform.Find(ManualSortContentPath);
                if (sortContent != null && sortContent.childCount > 2) return true;

                SSSCore core = root.GetComponentInChildren<SSSCore>(true);
                if (core != null && core.Directions != null && core.Directions.Length > 0) return true;

                return false;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool SanitizePrefab(string prefabPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return false;
            try
            {
                SanitizeDirectionSWContent(root.transform.Find(MainPlaylistContentPath));
                SanitizeDirectionSWContent(root.transform.Find(PerformerPlaylistContentPath));
                SanitizeManualSortContent(root.transform.Find(ManualSortContentPath));

                SSSCore core = root.GetComponentInChildren<SSSCore>(true);
                if (core != null)
                {
                    SerializedObject coreSO = new SerializedObject(core);
                    coreSO.Update();
                    SerializedProperty dirs = coreSO.FindProperty("_directions");
                    if (dirs != null) dirs.arraySize = 0;
                    SerializedProperty yama = coreSO.FindProperty("YamaPlayer_controller");
                    if (yama != null) yama.objectReferenceValue = null;
                    SerializedProperty iwa = coreSO.FindProperty("Iwasync_core");
                    if (iwa != null) iwa.objectReferenceValue = null;
                    coreSO.ApplyModifiedPropertiesWithoutUndo();
                    UdonSharpEditorUtility.CopyProxyToUdon(core);
                }

                SSSUIController ui = root.GetComponentInChildren<SSSUIController>(true);
                if (ui != null)
                {
                    SerializedObject uiSO = new SerializedObject(ui);
                    uiSO.Update();
                    SerializedProperty sws = uiSO.FindProperty("_directionSWs");
                    if (sws != null) sws.arraySize = 0;
                    uiSO.ApplyModifiedPropertiesWithoutUndo();
                    UdonSharpEditorUtility.CopyProxyToUdon(ui);
                }

                SSSPerformerUIController perfUI = root.GetComponentInChildren<SSSPerformerUIController>(true);
                if (perfUI != null)
                {
                    SerializedObject perfSO = new SerializedObject(perfUI);
                    perfSO.Update();
                    SerializedProperty sws = perfSO.FindProperty("_directionSWs");
                    if (sws != null) sws.arraySize = 0;
                    perfSO.ApplyModifiedPropertiesWithoutUndo();
                    UdonSharpEditorUtility.CopyProxyToUdon(perfUI);
                }

                SSSRuntimeManualSorter sorter = root.GetComponentInChildren<SSSRuntimeManualSorter>(true);
                if (sorter != null)
                {
                    SerializedObject sorterSO = new SerializedObject(sorter);
                    sorterSO.Update();
                    SerializedProperty items = sorterSO.FindProperty("_itemsByObjectIndex");
                    if (items != null) items.arraySize = 0;
                    sorterSO.ApplyModifiedPropertiesWithoutUndo();
                    UdonSharpEditorUtility.CopyProxyToUdon(sorter);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SanitizeDirectionSWContent(Transform content)
        {
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.name == "DirectionSW")
                {
                    child.gameObject.SetActive(false);
                    Text t = child.GetComponentInChildren<Text>(true);
                    if (t != null) t.text = string.Empty;
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static void SanitizeManualSortContent(Transform content)
        {
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.name == "PlaceholderBar")
                {
                    child.gameObject.SetActive(false);
                }
                else if (child.name == "SortItem_0")
                {
                    child.gameObject.SetActive(false);
                    Text numText = HierarchyFindUtility.FindComponent<Text>(child, "OrderNumberText");
                    if (numText != null) numText.text = "01";
                    Text titleText = HierarchyFindUtility.FindComponent<Text>(child, "DirectionTitleText");
                    if (titleText != null) titleText.text = "Direction 1";
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
        }
    }
}
