using System;
using System.IO;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// UdonSharpProgramAsset の存在・コンパイル状態確認、および手動修復メニュー用ユーティリティ。
    /// 通常時は読み取り専用でチェックのみ行い、ロード時の自動 .asset 生成は行わない。
    /// </summary>
    public static class ProgramAssetUtility
    {
        public static bool IsProgramAssetReady(Type scriptType, string scriptName, bool logErrorIfMissing = true)
        {
            if (scriptType == null) return false;

            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(scriptType);
            if (programAsset == null)
            {
                if (logErrorIfMissing)
                {
                    Debug.LogError(
                        $"[Stage Sync System] '{scriptName}' の UdonSharpProgramAsset (.asset) が見つかりません。" +
                        "「Tools > Stage Sync System > Maintenance > Repair Missing UdonSharp Program Assets」を実行してください。"
                    );
                }
                return false;
            }

            if (UdonSharpProgramAsset.AnyUdonSharpScriptHasError())
            {
                if (logErrorIfMissing)
                {
                    Debug.LogWarning($"[Stage Sync System] UdonSharp コンパイルエラーが存在するため '{scriptName}' をセットアップできません。Console を確認してください。");
                }
                return false;
            }

            if (programAsset.ScriptVersion < UdonSharpProgramVersion.CurrentVersion ||
                programAsset.CompiledVersion < UdonSharpProgramVersion.CurrentVersion)
            {
                if (logErrorIfMissing)
                {
                    Debug.LogWarning($"[Stage Sync System] '{scriptName}' の UdonSharp コンパイルが未完了です。コンパイル完了後に再実行してください。");
                }
                return false;
            }

            return true;
        }

        public static bool ArePerformerProgramAssetsReady(bool logErrorIfMissing = true)
        {
            bool allReady = true;
            allReady &= IsProgramAssetReady(typeof(SSSPerformerUIController), "SSSPerformerUIController", logErrorIfMissing);
            allReady &= IsProgramAssetReady(typeof(SSSPerformerTrigger), "SSSPerformerTrigger", logErrorIfMissing);
            allReady &= IsProgramAssetReady(typeof(SSSPerformerProximityChecker), "SSSPerformerProximityChecker", logErrorIfMissing);
            allReady &= IsProgramAssetReady(typeof(SSSManualSortItem), "SSSManualSortItem", logErrorIfMissing);
            allReady &= IsProgramAssetReady(typeof(SSSRuntimeManualSorter), "SSSRuntimeManualSorter", logErrorIfMissing);
            return allReady;
        }

        public static bool HasExpectedFieldDefinition(Type scriptType, string fieldName)
        {
            if (scriptType == null || string.IsNullOrEmpty(fieldName)) return false;
            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(scriptType);
            return programAsset != null &&
                   programAsset.fieldDefinitions != null &&
                   programAsset.fieldDefinitions.ContainsKey(fieldName);
        }

        public static bool AreCoreProgramAssetsReady(bool logErrorIfMissing = false)
        {
            return IsProgramAssetReady(typeof(SSSCore), "SSSCore", logErrorIfMissing) &&
                   IsProgramAssetReady(typeof(SSSUIController), "SSSUIController", logErrorIfMissing) &&
                   IsProgramAssetReady(typeof(DirectionController), "DirectionController", logErrorIfMissing) &&
                   HasExpectedFieldDefinition(typeof(SSSCore), "_enablePopulationCorrection");
        }

        public static int RepairMissingProgramAssets()
        {
            string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Appletea's Item/Stage Sync System" });
            int createdCount = 0;
            bool needsCompile = false;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (ms == null) continue;

                Type cls = ms.GetClass();
                if (cls == null || !cls.IsSubclassOf(typeof(UdonSharpBehaviour)) || cls.IsAbstract) continue;

                UdonSharpProgramAsset existing = UdonSharpEditorUtility.GetUdonSharpProgramAsset(cls);
                if (existing == null)
                {
                    string assetPath = Path.ChangeExtension(path, ".asset");
                    existing = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath);
                    if (existing == null)
                    {
                        existing = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                        existing.sourceCsScript = ms;
                        AssetDatabase.CreateAsset(existing, assetPath);
                        createdCount++;
                        needsCompile = true;
                    }
                }

                if (existing != null &&
                    (existing.ScriptVersion < UdonSharpProgramVersion.CurrentVersion ||
                     existing.CompiledVersion < UdonSharpProgramVersion.CurrentVersion))
                {
                    needsCompile = true;
                }
            }

            if (createdCount > 0)
            {
                AssetDatabase.SaveAssets();
            }

            if (needsCompile)
            {
                UdonSharpProgramAsset.CompileAllCsPrograms(true);
            }

            return createdCount;
        }
    }
}
