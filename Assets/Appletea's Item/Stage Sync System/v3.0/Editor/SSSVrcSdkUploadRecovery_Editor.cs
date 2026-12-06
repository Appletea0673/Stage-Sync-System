using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// VRChat SDK3 のシーン切替時バグ（VRCSdkControlPanelWorldBuilder.CreateContentInfoGUI の NullReferenceException）後に
    /// 孤立した EditorSceneManager.sceneClosed デリゲートが残り、以後のビルド＆アップロードが "Upload Was Canceled" で失敗する問題を
    /// Edit モード中に自動検知してスクリプト再読み込みで自動復旧するガード。
    /// </summary>
    [InitializeOnLoad]
    public static class SSSVrcSdkUploadRecovery_Editor
    {
        private const string _lastRecoveryKey = "SSS_LastVrcSdkRecoveryTime";
        private static bool _reloadRequested = false;

        static SSSVrcSdkUploadRecovery_Editor()
        {
            Application.logMessageReceived -= OnLogMessageReceived;
            Application.logMessageReceived += OnLogMessageReceived;
        }

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception) return;
            if (_reloadRequested) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer || StageSyncSystem_Editor.IsProcessingSceneBuild)
            {
                return;
            }

            bool isVrcSdkSceneSwitchNre =
                (!string.IsNullOrEmpty(stackTrace) && stackTrace.Contains("VRCSdkControlPanelWorldBuilder.CreateContentInfoGUI")) ||
                (!string.IsNullOrEmpty(condition) && condition.Contains("CreateContentInfoGUI"));

            if (!isVrcSdkSceneSwitchNre) return;

            double now = EditorApplication.timeSinceStartup;
            double last = SessionState.GetFloat(_lastRecoveryKey, -100f);
            if (now - last < 10.0) return;

            _reloadRequested = true;
            SessionState.SetFloat(_lastRecoveryKey, (float)now);
            Debug.Log("[Stage Sync System] VRChat SDK パネルのシーン切替時例外を検知したため、アップロードキャンセル防止のためスクリプト再読み込みを自動実行します。");
            EditorApplication.delayCall += RequestReloadOnce;
        }

        private static void RequestReloadOnce()
        {
            EditorApplication.delayCall -= RequestReloadOnce;
            EditorUtility.RequestScriptReload();
        }

        [MenuItem("Tools/Stage Sync System/Reset VRChat SDK Panel State (Fix Upload Canceled)")]
        public static void ResetVrcSdkPanelStateMenu()
        {
            EditorUtility.RequestScriptReload();
        }
    }
}
