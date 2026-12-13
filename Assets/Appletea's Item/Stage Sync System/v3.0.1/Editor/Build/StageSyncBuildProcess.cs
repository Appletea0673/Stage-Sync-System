using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// ビルド時シーン処理。YamaPlayerBuildProcess (-10) より前に実行するため callbackOrder => -20 を維持する。
    /// </summary>
    public class StageSyncBuildProcess : IProcessSceneWithReport
    {
        internal static bool IsProcessingSceneBuild { get; set; }
        internal static bool IsBuildTime => IsProcessingSceneBuild || BuildPipeline.isBuildingPlayer;

        public int callbackOrder => -20;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            bool prev = IsProcessingSceneBuild;
            IsProcessingSceneBuild = prev || report != null || BuildPipeline.isBuildingPlayer;
            try
            {
                SSSCore sssCore = DirectionControllerEditor.GetSSSCore();
                if (sssCore == null) return;

                Component yamaController = DirectionControllerEditor.GetYamaPlayerController();
                Component iwasyncCore = DirectionControllerEditor.GetIwasyncCore();

                SerializedObject sssCoreSO = new SerializedObject(sssCore);
                UiWiring.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
                UiWiring.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);

                DirectionListSync.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
                DirectionController dirController = sssCore.GetComponentInParent<DirectionController>();

                sssCoreSO.Update();
                DirectionControllerEditor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerEnableObjects"), sssCore, dirController);
                DirectionControllerEditor.SanitizePerformerObjectArray(sssCoreSO.FindProperty("_performerDisableObjects"), sssCore, dirController);
                sssCoreSO.ApplyModifiedProperties();

                if (dirController != null)
                {
                    SerializedObject dirControllerSO = new SerializedObject(dirController);
                    UiWiring.SetupUIController(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        out SSSUIController uiController,
                        out SerializedObject uiControllerSO);
                    PerformerPortableUiWiring.SetupPerformerPortableUI(
                        dirController,
                        dirControllerSO,
                        sssCore,
                        sssCoreSO,
                        uiController,
                        uiControllerSO,
                        out SSSPerformerUIController performerUI,
                        out SerializedObject performerUISO);
                    DirectionListSync.ApplyDirectionOrder(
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
                    DirectionListSync.SettingDirection_Core(sssCoreSO, directions);
                    UdonSharpEditorUtility.CopyProxyToUdon(sssCore);
                }
            }
            finally
            {
                IsProcessingSceneBuild = prev;
            }
        }
    }
}
