using System;
using System.IO;
using UnityEditor;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// バリアブルなバージョンディレクトリ名（例: v3.0 / v3.1 / v3.2.0 等）を動的解決するユーティリティ。
    /// </summary>
    public static class VersionPathUtility
    {
        public const string SystemRootPath = "Assets/Appletea's Item/Stage Sync System";

        public static string ResolveVersionFolderPath()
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

            if (Directory.Exists(SystemRootPath))
            {
                string[] dirs = Directory.GetDirectories(SystemRootPath);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dirName = Path.GetFileName(dirs[i]);
                    if (string.Equals(dirName, "Test", StringComparison.OrdinalIgnoreCase)) continue;
                    string coreCandidate = Path.Combine(dirs[i], "Script", "SSSCore.cs");
                    if (File.Exists(coreCandidate))
                    {
                        return dirs[i].Replace('\\', '/');
                    }
                }
            }

            return null;
        }

        public static string ResolveVersionName()
        {
            string folder = ResolveVersionFolderPath();
            return string.IsNullOrEmpty(folder) ? string.Empty : Path.GetFileName(folder);
        }

        public static string CombineAssetPath(string relativePath)
        {
            string folder = ResolveVersionFolderPath();
            if (string.IsNullOrEmpty(folder)) return relativePath;
            string cleanRel = (relativePath ?? string.Empty).TrimStart('/', '\\').Replace('\\', '/');
            return string.IsNullOrEmpty(cleanRel) ? folder : $"{folder}/{cleanRel}";
        }

        public static bool IsValidVersionFolderNamePure(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string trimmed = name.Trim();
            if (!string.Equals(trimmed, name, StringComparison.Ordinal)) return false;
            if (string.Equals(trimmed, "Test", StringComparison.OrdinalIgnoreCase)) return false;
            if (trimmed.StartsWith(".", StringComparison.Ordinal) || trimmed.EndsWith(".", StringComparison.Ordinal)) return false;
            if (trimmed.Contains("..")) return false;

            char[] invalid = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };
            for (int i = 0; i < invalid.Length; i++)
            {
                if (trimmed.IndexOf(invalid[i]) >= 0) return false;
            }
            return true;
        }
    }
}
