using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using UdonSharp;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public class StageSyncSystemBuildProcess : IProcessSceneWithReport
    {
        // YamaPlayerBuildProcess (-10) より前に実行して親子関係変更前にControllerを確実に捕捉する
        public int callbackOrder => -20;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            bool prev = StageSyncSystem_Editor.IsProcessingSceneBuild;
            StageSyncSystem_Editor.IsProcessingSceneBuild = prev || report != null || BuildPipeline.isBuildingPlayer;
            try
            {
                SSSCore sssCore = StageSyncSystem_Editor.GetSSSCore();
                if (sssCore == null) return;

                Component yamaController = StageSyncSystem_Editor.GetYamaPlayerController();
                Component iwasyncCore = StageSyncSystem_Editor.GetIwasyncCore();

                SerializedObject sssCoreSO = new SerializedObject(sssCore);
                StageSyncSystem_Editor.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
                StageSyncSystem_Editor.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);

                StageSyncSystem_Editor.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
                DirectionController dirController = sssCore.GetComponentInParent<DirectionController>();

                sssCoreSO.Update();
                StageSyncSystem_Editor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerEnableObjects"), sssCore, dirController);
                StageSyncSystem_Editor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerDisableObjects"), sssCore, dirController);
                sssCoreSO.ApplyModifiedProperties();

                if (dirController != null)
                {
                    SerializedObject dirControllerSO = new SerializedObject(dirController);
                    StageSyncSystem_Editor.SetupUIController(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        out SSSUIController uiController,
                        out SerializedObject uiControllerSO);
                    StageSyncSystem_Editor.SetupPerformerPortableUI(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        uiController,
                        uiControllerSO,
                        out SSSPerformerUIController performerUI,
                        out SerializedObject performerUISO);
                    StageSyncSystem_Editor.ApplyDirectionOrder(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        uiController,
                        uiControllerSO,
                        directions,
                        performerUI,
                        performerUISO);
                }
                else if (directions != null && directions.Count > 0)
                {
                    StageSyncSystem_Editor.SettingDirection_Core(sssCoreSO, directions);
                    UdonSharpEditorUtility.CopyProxyToUdon(sssCore);
                }
            }
            finally
            {
                StageSyncSystem_Editor.IsProcessingSceneBuild = prev;
            }
        }
    }

    /// <summary>
    /// シーン上に Stage Sync System が存在する場合、新規UdonSharpProgramAssetの生成・コンパイル完了後に
    /// 演者用操作端末 (Performer Portable UI) のHierarchy構築および演出リスト結線を自動実行するエディタ初期化クラス。
    /// </summary>
    [InitializeOnLoad]
    public static class SSSPerformerPortableUI_AutoSetup
    {
        static SSSPerformerPortableUI_AutoSetup()
        {
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || modifications == null) return modifications;

            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification pm = modifications[i].currentValue;
                if (pm != null && pm.target is Toggle && pm.propertyPath == "m_IsOn")
                {
                    EditorApplication.delayCall -= SyncManualSortDrawerVisibilityInEditMode;
                    EditorApplication.delayCall += SyncManualSortDrawerVisibilityInEditMode;
                    break;
                }
            }
            return modifications;
        }

        private static void SyncManualSortDrawerVisibilityInEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            SSSUIController[] uiControllers = UnityEngine.Object.FindObjectsByType<SSSUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (SSSUIController ui in uiControllers)
            {
                if (ui == null || EditorUtility.IsPersistent(ui.gameObject)) continue;

                SerializedObject uiSO = new SerializedObject(ui);
                Toggle manualToggle = uiSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle;
                SSSRuntimeManualSorter sorter = uiSO.FindProperty("_runtimeManualSorter")?.objectReferenceValue as SSSRuntimeManualSorter;
                if (manualToggle == null || sorter == null) continue;

                bool show = manualToggle.isOn;
                GameObject drawerGO = sorter.gameObject;
                if (drawerGO.activeSelf != show)
                {
                    Undo.RecordObject(drawerGO, "Toggle Manual Sort Drawer");
                    drawerGO.SetActive(show);
                    EditorUtility.SetDirty(drawerGO);
                    if (drawerGO.scene.IsValid())
                    {
                        EditorSceneManager.MarkSceneDirty(drawerGO.scene);
                    }
                }
            }
        }

        [MenuItem("Tools/Stage Sync System/Rebind UI References (No Layout Changes)")]
        public static void RebindUIReferencesMenu()
        {
            DirectionController dirController = UnityEngine.Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            if (!StageSyncSystem_Editor.EnsurePerformerProgramAssetsReady())
            {
                Debug.LogWarning("[Stage Sync System] UdonSharp プログラムのコンパイル完了後に再度実行してください。");
                return;
            }

            SSSCore sssCore = StageSyncSystem_Editor.GetSSSCore(dirController);
            if (sssCore == null) return;

            SerializedObject dirControllerSO = new SerializedObject(dirController);
            SerializedObject sssCoreSO = new SerializedObject(sssCore);

            Component yamaController = StageSyncSystem_Editor.GetYamaPlayerController();
            Component iwasyncCore = StageSyncSystem_Editor.GetIwasyncCore();

            StageSyncSystem_Editor.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
            StageSyncSystem_Editor.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);
            StageSyncSystem_Editor.SetupUIController(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                out SSSUIController uiController,
                out SerializedObject uiControllerSO);
            StageSyncSystem_Editor.SetupPerformerPortableUI(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                uiController,
                uiControllerSO,
                out SSSPerformerUIController performerUI,
                out SerializedObject performerUISO);

            StageSyncSystem_Editor.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
            StageSyncSystem_Editor.ApplyDirectionOrder(
                dirController,
                dirControllerSO,
                sssCore,
                sssCoreSO,
                uiController,
                uiControllerSO,
                directions,
                performerUI,
                performerUISO);

            Debug.Log("[Stage Sync System] UI参照およびUdonイベントの再結線を完了しました（レイアウト変更なし）。");
        }
    }
}