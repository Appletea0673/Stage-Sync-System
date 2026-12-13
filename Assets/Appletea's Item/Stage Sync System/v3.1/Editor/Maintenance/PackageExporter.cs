using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// 配布用 UnityPackage エクスポート（バージョンフォルダ名書き換え・GUID 依存維持・Test 除外）および
    /// Prefab 内の作者環境固有の演出キャッシュ除去ユーティリティ。
    /// </summary>
    public static class PackageExporter
    {
        private const string MainPlaylistContentPath = "UI/Canvas/Panel/Playlist Menu/Scroll View/Scroll View/Viewport/Content";
        private const string PerformerPlaylistContentPath = "Performer Portable UI/Canvas/Panel/StandbyPanel/Scroll View/Viewport/Content";
        private const string ManualSortContentPath = "UI/Canvas/Panel/Settings Menu/Direction Sort/ManualSortDrawer/SortScrollView/Viewport/Content";

        [MenuItem("Tools/Stage Sync System/Maintenance/Sanitize Prefab for Distribution (Clear Baked Directions)")]
        public static void SanitizePrefabForDistributionMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string versionFolder = VersionPathUtility.ResolveVersionFolderPath();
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

        [MenuItem("Tools/Stage Sync System/Export/Export UnityPackage Window (Exclude Test)")]
        public static void OpenExportWindowMenu()
        {
            SSSPackageExportWindow.ShowWindow();
        }

        [MenuItem("Tools/Stage Sync System/Export/Export UnityPackage (Quick - Current Version)")]
        public static void ExportUnityPackageQuickMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string currentVersion = VersionPathUtility.ResolveVersionName();
            if (string.IsNullOrEmpty(currentVersion))
            {
                EditorUtility.DisplayDialog("Export Error", "Stage Sync System.prefab が見つかりません。", "OK");
                return;
            }
            ExportPackageWithVersionName(currentVersion, sanitizeBeforeExport: true, askBeforeSanitize: true);
        }

        public static bool ExportPackageWithVersionName(string targetVersionName, bool sanitizeBeforeExport, bool askBeforeSanitize)
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return false;

            string sourceFolder = VersionPathUtility.ResolveVersionFolderPath();
            string sourceVersionName = VersionPathUtility.ResolveVersionName();
            if (string.IsNullOrEmpty(sourceFolder) || string.IsNullOrEmpty(sourceVersionName))
            {
                EditorUtility.DisplayDialog("Export Error", "Stage Sync System.prefab が見つかりません。", "OK");
                return false;
            }

            if (!VersionPathUtility.IsValidVersionFolderNamePure(targetVersionName))
            {
                EditorUtility.DisplayDialog("Invalid Version Name", $"バージョンフォルダ名が不正です: '{targetVersionName}'", "OK");
                return false;
            }

            List<string> hardcodedHits = FindHardcodedVersionPathsInExport(sourceFolder, sourceVersionName);
            if (hardcodedHits.Count > 0)
            {
                Debug.LogWarning($"[PackageExporter] '{sourceVersionName}' をハードコード参照している箇所が {hardcodedHits.Count} 件見つかりました:\n" + string.Join("\n", hardcodedHits));
            }

            string prefabPath = $"{sourceFolder}/Stage Sync System.prefab";
            if (sanitizeBeforeExport && HasBakedDirectionsInPrefab(prefabPath))
            {
                bool shouldSanitize = !askBeforeSanitize || EditorUtility.DisplayDialog(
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

            string defaultFileName = $"StageSyncSystem_{targetVersionName}.unitypackage";
            string savePath = EditorUtility.SaveFilePanel(
                "Export Stage Sync System UnityPackage (Exclude Test)",
                "",
                defaultFileName,
                "unitypackage"
            );
            if (string.IsNullOrEmpty(savePath)) return false;

            string[] assetPaths = CollectExportAssetPaths(sourceFolder);
            if (assetPaths.Length == 0)
            {
                EditorUtility.DisplayDialog("Export Error", "エクスポート対象のアセットが見つかりませんでした。", "OK");
                return false;
            }

            AssetDatabase.ExportPackage(assetPaths, savePath, ExportPackageOptions.Default);

            int rewrittenEntries = 0;
            if (!string.Equals(sourceVersionName, targetVersionName, StringComparison.Ordinal))
            {
                string targetFolder = $"{VersionPathUtility.SystemRootPath}/{targetVersionName}";
                rewrittenEntries = RewriteUnityPackageVersionFolder(savePath, sourceFolder, targetFolder);
            }

            Debug.Log(
                $"[PackageExporter] UnityPackage を出力しました ({assetPaths.Length} assets, Test除外, " +
                $"Version='{targetVersionName}', RewrittenPathnames={rewrittenEntries}): {savePath}"
            );
            EditorUtility.RevealInFinder(savePath);
            return true;
        }

        public static bool RenameProjectVersionFolder(string targetVersionName)
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return false;
            if (!VersionPathUtility.IsValidVersionFolderNamePure(targetVersionName))
            {
                Debug.LogError($"[PackageExporter] 無効なバージョンフォルダ名です: '{targetVersionName}'");
                return false;
            }

            string sourceFolder = VersionPathUtility.ResolveVersionFolderPath();
            if (string.IsNullOrEmpty(sourceFolder))
            {
                Debug.LogError("[PackageExporter] バージョンフォルダが見つかりません。");
                return false;
            }

            string targetFolder = $"{VersionPathUtility.SystemRootPath}/{targetVersionName}";
            if (string.Equals(sourceFolder, targetFolder, StringComparison.Ordinal))
            {
                return true;
            }

            string validation = AssetDatabase.ValidateMoveAsset(sourceFolder, targetFolder);
            if (!string.IsNullOrEmpty(validation))
            {
                Debug.LogError($"[PackageExporter] フォルダ移動検証エラー: {validation}");
                return false;
            }

            string err = AssetDatabase.MoveAsset(sourceFolder, targetFolder);
            if (!string.IsNullOrEmpty(err))
            {
                Debug.LogError($"[PackageExporter] フォルダ移動エラー: {err}");
                return false;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[PackageExporter] バージョンフォルダを安全にリネームしました（GUID 維持）: {sourceFolder} -> {targetFolder}");
            return true;
        }

        internal static List<string> FindHardcodedVersionPathsInExport(string versionFolder, string versionName)
        {
            List<string> hits = new List<string>();
            if (string.IsNullOrEmpty(versionFolder) || string.IsNullOrEmpty(versionName)) return hits;

            string needleSlash = $"/{versionName}/";
            string needleBackslash = $"\\{versionName}\\";
            string[] csFiles = Directory.GetFiles(versionFolder, "*.cs", SearchOption.AllDirectories);
            for (int i = 0; i < csFiles.Length; i++)
            {
                string[] lines = File.ReadAllLines(csFiles[i]);
                for (int ln = 0; ln < lines.Length; ln++)
                {
                    string line = lines[ln];
                    if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                    if (line.Contains(needleSlash) || line.Contains(needleBackslash))
                    {
                        hits.Add($"{csFiles[i].Replace('\\', '/')}:{ln + 1}");
                    }
                }
            }
            return hits;
        }

        internal static string[] CollectExportAssetPaths(string versionFolder)
        {
            string[] guids = AssetDatabase.FindAssets("", new[] { versionFolder });
            List<string> results = new List<string>(guids.Length + 1);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (seen.Add(versionFolder))
            {
                results.Add(versionFolder);
            }

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(path)) continue;
                if (path.Contains("/Test/") || path.EndsWith("/Test", StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(path))
                {
                    results.Add(path);
                }
            }
            return results.ToArray();
        }

        public static string RewriteUnityPackagePathnamePure(string rawPathname, string sourceVersionFolder, string targetVersionFolder)
        {
            if (string.IsNullOrEmpty(rawPathname) || string.IsNullOrEmpty(sourceVersionFolder) || string.IsNullOrEmpty(targetVersionFolder))
            {
                return rawPathname;
            }

            int nlIdx = rawPathname.IndexOf('\n');
            string firstLine = nlIdx >= 0 ? rawPathname.Substring(0, nlIdx) : rawPathname;
            string rest = nlIdx >= 0 ? rawPathname.Substring(nlIdx) : string.Empty;

            bool hasCr = firstLine.EndsWith("\r", StringComparison.Ordinal);
            string cleanLine = hasCr ? firstLine.Substring(0, firstLine.Length - 1) : firstLine;

            if (string.Equals(cleanLine, sourceVersionFolder, StringComparison.Ordinal))
            {
                cleanLine = targetVersionFolder;
            }
            else if (cleanLine.StartsWith(sourceVersionFolder + "/", StringComparison.Ordinal))
            {
                cleanLine = targetVersionFolder + cleanLine.Substring(sourceVersionFolder.Length);
            }

            return (hasCr ? cleanLine + "\r" : cleanLine) + rest;
        }

        public static int RewriteUnityPackageVersionFolder(string packagePath, string sourceVersionFolder, string targetVersionFolder)
        {
            if (string.IsNullOrEmpty(packagePath) || !File.Exists(packagePath)) return 0;
            if (string.Equals(sourceVersionFolder, targetVersionFolder, StringComparison.Ordinal)) return 0;

            byte[] tarBytes;
            using (FileStream fs = File.OpenRead(packagePath))
            using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
            using (MemoryStream ms = new MemoryStream())
            {
                gz.CopyTo(ms);
                tarBytes = ms.ToArray();
            }

            int rewrittenCount = 0;
            string tempOutPath = packagePath + ".tmp";
            using (FileStream outFs = File.Create(tempOutPath))
            using (GZipStream outGz = new GZipStream(outFs, CompressionMode.Compress))
            {
                int offset = 0;
                while (offset + 512 <= tarBytes.Length)
                {
                    bool allZero = true;
                    for (int i = 0; i < 512; i++)
                    {
                        if (tarBytes[offset + i] != 0)
                        {
                            allZero = false;
                            break;
                        }
                    }
                    if (allZero) break;

                    byte[] header = new byte[512];
                    Buffer.BlockCopy(tarBytes, offset, header, 0, 512);
                    offset += 512;

                    string entryName = ReadTarString(header, 0, 100);
                    long entrySize = ReadTarOctal(header, 124, 12);
                    int paddedSize = (int)(((entrySize + 511) / 512) * 512);
                    if (offset + paddedSize > tarBytes.Length) break;

                    byte[] payload;
                    if (entryName.EndsWith("/pathname", StringComparison.Ordinal) ||
                        string.Equals(entryName, "pathname", StringComparison.Ordinal))
                    {
                        string raw = Encoding.UTF8.GetString(tarBytes, offset, (int)entrySize);
                        string rewritten = RewriteUnityPackagePathnamePure(raw, sourceVersionFolder, targetVersionFolder);
                        if (!string.Equals(raw, rewritten, StringComparison.Ordinal))
                        {
                            rewrittenCount++;
                        }
                        payload = Encoding.UTF8.GetBytes(rewritten);
                        WriteTarOctal(header, 124, 12, payload.Length);
                        UpdateTarChecksum(header);
                    }
                    else
                    {
                        payload = new byte[entrySize];
                        if (entrySize > 0)
                        {
                            Buffer.BlockCopy(tarBytes, offset, payload, 0, (int)entrySize);
                        }
                    }

                    outGz.Write(header, 0, 512);
                    if (payload.Length > 0)
                    {
                        outGz.Write(payload, 0, payload.Length);
                        int rem = payload.Length % 512;
                        if (rem != 0)
                        {
                            byte[] pad = new byte[512 - rem];
                            outGz.Write(pad, 0, pad.Length);
                        }
                    }

                    offset += paddedSize;
                }

                byte[] eofBlocks = new byte[1024];
                outGz.Write(eofBlocks, 0, eofBlocks.Length);
            }

            File.Delete(packagePath);
            File.Move(tempOutPath, packagePath);
            return rewrittenCount;
        }

        private static string ReadTarString(byte[] buffer, int offset, int length)
        {
            int end = offset;
            int max = offset + length;
            while (end < max && buffer[end] != 0) end++;
            return Encoding.UTF8.GetString(buffer, offset, end - offset);
        }

        private static long ReadTarOctal(byte[] buffer, int offset, int length)
        {
            string s = ReadTarString(buffer, offset, length).Trim();
            if (string.IsNullOrEmpty(s)) return 0;
            return Convert.ToInt64(s, 8);
        }

        private static void WriteTarOctal(byte[] buffer, int offset, int length, long value)
        {
            for (int i = 0; i < length; i++) buffer[offset + i] = (byte)'0';
            buffer[offset + length - 1] = 0;
            string oct = Convert.ToString(value, 8);
            int start = (length - 1) - oct.Length;
            for (int i = 0; i < oct.Length && start + i >= 0; i++)
            {
                buffer[offset + start + i] = (byte)oct[i];
            }
        }

        private static void UpdateTarChecksum(byte[] header)
        {
            for (int i = 148; i < 156; i++) header[i] = (byte)' ';
            long sum = 0;
            for (int i = 0; i < 512; i++) sum += header[i];
            string oct = Convert.ToString(sum, 8);
            for (int i = 148; i < 154; i++) header[i] = (byte)'0';
            int start = 154 - oct.Length;
            for (int i = 0; i < oct.Length && start + i >= 148; i++)
            {
                header[start + i] = (byte)oct[i];
            }
            header[154] = 0;
            header[155] = (byte)' ';
        }

        internal static bool HasBakedDirectionsInPrefab(string prefabPath)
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

        internal static bool SanitizePrefab(string prefabPath)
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

    /// <summary>
    /// バージョンフォルダ名を指定して配布用 UnityPackage を出力する EditorWindow。
    /// </summary>
    public class SSSPackageExportWindow : EditorWindow
    {
        private string _targetVersionName = string.Empty;
        private bool _sanitizeBeforeExport = true;

        public static void ShowWindow()
        {
            SSSPackageExportWindow window = GetWindow<SSSPackageExportWindow>("SSS Package Exporter");
            window.minSize = new Vector2(460f, 250f);
            window._targetVersionName = VersionPathUtility.ResolveVersionName();
            window.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_targetVersionName))
            {
                _targetVersionName = VersionPathUtility.ResolveVersionName();
            }
        }

        private void OnGUI()
        {
            string currentFolder = VersionPathUtility.ResolveVersionFolderPath();
            string currentVersion = VersionPathUtility.ResolveVersionName();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Stage Sync System 配布用 UnityPackage 出力", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Test/ フォルダを除外し、全アセットの GUID 依存関係を維持したまま、指定したバージョンフォルダ名で .unitypackage を出力します。",
                MessageType.Info
            );

            EditorGUILayout.LabelField("現在のバージョンフォルダ", string.IsNullOrEmpty(currentFolder) ? "(未検出)" : currentFolder);

            if (!string.IsNullOrEmpty(currentFolder))
            {
                bool hasBaked = PackageExporter.HasBakedDirectionsInPrefab($"{currentFolder}/Stage Sync System.prefab");
                EditorGUILayout.LabelField("Prefab 状態", hasBaked ? "⚠ 演出焼き込みあり（クリーンアップ推奨）" : "✓ クリーン（焼き込みなし）");
            }

            EditorGUILayout.Space(4f);
            _targetVersionName = EditorGUILayout.TextField("出力バージョンフォルダ名", _targetVersionName);
            bool isValid = VersionPathUtility.IsValidVersionFolderNamePure(_targetVersionName);
            if (!isValid)
            {
                EditorGUILayout.HelpBox("有効なフォルダ名を入力してください（'Test'、'/'、'\\'、'..' 等は不可）。", MessageType.Error);
            }

            _sanitizeBeforeExport = EditorGUILayout.ToggleLeft("エクスポート前に Prefab 内の焼き込み演出をクリーンアップする（推奨）", _sanitizeBeforeExport);

            EditorGUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(!isValid || string.IsNullOrEmpty(currentFolder)))
            {
                if (GUILayout.Button("UnityPackage を出力 (Exclude Test)", GUILayout.Height(34f)))
                {
                    PackageExporter.ExportPackageWithVersionName(_targetVersionName, _sanitizeBeforeExport, askBeforeSanitize: false);
                }

                EditorGUILayout.Space(4f);
                using (new EditorGUI.DisabledScope(string.Equals(_targetVersionName, currentVersion, StringComparison.Ordinal)))
                {
                    if (GUILayout.Button("プロジェクト内フォルダ名も書き換える (MoveAsset)", GUILayout.Height(26f)))
                    {
                        bool confirm = EditorUtility.DisplayDialog(
                            "フォルダリネーム確認",
                            $"プロジェクト内のフォルダを '{currentVersion}' から '{_targetVersionName}' へ移動しますか？\n（AssetDatabase.MoveAsset により GUID 依存関係は維持されます）",
                            "リネーム実行",
                            "キャンセル"
                        );
                        if (confirm)
                        {
                            PackageExporter.RenameProjectVersionFolder(_targetVersionName);
                        }
                    }
                }
            }
        }
    }
}
