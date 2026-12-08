using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// メンテナンス用オプトインツール。
    /// 自動実行・ドメインリロード実行・ビルド時実行は一切行わない。
    /// </summary>
    public static class AssetHealthMaintenance
    {
        [MenuItem("Tools/Stage Sync System/Maintenance/Repair Missing UdonSharp Program Assets")]
        public static void RepairMissingProgramAssetsMenu()
        {
            int created = ProgramAssetUtility.RepairMissingProgramAssets();
            Debug.Log($"[Stage Sync System] UdonSharpProgramAsset 修復を完了しました（新規生成: {created} 件）。");
        }
    }
}
