using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    public static class RebindMenu
    {
        [MenuItem("Tools/Stage Sync System/Setup/Rebind UI References (No Layout Changes)")]
        public static void RebindUIReferencesMenu()
        {
            DirectionController dirController = Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            if (!ProgramAssetUtility.ArePerformerProgramAssetsReady())
            {
                Debug.LogWarning("[Stage Sync System] UdonSharp プログラムのコンパイル完了後に再度実行してください。");
                return;
            }

            SSSCore sssCore = DirectionControllerEditor.GetSSSCore(dirController);
            if (sssCore == null) return;

            SerializedObject dirControllerSO = new SerializedObject(dirController);
            SerializedObject sssCoreSO = new SerializedObject(sssCore);

            Component yamaController = DirectionControllerEditor.GetYamaPlayerController();
            Component iwasyncCore = DirectionControllerEditor.GetIwasyncCore();

            UiWiring.SetVideoPlayers(yamaController, iwasyncCore, sssCoreSO);
            UiWiring.SetupBridges(sssCore, yamaController, iwasyncCore, sssCoreSO);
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

            DirectionListSync.GetSyncedDirectionList(sssCoreSO, out List<DirectionObject> directions);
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

            Debug.Log("[Stage Sync System] UI参照およびUdonイベントの再結線を完了しました（レイアウト変更なし）。");
        }
    }
}
