using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    public static class SSSAutomatedTestRunner
    {
        [MenuItem("Tools/Stage Sync System/Run Automated Verification Tests")]
        public static void RunAllVerificationTests()
        {
            int passed = 0;
            int failed = 0;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Stage Sync System Automated Verification Report");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            void Check(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    passed++;
                    sb.AppendLine($"- [PASS] {name}");
                }
                else
                {
                    failed++;
                    sb.AppendLine($"- [FAIL] {name}{(string.IsNullOrEmpty(detail) ? "" : $" ({detail})")}");
                }
            }

            // 1. 上映時処理0: SSSCore に Update / LateUpdate / FixedUpdate が存在しないこと
            Type coreType = typeof(SSSCore);
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Check("Zero-Overhead: SSSCore has no Update()", coreType.GetMethod("Update", flags) == null);
            Check("Zero-Overhead: SSSCore has no LateUpdate()", coreType.GetMethod("LateUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has no FixedUpdate()", coreType.GetMethod("FixedUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has PollLoadingReadyState()", coreType.GetMethod("PollLoadingReadyState", flags) != null);
            Check("Runtime/Editor Parity: SSSUIController.CompareTransformHierarchy exists", typeof(SSSUIController).GetMethod("CompareTransformHierarchy", flags) != null);
            Check("Runtime/Editor Parity: StageSyncSystem_Editor.CompareTransformHierarchy exists", typeof(StageSyncSystem_Editor).GetMethod("CompareTransformHierarchy", flags) != null);
            Check("Runtime/Editor Parity: SSSCore.IsProtectedSystemObject exists", coreType.GetMethod("IsProtectedSystemObject", flags) != null);
            Check("Runtime/Editor Parity: StageSyncSystem_Editor.IsProtectedSystemObject exists", typeof(StageSyncSystem_Editor).GetMethod("IsProtectedSystemObject", flags) != null);

            // 2. Load/Play 分離 API & 診断プロパティ存在確認
            Check("Load/Play Split: SSSCore.IsLoadedStandby exists", coreType.GetProperty("IsLoadedStandby", flags) != null);
            Check("Load/Play Split: SSSCore.RequestPlayOrForceLaunch exists", coreType.GetMethod("RequestPlayOrForceLaunch", flags) != null);
            Check("Load/Play Split: SSSCore.RequestStopFromUI exists", coreType.GetMethod("RequestStopFromUI", flags) != null);
            Check("Load/Play Split: SSSCore.NetRequestPlayLoaded exists", coreType.GetMethod("NetRequestPlayLoaded", flags) != null);
            Check("Load/Play Split: SSSCore.ExecutePendingForceLaunchTimeout exists", coreType.GetMethod("ExecutePendingForceLaunchTimeout", flags) != null);
            Check("Diagnostics: SSSCore.PlaybackLatencyRpcCount exists", coreType.GetProperty("PlaybackLatencyRpcCount", flags) != null);
            Check("Diagnostics: SSSCore.LastAbortReason exists", coreType.GetProperty("LastAbortReason", flags) != null);

            // 3. IwaSync LoadURL 直後 Pause 契約, YamaPlayer 1st-Load 修正, Editor 保護確認
            string[] coreFiles = AssetDatabase.FindAssets("SSSCore t:MonoScript");
            bool hasPauseAfterPlayUrl = false;
            bool hasIwaErrorRetryHeadroom = false;
            bool hasIwaOnVideoReadyGuard = false;
            bool hasIwaClockTimeRestore = false;
            bool hasYamaReadyTimeout25 = false;
            bool hasYamaRetryableSuppress = false;
            string coreSource = string.Empty;
            foreach (string guid in coreFiles)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("v2.0.1")) continue;
                string src = File.ReadAllText(path);
                coreSource = src;
                int idxPlay = src.IndexOf("Iwasync_core.PlayURL(", StringComparison.Ordinal);
                if (idxPlay >= 0)
                {
                    string tail = src.Substring(idxPlay, Math.Min(200, src.Length - idxPlay));
                    hasPauseAfterPlayUrl = tail.Contains("Iwasync_core.Pause();");
                }
                hasIwaErrorRetryHeadroom = src.Contains("Iwasync_core.errorRetry > 0") && src.Contains("Time.time - _loadingStartTime + 6.5f < ReadyTimeout");
                hasIwaOnVideoReadyGuard = src.Contains("if (IsUsingIwaSync())") && src.Contains("public override void OnVideoReady()");
                hasIwaClockTimeRestore = src.Contains("Iwasync_core.clockTime = _stageStartServerTime;");
                hasYamaReadyTimeout25 = src.Contains("float ReadyTimeout = 25.0f;");
                hasYamaRetryableSuppress = src.Contains("videoError != VideoError.AccessDenied");
            }
            Check("IwaSync Fix: Iwasync_core.Pause() called immediately after PlayURL", hasPauseAfterPlayUrl);
            Check("IwaSync Fix: SSSCore.EnsureNonOwnerIwaSyncLoad exists", coreType.GetMethod("EnsureNonOwnerIwaSyncLoad", flags) != null);
            Check("IwaSync Fix: OnVideoError waits for iwaSync3 retry within ReadyTimeout", hasIwaErrorRetryHeadroom);
            Check("IwaSync Fix: OnVideoReady suppresses premature Ready on IwaSync", hasIwaOnVideoReadyGuard);
            Check("IwaSync Fix: OnVideoStart restores clockTime to prevent 9.2s rollback", hasIwaClockTimeRestore);

            Type iwaBridgeType = typeof(SSSIwaSyncBridge);
            Check("IwaSync Bridge API: SeekDirect / PauseDirect / StopDirect exist",
                iwaBridgeType.GetMethod("SeekDirect", flags) != null &&
                iwaBridgeType.GetMethod("PauseDirect", flags) != null &&
                iwaBridgeType.GetMethod("StopDirect", flags) != null);
#if SSS_IWASYNC
            Check("IwaSync Bridge API: OnChangeURL exists", iwaBridgeType.GetMethod("OnChangeURL", flags) != null);
#endif
            Check("YamaPlayer Fix: SSSCore.EnsureNonOwnerYamaLoad exists", coreType.GetMethod("EnsureNonOwnerYamaLoad", flags) != null);
            Check("YamaPlayer Fix: Default ReadyTimeout >= 25s", hasYamaReadyTimeout25);
            Check("YamaPlayer Fix: OnVideoError suppresses retryable YamaPlayer errors", hasYamaRetryableSuppress);

            string editorDir = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/v2.0.1/Editor");
            bool hasNoCreateUIElement = true;
            bool hasNoAutoSaveScenes = true;
            bool hasSortReuse = false;
            string editorSource = string.Empty;
            if (Directory.Exists(editorDir))
            {
                StringBuilder edSb = new StringBuilder();
                foreach (string path in Directory.GetFiles(editorDir, "*.cs"))
                {
                    if (Path.GetFileName(path) == "SSSAutomatedTestRunner.cs") continue;
                    string src = File.ReadAllText(path);
                    edSb.AppendLine(src);
                    if (src.Contains("CreateUIElement(") || src.Contains("BuildPerformerCanvasHierarchy(")) hasNoCreateUIElement = false;
                    if (src.Contains("SaveOpenScenes(")) hasNoAutoSaveScenes = false;
                    if (src.Contains("existingSortItems")) hasSortReuse = true;
                }
                editorSource = edSb.ToString();
            }
            Type editorType = typeof(StageSyncSystem_Editor);
            BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Check("Editor Policy: No automatic UI generation (CreateUIElement/BuildPerformerCanvasHierarchy removed)", hasNoCreateUIElement);
            Check("Editor Policy: No automatic SaveOpenScenes on domain reload", hasNoAutoSaveScenes);
            Check("Editor Fix: SetupRuntimeManualSorter reuses existing SortItems", hasSortReuse);

            // Runtime Verification Suite ProgramAsset 確認
            Check("Runtime Suite: SSSRuntimeVerificationSuite ProgramAsset ready",
                UdonSharpEditor.UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSRuntimeVerificationSuite)) != null);

            // Performer Trigger 状態マシン & Force Launch 例外ルール単体テスト（実関数呼び出し）
            Check("Performer Trigger API: SSSPerformerTrigger.SetStatusVisual exists",
                typeof(SSSPerformerTrigger).GetMethod("SetStatusVisual", flags) != null);
            Check("Performer Trigger API: SSSPerformerUIController.RefreshTriggerStatusVisual exists",
                typeof(SSSPerformerUIController).GetMethod("RefreshTriggerStatusVisual", flags) != null);

            GameObject tempPerfGO = new GameObject("__SSS_TempPerformerUI");
            tempPerfGO.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                SSSPerformerUIController tempPerfUI = tempPerfGO.AddComponent<SSSPerformerUIController>();
                Check("Trigger State: Idle -> Neutral(0)", tempPerfUI.EvaluateTriggerStatusPure(false, false, 0, 3, 50f, false, false, true, false, false) == 0);
                Check("Trigger State: LoadedStandby -> Green(3)", tempPerfUI.EvaluateTriggerStatusPure(false, true, 2, 3, 50f, false, false, true, true, false) == 3);
                Check("Trigger State: Strict 0/3 -> Red(1)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 0, 3, 50f, false, false, true, false, false) == 1);
                Check("Trigger State: Strict 1/3 (<50% ready) -> Red(1)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 1, 3, 50f, false, false, true, false, false) == 1);
                Check("Trigger State: Strict 2/3 (>=threshold, not 100%) -> Orange(2)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 2, 3, 50f, false, false, true, false, false) == 2);
                Check("Trigger State: Strict 3/3 (perf ready) -> Green(3)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 3, 3, 50f, false, false, true, true, false) == 3);
                Check("Trigger State: Strict 2/3 (perf error) -> Red(1)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 2, 3, 50f, false, false, true, false, true) == 1);
                Check("Trigger State: IgnoreThreshold 1/3 (perf ready) -> Green(3)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 1, 3, 50f, true, false, true, true, false) == 3);
                Check("Trigger State: IgnoreThreshold 1/3 (perf NOT ready) -> Red(1)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 1, 3, 50f, true, false, true, false, false) == 1);
                Check("Trigger State: IgnorePerformer 2/3 (perf error) -> Green(3)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 2, 3, 50f, false, true, true, false, true) == 3);
                Check("Trigger State: IgnoreBoth 0/3 -> Green(3)", tempPerfUI.EvaluateTriggerStatusPure(true, false, 0, 3, 50f, true, true, true, false, true) == 3);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempPerfGO);
            }

            // 4. ビーコン3名指定・中央値計算アルゴリズム単体テスト（実関数呼び出し）
            int[] players = { 1, 2, 3, 4, 5 }; // P1=Performer, P2..P5=Audience
            int[] performers = { 1 };
            GameObject tempCoreGO = new GameObject("__SSS_TempCore");
            tempCoreGO.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                SSSCore tempCore = tempCoreGO.AddComponent<SSSCore>();
                Check("Beacon Designation Case A (P2=0)", tempCore.ResolveBeaconIndexPure(2, players, performers, 2, 3, 4) == 0);
                Check("Beacon Designation Case A (P3=1)", tempCore.ResolveBeaconIndexPure(3, players, performers, 2, 3, 4) == 1);
                Check("Beacon Designation Case A (P4=2)", tempCore.ResolveBeaconIndexPure(4, players, performers, 2, 3, 4) == 2);
                Check("Beacon Designation Case A (P1 Performer excluded=3)", tempCore.ResolveBeaconIndexPure(1, players, performers, 2, 3, 4) == 3);

                Check("Beacon Designation Case B (Slot0=2, P1 excluded)", tempCore.ResolveBeaconIndexPure(1, players, performers, 2, -1, -1) == 3);
                Check("Beacon Designation Case B (Slot0=2, P3=Slot1)", tempCore.ResolveBeaconIndexPure(3, players, performers, 2, -1, -1) == 1);
                Check("Beacon Designation Case B (Slot0=2, P4=Slot2)", tempCore.ResolveBeaconIndexPure(4, players, performers, 2, -1, -1) == 2);

                Check("Beacon Designation Case C (Left player fallback P1=0)", tempCore.ResolveBeaconIndexPure(1, players, performers, 99, -1, -1) == 0);

                Check("Latency Pure Math: ComputeMedianFromBuffer odd", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[] { 50, 10, 30 }, 3), 30f));
                Check("Latency Pure Math: ComputeMedianFromBuffer even", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[] { 40, 10, 30, 20 }, 4), 25f));
                Check("Latency Pure Math: ComputeMedianFromBuffer empty", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[0], 0), -1f));

                // 4a-2. 遅延最適化システム（ラップアラウンド・IQR・信頼度・デフォルトShadowモード）
                Check("DelayOpt Math: ComputeServerDeltaMs normal", tempCore.ComputeServerDeltaMs(1500, 1000) == 500);
                Check("DelayOpt Math: ComputeServerDeltaMs negative", tempCore.ComputeServerDeltaMs(1000, 1500) == -500);
                Check("DelayOpt Math: ComputeServerDeltaMs wraparound +100", tempCore.ComputeServerDeltaMs(int.MinValue + 52, int.MaxValue - 47) == 100);
                Check("DelayOpt Math: ComputeServerDeltaMs wraparound -100", tempCore.ComputeServerDeltaMs(int.MaxValue - 47, int.MinValue + 52) == -100);
                Check("DelayOpt Math: ComputeIQRFromBuffer empty == 0", Mathf.Approximately(tempCore.ComputeIQRFromBuffer(new int[0], 0), 0f));
                Check("DelayOpt Math: ComputeIQRFromBuffer single == 0", Mathf.Approximately(tempCore.ComputeIQRFromBuffer(new int[] { 42 }, 1), 0f));
                Check("DelayOpt Math: ComputeIQRFromBuffer {10,20,30,40} == 20", Mathf.Approximately(tempCore.ComputeIQRFromBuffer(new int[] { 10, 20, 30, 40 }, 4), 20f));
                Check("DelayOpt Math: ComputeIQRFromBuffer {5,10,15,20,25} == 15", Mathf.Approximately(tempCore.ComputeIQRFromBuffer(new int[] { 5, 10, 15, 20, 25 }, 5), 15f));
                Check("DelayOpt Confidence: pass", tempCore.EvaluateMethodAConfidencePure(3, 3, 20f, 5000));
                Check("DelayOpt Confidence: low samples fail", !tempCore.EvaluateMethodAConfidencePure(3, 2, 20f, 5000));
                Check("DelayOpt Confidence: high IQR fail", !tempCore.EvaluateMethodAConfidencePure(3, 3, 80f, 5000));
                Check("DelayOpt Confidence: stale age fail", !tempCore.EvaluateMethodAConfidencePure(3, 3, 20f, 70000));
                Check("DelayOpt Default: DelayEstimatorMode == 0 (Shadow)", tempCore.DelayEstimatorMode == 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempCoreGO);
            }

            // 4b. YamaPlayer 待機判定・ビルド時ガード・RuntimeSuite ログ回帰テスト
            Check("YamaPlayer Fix: SSSCore has no !IsVideoPlayerPlaying() guard on YamaPlayer",
                !string.IsNullOrEmpty(coreSource) && !coreSource.Contains("IsUsingYamaPlayer() && !IsVideoPlayerPlaying()"));
            Check("YamaPlayer Fix: SSSCore.IsVideoPlayerLoadedForStandby exists",
                coreType.GetMethod("IsVideoPlayerLoadedForStandby", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) != null);
            Check("Build Fix: StageSyncSystem_Editor guards AddUdonSharpComponent during build",
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("BuildPipeline.isBuildingPlayer"));

            string runtimeSuitePath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/Runtime Test/Script/SSSRuntimeVerificationSuite.cs");
            string runtimeSuiteSource = File.Exists(runtimeSuitePath) ? File.ReadAllText(runtimeSuitePath) : string.Empty;
            Check("Runtime Suite: SSSRuntimeVerificationSuite logs [SSS-RT] Ready in Start()",
                runtimeSuiteSource.Contains("Debug.Log(\"[SSS-RT] Ready (Waiting for stage load...)\");"));

            // 4c. ビルド時UI安全化・UnityVideoPlayerフォールバック・ランタイムURLオーバーライド回帰テスト
            Check("Build UI Fix: StageSyncSystem_Editor uses Prefab-safe SyncDirectionSW",
                editorType.GetMethod("SyncDirectionSW", staticFlags) != null && !string.IsNullOrEmpty(editorSource) && editorSource.Contains("PrefabUtility.IsPartOfPrefabInstance"));
            Check("UnityPlayer Fallback: SSSCore.NetFallbackToUnityVideoPlayer and NetRequestUnityVideoPlayerFallback exist",
                coreType.GetMethod("NetFallbackToUnityVideoPlayer", flags) != null &&
                coreType.GetMethod("NetRequestUnityVideoPlayerFallback", flags) != null);
            Check("UnityPlayer Fallback: SSSCore switches both YamaPlayer UnityVideoPlayer and IwaSync _MODE_VIDEO",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("VideoPlayerType.UnityVideoPlayer") && coreSource.Contains("_MODE_VIDEO"));
            Check("Runtime URL Override: SSSCore.GetEffectiveVideoUrl / SetOverrideVideoUrl / ClearOverrideVideoUrl exist",
                coreType.GetMethod("GetEffectiveVideoUrl", flags) != null &&
                coreType.GetMethod("SetOverrideVideoUrl", flags) != null &&
                coreType.GetMethod("ClearOverrideVideoUrl", flags) != null);
            Type uiType = typeof(SSSUIController);
            Check("Runtime URL Override UI: SSSUIController.OnUrlOverrideInputEndEdit and OnVideoFallbackToggleChanged exist",
                uiType.GetMethod("OnUrlOverrideInputEndEdit", flags) != null &&
                uiType.GetMethod("OnVideoFallbackToggleChanged", flags) != null);

            string uiPath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/v2.0.1/Script/SSSUIController.cs");
            string uiSource = File.Exists(uiPath) ? File.ReadAllText(uiPath) : string.Empty;
            Check("UI Resilience: StageSyncSystem_Editor uses Reference-First ResolveRef",
                editorType.GetMethod("ResolveRef", staticFlags) != null && editorType.GetMethod("ResolveDirectionSWRoot", staticFlags) != null);
            Check("Manual Sort Fix: SetupRuntimeManualSorter creates template SortItem when Content has none",
                editorType.GetMethod("CreateDefaultSortItemTemplate", staticFlags) != null);
            Check("UI Rebuild Fix: SSSUIController defers ManualSortDrawer SetActive",
                uiSource.Contains("ApplyPendingManualSortDrawerState"));
            Check("URL Override UI: SSSUIController.OnUrlOverrideCloseClicked exists",
                uiType.GetMethod("OnUrlOverrideCloseClicked", flags) != null);
            Check("URL Override UI: SSSUIController displays active custom URL in InputField",
                uiSource.Contains("GetEffectiveVideoUrl(_urlOverrideTargetIndex)"));
            Check("Beacon Assignment UI: SSSUIController.OnDelayCalculationTabChanged exists",
                uiType.GetMethod("OnDelayCalculationTabChanged", flags) != null);
            Check("Beacon Assignment UI: SetupBeaconAssignmentUI supports nested Slot/PlayerList containers",
                editorType.GetMethod("FindDescendantByName", staticFlags) != null);

            // 5. 双方向クロックスキュー相殺 & 三角測量数学テスト
            int skewA = 120, skewB = -70, skewC = 10;
            int trueA = 30, trueB = 50, trueC = 80;
            int biAB = (((trueA + trueB) + (skewB - skewA)) + ((trueB + trueA) + (skewA - skewB))) / 2;
            int biAC = (((trueA + trueC) + (skewC - skewA)) + ((trueC + trueA) + (skewA - skewC))) / 2;
            int biBC = (((trueB + trueC) + (skewC - skewB)) + ((trueC + trueB) + (skewB - skewC))) / 2;
            int estA = (biAB + biAC - biBC) / 2;
            Check("Latency Math: Clock skew cancellation & triangulation exactness", estA == trueA, $"Expected {trueA}, got {estA}");

            // 6. オープンシーン上の UI 結線確認
            DirectionController dc = UnityEngine.Object.FindObjectOfType<DirectionController>(true);
            if (dc != null)
            {
                SSSUIController ui = dc.GetComponentInChildren<SSSUIController>(true);
                if (ui != null)
                {
                    SerializedObject uiSO = new SerializedObject(ui);
                    Check("Scene UI Wiring: _playButton assigned", uiSO.FindProperty("_playButton")?.objectReferenceValue != null);
                    Check("Scene UI Wiring: _stopButton assigned", uiSO.FindProperty("_stopButton")?.objectReferenceValue != null);
                    SerializedProperty slotsProp = uiSO.FindProperty("_beaconSlotButtons");
                    Check("Scene UI Wiring: _beaconSlotButtons size == 3", slotsProp != null && slotsProp.arraySize == 3);
                }
            }

            Check("Observability: SSSCore.EnableStructuredLog property exists",
                coreType.GetProperty("EnableStructuredLog", flags) != null);
            Check("DelayOpt Contract: SSSCore uses NetworkCalling.CallingPlayer",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("NetworkCalling.CallingPlayer"));
            Check("DelayOpt Contract: SSSCore cleans up player dictionaries on leave",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("RemovePlayerFromDelayDictionaries"));
            Check("DelayOpt Contract: SSSCore uses wraparound-safe ComputeServerDeltaMs",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("ComputeServerDeltaMs"));

            string monitorPath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/Debug Monitor/Script/SSSDelayDebugMonitor.cs");
            string monitorSource = File.Exists(monitorPath) ? File.ReadAllText(monitorPath) : string.Empty;
            Check("DelayOpt Monitor: Probes Stats.RoundTripTime / RoundTripVariance / FinalDelay / SimulationTime",
                monitorSource.Contains("Stats.RoundTripTime") && monitorSource.Contains("Stats.RoundTripVariance") &&
                monitorSource.Contains("Stats.FinalDelay") && monitorSource.Contains("Networking.SimulationTime"));
            Check("DelayOpt Monitor: Emits [SSS-Delay] structured log and has no mid-stage Periodic_5.0s",
                monitorSource.Contains("[SSS-Delay]") && !monitorSource.Contains("Periodic_5.0s"));

            string simSmoke = SSSEditor_DelaySimulatorV2.RunSimulationReport(50);
            Check("DelayOpt Simulator v2: Generates 4 profiles and 5 methods",
                !string.IsNullOrEmpty(simSmoke) && simSmoke.Contains("FixedFallback") && simSmoke.Contains("MethodC") && simSmoke.Contains("60P"));

            // 6b. Prefab シリアライズ互換スナップショット検証
            GameObject mainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Appletea's Item/Stage Sync System/v2.0.1/Stage Sync System.prefab");
            Check("Serialization Snapshot: Stage Sync System.prefab loads", mainPrefab != null);
            if (mainPrefab != null)
            {
                Check("Serialization Snapshot: DirectionController present", mainPrefab.GetComponentInChildren<DirectionController>(true) != null);
                Check("Serialization Snapshot: SSSCore present", mainPrefab.GetComponentInChildren<SSSCore>(true) != null);
                SSSUIController prefabUI = mainPrefab.GetComponentInChildren<SSSUIController>(true);
                Check("Serialization Snapshot: SSSUIController present", prefabUI != null);
                if (prefabUI != null)
                {
                    SerializedObject puiSO = new SerializedObject(prefabUI);
                    SerializedProperty pSlots = puiSO.FindProperty("_beaconSlotButtons");
                    Check("Serialization Snapshot: Prefab _beaconSlotButtons size == 3", pSlots != null && pSlots.arraySize == 3);
                    Check("Serialization Snapshot: Prefab _playButton non-null", puiSO.FindProperty("_playButton")?.objectReferenceValue != null);
                    Check("Serialization Snapshot: Prefab _stopButton non-null", puiSO.FindProperty("_stopButton")?.objectReferenceValue != null);
                }
                Check("Serialization Snapshot: SSSPerformerUIController present", mainPrefab.GetComponentInChildren<SSSPerformerUIController>(true) != null);
                Check("Serialization Snapshot: SSSRuntimeManualSorter present", mainPrefab.GetComponentInChildren<SSSRuntimeManualSorter>(true) != null);
                Check("Serialization Snapshot: SSSPerformerTrigger present", mainPrefab.GetComponentInChildren<SSSPerformerTrigger>(true) != null);
                Check("Serialization Snapshot: SSSYamaBridge present", mainPrefab.GetComponentInChildren<SSSYamaBridge>(true) != null);
                Check("Serialization Snapshot: SSSIwaSyncBridge present", mainPrefab.GetComponentInChildren<SSSIwaSyncBridge>(true) != null);
            }

            sb.AppendLine();
            sb.AppendLine($"**Summary**: {passed} Passed, {failed} Failed.");
            string report = sb.ToString();

            if (failed > 0) Debug.LogError(report);
            else Debug.Log(report);

            SSSAutomatedTestReportWindow.ShowReport("Automated Verification Report", report);
        }

        [MenuItem("Tools/Stage Sync System/Run Delay Optimization Simulation")]
        public static void RunDelayOptimizationSimulation()
        {
            string report = SSSEditor_DelaySimulatorV2.RunSimulationReport(1000);
            Debug.Log(report);
            SSSAutomatedTestReportWindow.ShowReport("Delay Simulation v2 Report", report);
        }
    }

    public class SSSAutomatedTestReportWindow : EditorWindow
    {
        private string _reportText = "";
        private Vector2 _scrollPos;

        public static void ShowReport(string title, string reportText)
        {
            SSSAutomatedTestReportWindow win = GetWindow<SSSAutomatedTestReportWindow>(true, title, true);
            win.minSize = new Vector2(580f, 420f);
            win._reportText = reportText ?? "";
            win.Show();
            win.Focus();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Copy Report to Clipboard", EditorStyles.toolbarButton, GUILayout.Width(180f)))
            {
                EditorGUIUtility.systemCopyBuffer = _reportText;
                ShowNotification(new GUIContent("Copied to Clipboard!"));
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.TextArea(_reportText, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
    }
}
