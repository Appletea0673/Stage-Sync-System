using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Exp-1 機械的トリガー（SSSMechanicalSyncTrigger）と専用テスト演出（[Test] Sync Calibration Direction）の
    /// 明示的セットアップ／除去メニュー。InitializeOnLoad によるシーン自動変更は行わない。
    /// </summary>
    public static class MechanicalSyncTriggerSetup
    {
        private const string TriggerObjectName = "[Test] SSS Mechanical Sync Trigger";
        private const string CalibrationDirectionName = "[Test] Sync Calibration Direction";

        [MenuItem("Tools/Stage Sync System/Test/Setup Mechanical Sync Trigger")]
        public static void SetupMenu()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSMechanicalSyncTrigger), "SSSMechanicalSyncTrigger") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(DirectionObject), "DirectionObject"))
            {
                return;
            }

            SSSCore core = Object.FindObjectOfType<SSSCore>(true);
            if (core == null)
            {
                Debug.LogWarning("[SSSMechanicalSyncTrigger] シーン内に SSSCore が見つかりません。");
                return;
            }

            // 1. 専用のテスト演出 DirectionObject を作成／取得
            GameObject dirObjGO = GameObject.Find(CalibrationDirectionName);
            if (dirObjGO == null)
            {
                dirObjGO = new GameObject(CalibrationDirectionName);
                Undo.RegisterCreatedObjectUndo(dirObjGO, "Create Sync Calibration Direction");
            }
            DirectionObject dirObj = dirObjGO.GetComponent<DirectionObject>();
            if (dirObj == null)
            {
                dirObj = dirObjGO.AddUdonSharpComponent<DirectionObject>();
            }
            var dirBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(dirObj);
            if (dirBacking != null) dirBacking.SyncMethod = Networking.SyncType.None;

            SerializedObject dirSO = new SerializedObject(dirObj);
            dirSO.Update();
            dirSO.FindProperty("DirectionName").stringValue = "[Test] Sync Calibration (All-Intra 60fps)";
            dirSO.FindProperty("PlayForPerformer").boolValue = false;
            dirSO.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(dirObj);

            // 2. SSSMechanicalSyncTrigger を作成／取得して結線
            SSSMechanicalSyncTrigger existing = Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true);
            GameObject trigGO = existing != null ? existing.gameObject : GameObject.Find(TriggerObjectName);
            if (trigGO == null)
            {
                trigGO = new GameObject(TriggerObjectName);
                Undo.RegisterCreatedObjectUndo(trigGO, "Create SSS Mechanical Sync Trigger");
            }

            SSSMechanicalSyncTrigger trigger = trigGO.GetComponent<SSSMechanicalSyncTrigger>();
            if (trigger == null)
            {
                trigger = trigGO.AddUdonSharpComponent<SSSMechanicalSyncTrigger>();
            }
            var trigBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(trigger);
            if (trigBacking != null) trigBacking.SyncMethod = Networking.SyncType.None;

            SerializedObject trigSO = new SerializedObject(trigger);
            trigSO.Update();
            trigSO.FindProperty("_sssCore").objectReferenceValue = core;
            trigSO.FindProperty("_targetDirection").objectReferenceValue = dirObj;
            trigSO.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(trigger);

            SSSDelayDebugMonitor monitor = Object.FindObjectOfType<SSSDelayDebugMonitor>(true);
            if (monitor != null)
            {
                SerializedObject monSO = new SerializedObject(monitor);
                monSO.Update();
                monSO.FindProperty("_mechanicalTrigger").objectReferenceValue = trigger;
                monSO.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(monitor);
            }

            if (trigGO.scene.IsValid()) EditorSceneManager.MarkSceneDirty(trigGO.scene);
            Selection.activeGameObject = dirObjGO;
            Debug.Log(
                $"[SSSMechanicalSyncTrigger] '{TriggerObjectName}' と '{CalibrationDirectionName}' をセットアップしました。\n" +
                $"次の手順: '{CalibrationDirectionName}' の VideoURL に All-Intra 60fps 動画の直リンク HTTPS URL を設定し、" +
                "「Tools > Stage Sync System > Setup > Rebind UI References (No Layout Changes)」を実行してください。"
            );
        }

        [MenuItem("Tools/Stage Sync System/Test/Remove Mechanical Sync Trigger")]
        public static void RemoveMenu()
        {
            int removed = 0;
            SSSMechanicalSyncTrigger existing = Object.FindObjectOfType<SSSMechanicalSyncTrigger>(true);
            GameObject trigGO = existing != null ? existing.gameObject : GameObject.Find(TriggerObjectName);
            if (trigGO != null)
            {
                Undo.DestroyObjectImmediate(trigGO);
                removed++;
            }

            GameObject dirObjGO = GameObject.Find(CalibrationDirectionName);
            if (dirObjGO != null)
            {
                Undo.DestroyObjectImmediate(dirObjGO);
                removed++;
            }

            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[SSSMechanicalSyncTrigger] Scene から機械的トリガー関連オブジェクトを {removed} 件削除しました。");
            }
            else
            {
                Debug.Log($"[SSSMechanicalSyncTrigger] Scene 上に '{TriggerObjectName}' は存在しません。");
            }
        }
    }
}
