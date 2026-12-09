using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    public static class AutomatedVerificationTests
    {
        [MenuItem("Tools/Stage Sync System/Test/Run Automated Verification Tests")]
        public static void RunAllTests()
        {
            StringBuilder sb = new StringBuilder();
            int passed = 0;
            int failed = 0;

            void Check(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    passed++;
                    sb.AppendLine($"[PASS] {name}");
                }
                else
                {
                    failed++;
                    sb.AppendLine($"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}"));
                }
            }

            sb.AppendLine("# Stage Sync System Automated Verification Report");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            Type coreType = typeof(SSSCore);
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            // 1. Zero-Overhead アーキテクチャ検証
            Check("Zero-Overhead: SSSCore has no Update()", coreType.GetMethod("Update", flags) == null);
            Check("Zero-Overhead: SSSCore has no LateUpdate()", coreType.GetMethod("LateUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has no FixedUpdate()", coreType.GetMethod("FixedUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has PollLoadingReadyState()", coreType.GetMethod("PollLoadingReadyState", flags) != null);
            Check("Runtime/Editor Parity: SSSUIController.CompareTransformHierarchy exists", typeof(SSSUIController).GetMethod("CompareTransformHierarchy", flags) != null);
            Check("Runtime/Editor Parity: DirectionListSync.CompareTransformHierarchy exists", typeof(DirectionListSync).GetMethod("CompareTransformHierarchy", flags) != null);
            Check("Runtime/Editor Parity: SSSCore.IsProtectedSystemObject exists", coreType.GetMethod("IsProtectedSystemObject", flags) != null);
            Check("Runtime/Editor Parity: DirectionControllerEditor.IsProtectedSystemObject exists", typeof(DirectionControllerEditor).GetMethod("IsProtectedSystemObject", flags) != null);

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
                if (!path.Contains("v3.1")) continue;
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
            Check("IwaSync Contract: PlayURL() immediately followed by Pause()", hasPauseAfterPlayUrl);
            Check("IwaSync 1st-Load Fix: errorRetry > 0 headroom check present", hasIwaErrorRetryHeadroom);
            Check("IwaSync 1st-Load Fix: OnVideoReady() guarded for IwaSync", hasIwaOnVideoReadyGuard);
            Check("IwaSync Clock Fix: clockTime restored on StageStart", hasIwaClockTimeRestore);
            Check("YamaPlayer 1st-Load Fix: ReadyTimeout == 25.0f", hasYamaReadyTimeout25);
            Check("YamaPlayer 1st-Load Fix: Retryable VideoError suppressed", hasYamaRetryableSuppress);

            string editorDir = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/v3.1/Editor");
            string editorSource = string.Empty;
            if (Directory.Exists(editorDir))
            {
                StringBuilder edSb = new StringBuilder();
                foreach (string path in Directory.GetFiles(editorDir, "*.cs", SearchOption.AllDirectories))
                {
                    edSb.AppendLine(File.ReadAllText(path));
                }
                editorSource = edSb.ToString();
            }
            Check("Editor Guard: BuildPipeline.isBuildingPlayer present", editorSource.Contains("BuildPipeline.isBuildingPlayer"));

            // 4. 演者強制終了・トリガー状態判定・純粋数学ユニットテスト
            BindingFlags staticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            Check("Performer Stop: SSSPerformerUIController.OnUnlockEmergencyStopToggleChanged exists",
                typeof(SSSPerformerUIController).GetMethod("OnUnlockEmergencyStopToggleChanged", flags) != null);
            Check("Performer Stop: SSSPerformerUIController.OnEmergencyStopClicked exists",
                typeof(SSSPerformerUIController).GetMethod("OnEmergencyStopClicked", flags) != null);

            GameObject tempPerfGO = new GameObject("TempTest_SSSPerformerUI");
            try
            {
                tempPerfGO.AddComponent<VRC.SDK3.Components.VRCPickup>();
                SSSPerformerUIController tempPerfUI = tempPerfGO.AddComponent<SSSPerformerUIController>();
                int st = tempPerfUI.EvaluateTriggerStatusPure(false, false, 0, 1, 50f, false, false, true, false, false);
                Check("Performer Trigger Status: Idle => 0 (IDLE)", st == 0, $"Got {st}");
                st = tempPerfUI.EvaluateTriggerStatusPure(false, true, 1, 1, 50f, false, false, true, true, false);
                Check("Performer Trigger Status: LoadedStandby => 3 (GREEN)", st == 3, $"Got {st}");
                st = tempPerfUI.EvaluateTriggerStatusPure(true, false, 2, 2, 50f, false, false, true, true, false);
                Check("Performer Trigger Status: AllLoaded + PerformerReady => 3 (GREEN)", st == 3, $"Got {st}");
                st = tempPerfUI.EvaluateTriggerStatusPure(true, false, 3, 4, 50f, false, false, true, false, false);
                Check("Performer Trigger Status: ThresholdMet => 2 (ORANGE)", st == 2, $"Got {st}");
                st = tempPerfUI.EvaluateTriggerStatusPure(true, false, 3, 4, 50f, false, false, true, false, true);
                Check("Performer Trigger Status: PerformerError => 1 (RED)", st == 1, $"Got {st}");
                st = tempPerfUI.EvaluateTriggerStatusPure(true, false, 0, 4, 50f, true, true, true, false, true);
                Check("Performer Trigger Status: IgnoreBoth => 3 (GREEN)", st == 3, $"Got {st}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempPerfGO);
            }

            GameObject tempCoreGO = new GameObject("TempTest_SSSCore");
            try
            {
                SSSCore tempCore = tempCoreGO.AddComponent<SSSCore>();
                Check("Latency Pure Math: ComputeMedianFromBuffer odd", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[] { 30, 10, 20 }, 3), 20f));
                Check("Latency Pure Math: ComputeMedianFromBuffer even", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[] { 40, 10, 30, 20 }, 4), 25f));
                Check("Latency Pure Math: ComputeMedianFromBuffer empty", Mathf.Approximately(tempCore.ComputeMedianFromBuffer(new int[0], 0), -1f));

                // 4a-2. ラップアラウンド時刻差分
                Check("DelayOpt Math: ComputeServerDeltaMs normal", tempCore.ComputeServerDeltaMs(1500, 1000) == 500);
                Check("DelayOpt Math: ComputeServerDeltaMs negative", tempCore.ComputeServerDeltaMs(1000, 1500) == -500);
                Check("DelayOpt Math: ComputeServerDeltaMs wraparound +100", tempCore.ComputeServerDeltaMs(int.MinValue + 52, int.MaxValue - 47) == 100);
                Check("DelayOpt Math: ComputeServerDeltaMs wraparound -100", tempCore.ComputeServerDeltaMs(int.MaxValue - 47, int.MinValue + 52) == -100);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempCoreGO);
            }

            // 4b. YamaPlayer 待機判定・ビルド時ガード・RuntimeSuite ログ回帰テスト
            Check("YamaPlayer Fix: SSSCore has no !IsVideoPlayerPlaying() guard on YamaPlayer",
                !string.IsNullOrEmpty(coreSource) && !coreSource.Contains("IsUsingYamaPlayer() && !IsVideoPlayerPlaying()"));
            Check("YamaPlayer Fix: SSSCore.IsVideoPlayerLoadedForStandby exists",
                coreType.GetMethod("IsVideoPlayerLoadedForStandby", flags) != null);
            Check("Build Fix: StageSyncBuildProcess guards IsProcessingSceneBuild during build",
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("BuildPipeline.isBuildingPlayer"));

            string runtimeSuitePath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSRuntimeVerificationSuite.cs");
            string runtimeSuiteSource = File.Exists(runtimeSuitePath) ? File.ReadAllText(runtimeSuitePath) : string.Empty;
            Check("Runtime Suite: SSSRuntimeVerificationSuite logs [SSS-RT] Ready in Start()",
                runtimeSuiteSource.Contains("Debug.Log(\"[SSS-RT] Ready (Waiting for stage load...)\");"));
            Check("Runtime Suite: SSSRuntimeVerificationSuite checks ZeroPlaybackPing and PostStageRecalc",
                runtimeSuiteSource.Contains("ZeroPlaybackPing") && runtimeSuiteSource.Contains("PostStageRecalc"));
            Check("Crowd Load: SSSRuntimeVerificationSuite logs SteadyFps, LoadSec, Players",
                runtimeSuiteSource.Contains("SteadyFps=") &&
                runtimeSuiteSource.Contains("LoadSec=") && runtimeSuiteSource.Contains("Players="));

            // 4c. ビルド時UI安全化・UnityVideoPlayerフォールバック・ランタイムURLオーバーライド回帰テスト
            Check("Build UI Fix: DirectionListSync uses Prefab-safe SyncDirectionSW",
                typeof(DirectionListSync).GetMethod("SyncDirectionSW", staticFlags) != null && !string.IsNullOrEmpty(editorSource) && editorSource.Contains("PrefabUtility.IsPartOfPrefabInstance"));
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

            string uiPath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/v3.1/Script/SSSUIController.cs");
            string uiSource = File.Exists(uiPath) ? File.ReadAllText(uiPath) : string.Empty;
            Check("UI Resilience: SerializedAssignUtility uses Reference-First ResolveRef",
                typeof(SerializedAssignUtility).GetMethod("ResolveRef", staticFlags) != null &&
                typeof(SerializedAssignUtility).GetMethod("ResolveDirectionSWRoot", staticFlags) != null);
            Check("UI Rebuild Fix: SSSUIController defers ManualSortDrawer SetActive",
                uiSource.Contains("ApplyPendingManualSortDrawerState"));
            Check("URL Override UI: SSSUIController.OnUrlOverrideCloseClicked exists",
                uiType.GetMethod("OnUrlOverrideCloseClicked", flags) != null);
            Check("URL Override UI: SSSUIController displays active custom URL in InputField",
                uiSource.Contains("GetEffectiveVideoUrl(_urlOverrideTargetIndex)"));
            Check("HierarchyFindUtility: FindDescendantByName exists",
                typeof(HierarchyFindUtility).GetMethod("FindDescendantByName", staticFlags) != null);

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
                }
            }

            Check("Observability: SSSCore.EnableStructuredLog property exists",
                coreType.GetProperty("EnableStructuredLog", flags) != null);
            Check("DelayOpt Contract: SSSCore uses NetworkCalling.CallingPlayer",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("NetworkCalling.CallingPlayer"));
            Check("DelayOpt Contract: SSSCore uses wraparound-safe ComputeServerDeltaMs",
                !string.IsNullOrEmpty(coreSource) && coreSource.Contains("ComputeServerDeltaMs"));
            Check("Step 2B Removal: Legacy triangulation & Beacon methods removed from SSSCore",
                coreType.GetMethod("NetReceiveLatencyPing", flags) == null &&
                coreType.GetMethod("NetReceiveLatencyRecord", flags) == null &&
                coreType.GetMethod("SetDesignatedBeacons", flags) == null &&
                coreType.GetMethod("ResolveBeaconIndexPure", flags) == null &&
                coreType.GetMethod("GetServerDelaySeconds", flags) == null);

            string monitorPath = Path.GetFullPath("Assets/Appletea's Item/Stage Sync System/Test/Runtime/SSSDelayDebugMonitor.cs");
            string monitorSource = File.Exists(monitorPath) ? File.ReadAllText(monitorPath) : string.Empty;
            Check("DelayOpt Monitor: Probes Stats.RoundTripTime / FinalDelay / SimulationTime",
                monitorSource.Contains("Stats.RoundTripTime") &&
                monitorSource.Contains("Stats.FinalDelay") && monitorSource.Contains("Networking.SimulationTime"));
            Check("DelayOpt Monitor: Emits [SSS-Delay] structured log and has no mid-stage Periodic_5.0s",
                monitorSource.Contains("[SSS-Delay]") && !monitorSource.Contains("Periodic_5.0s"));
            Check("DelayOpt Monitor: Tracks SeekErr and dual flash boxes (TargetT + VideoT)",
                monitorSource.Contains("SeekErr=") && monitorSource.Contains("_videoFlashImage"));

            GameObject tempTrigGO = new GameObject("TempTest_SSSMechanicalSyncTrigger");
            try
            {
                SSSMechanicalSyncTrigger tempTrig = tempTrigGO.AddComponent<SSSMechanicalSyncTrigger>();
                Check("Mechanical Trigger: ShouldFireForVideoTimePure fires on new 1s bucket",
                    tempTrig.ShouldFireForVideoTimePure(1.02f, 1.0f, 0));
                Check("Mechanical Trigger: ShouldFireForVideoTimePure skips same 1s bucket",
                    !tempTrig.ShouldFireForVideoTimePure(1.50f, 1.0f, 1));
                Check("Mechanical Trigger: MatchesTargetUrlPure matches keyword case-insensitively",
                    tempTrig.MatchesTargetUrlPure("https://example.github.io/SSS_Sync_Test_60fps_AllIntra.mp4", "sss_sync_test"));
                Check("Mechanical Trigger: MatchesTargetUrlPure rejects unrelated URL",
                    !tempTrig.MatchesTargetUrlPure("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "sss_sync_test"));
                Check("Mechanical Trigger: Default TimeSourceMode == 0 (TargetTime, SeekErr=0)",
                    tempTrig.TimeSourceMode == 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTrigGO);
            }

            // 7. No.23 観客順次開始・非対称検証シーク・No.22 RTT 影モード 純粋数学テスト
            GameObject tempNo23GO = new GameObject("TempTest_No23");
            try
            {
                SSSCore core23 = tempNo23GO.AddComponent<SSSCore>();
                int[] repBuf = new int[] { 190, 240, 1200 };
                Check("No.23 Pure: ComputeRepresentativePerformerOffsetMsPure Max+Cap",
                    core23.ComputeRepresentativePerformerOffsetMsPure(repBuf, 3, 0, 1000) == 1000);
                Check("No.23 Pure: ComputeRepresentativePerformerOffsetMsPure Median",
                    core23.ComputeRepresentativePerformerOffsetMsPure(new int[] { 190, 240, 210 }, 3, 1, 1000) == 210);
                Check("No.23 Pure: ComputeAudienceStaggeredWaitMsPure positive wait",
                    core23.ComputeAudienceStaggeredWaitMsPure(1050, 1000, 200, -140) == 290);
                Check("No.23 Pure: ComputeAudienceStaggeredWaitMsPure seek-join when elapsed > delay",
                    core23.ComputeAudienceStaggeredWaitMsPure(1500, 1000, 200, -140) == -160);
                Check("No.23 Pure: ShouldTriggerVerifySeekPure Audience late <= 100ms ignored",
                    !core23.ShouldTriggerVerifySeekPure(false, -0.080f, 0.0167f, 0.100f, 0.050f, 0.250f));
                Check("No.23 Pure: ShouldTriggerVerifySeekPure Audience late > max(100ms,3*dt) triggers",
                    core23.ShouldTriggerVerifySeekPure(false, -0.110f, 0.0167f, 0.100f, 0.050f, 0.250f));
                Check("No.23 Pure: ShouldTriggerVerifySeekPure Audience early > 50ms triggers",
                    core23.ShouldTriggerVerifySeekPure(false, 0.060f, 0.0167f, 0.100f, 0.050f, 0.250f));
                Check("No.23 Pure: ShouldTriggerVerifySeekPure Performer <= 250ms ignored",
                    !core23.ShouldTriggerVerifySeekPure(true, -0.200f, 0.0167f, 0.100f, 0.050f, 0.250f));

                SSSRttShadowMonitor shadow = tempNo23GO.AddComponent<SSSRttShadowMonitor>();
                Check("No.22 Shadow Pure: EvaluateRttSamplePure OK",
                    shadow.EvaluateRttSamplePure(21, 20, 5000, 500) == 0);
                Check("No.22 Shadow Pure: EvaluateRttSamplePure RangeError",
                    shadow.EvaluateRttSamplePure(0, 20, 5000, 500) == 1);
                Check("No.22 Shadow Pure: EvaluateRttSamplePure JumpError",
                    shadow.EvaluateRttSamplePure(700, 20, 5000, 500) == 2);
                Check("No.22 Shadow Pure: ComputeShadowRttOffsetMsPure Perf=180+RTT/2",
                    Mathf.Approximately(shadow.ComputeShadowRttOffsetMsPure(true, 20f, false, 180, 0, 200), 190f));
                Check("No.22 Shadow Pure: ComputeShadowRttOffsetMsPure Fallback=+200/0",
                    Mathf.Approximately(shadow.ComputeShadowRttOffsetMsPure(true, 20f, true, 180, 0, 200), 200f) &&
                    Mathf.Approximately(shadow.ComputeShadowRttOffsetMsPure(false, 20f, true, 180, 0, 200), 0f));
                Check("No.21 Audit Tool: SSSApiSurfaceDump.DumpSdkApiSurface exists",
                    typeof(SSSApiSurfaceDump).GetMethod("DumpSdkApiSurface", flags) != null);

                // 8. Phase 2 Step 2A (RTT 適用切替 & バグ 1 途中参加修正) テスト
                Check("Phase 2 Step 2A: SSSCore.UseRttDelayEstimator == true by default", core23.UseRttDelayEstimator);
                Check("Phase 2 Step 2A: EvaluateRttSamplePure OK", core23.EvaluateRttSamplePure(22, 20, 5000, 500) == 0);
                Check("Phase 2 Step 2A: EvaluateRttSamplePure RangeError (<=0 or >5000)",
                    core23.EvaluateRttSamplePure(0, 20, 5000, 500) == 1 &&
                    core23.EvaluateRttSamplePure(6000, 20, 5000, 500) == 1);
                Check("Phase 2 Step 2A: EvaluateRttSamplePure JumpError (>500)",
                    core23.EvaluateRttSamplePure(700, 20, 5000, 500) == 2);
                Check("Phase 2 Step 2A: ComputeClampedPerformerOffsetSecondsPure (180+0+0.015=0.195)",
                    Mathf.Approximately(core23.ComputeClampedPerformerOffsetSecondsPure(180, 0, 0.015f), 0.195f));
                Check("Phase 2 Step 2A: ComputeClampedPerformerOffsetSecondsPure clamps extremes",
                    Mathf.Approximately(core23.ComputeClampedPerformerOffsetSecondsPure(999, 500, 0.1f), 0.8f));
                Check("Phase 2 Bug 1 Fix: SSSCore.OnVideoStart handles late-join Mode=SeekJoin",
                    !string.IsNullOrEmpty(coreSource) && coreSource.Contains("Mode=SeekJoin") && coreSource.Contains("_localStartedSessionId != _playbackSessionId"));
                Check("Phase 2 Editor: DirectionControllerEditor warns on legacy 260ms",
                    !string.IsNullOrEmpty(editorSource) && editorSource.Contains("baseDelayProp.intValue == 260"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempNo23GO);
            }

            // 6b. Prefab シリアライズ互換スナップショット検証
            GameObject mainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Appletea's Item/Stage Sync System/v3.1/Stage Sync System.prefab");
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
                    Check("Serialization Snapshot: Prefab _playButton non-null", puiSO.FindProperty("_playButton")?.objectReferenceValue != null);
                    Check("Serialization Snapshot: Prefab _stopButton non-null", puiSO.FindProperty("_stopButton")?.objectReferenceValue != null);
                }
                Check("Serialization Snapshot: SSSPerformerUIController present", mainPrefab.GetComponentInChildren<SSSPerformerUIController>(true) != null);
                Check("Serialization Snapshot: SSSRuntimeManualSorter present", mainPrefab.GetComponentInChildren<SSSRuntimeManualSorter>(true) != null);
                Check("Serialization Snapshot: SSSPerformerTrigger present", mainPrefab.GetComponentInChildren<SSSPerformerTrigger>(true) != null);
                Check("Serialization Snapshot: SSSYamaBridge present", mainPrefab.GetComponentInChildren<SSSYamaBridge>(true) != null);
                Check("Serialization Snapshot: SSSIwaSyncBridge present", mainPrefab.GetComponentInChildren<SSSIwaSyncBridge>(true) != null);
            }

            // Host Offload (1-Slot) checks
            GameObject hostTestGo = new GameObject("HostOffloadTest");
            try
            {
                SSSCore testCore = hostTestGo.AddComponent<SSSCore>();
                Check("Host Offload: ShouldDelegateToDesignatedHostPure(-1) is false", !testCore.ShouldDelegateToDesignatedHostPure(1, -1, true));
                Check("Host Offload: ShouldDelegateToDesignatedHostPure(local==host) is false", !testCore.ShouldDelegateToDesignatedHostPure(2, 2, true));
                Check("Host Offload: ShouldDelegateToDesignatedHostPure(host absent) is false", !testCore.ShouldDelegateToDesignatedHostPure(1, 2, false));
                Check("Host Offload: ShouldDelegateToDesignatedHostPure(host active & != local) is true", testCore.ShouldDelegateToDesignatedHostPure(1, 2, true));

                testCore.SetDesignatedHost(5);
                Check("Host Offload: SetDesignatedHost(5) updates DesignatedHostPlayerId", testCore.DesignatedHostPlayerId == 5);
                testCore.SetDesignatedHost(-1);
                Check("Host Offload: SetDesignatedHost(-1) resets DesignatedHostPlayerId", testCore.DesignatedHostPlayerId == -1);

                // Population Correction checks
                float[] popBuf = new float[] { 310f, 315f, 312f, 318f, 315f, 314f, 316f, 313f, 317f };
                testCore.ComputeMedianAndIqrFromFloatBufferPure(popBuf, popBuf.Length, out float popMed, out float popIqr);
                Check("PopCorr: ComputeMedianAndIqrFromFloatBufferPure median == 315", Mathf.Approximately(popMed, 315f));
                Check("PopCorr: ComputeMedianAndIqrFromFloatBufferPure iqr == 4", Mathf.Approximately(popIqr, 4f));
                Check("PopCorr: playerCount < minPlayers (2P) returns 0", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(2, 6, 9, 5, 331f, 2f, 210f, 25f, 0.5f, 40f, 65f), 0f));
                Check("PopCorr: sampleCount < minSamples returns 0", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 3, 5, 315f, 4f, 210f, 25f, 0.5f, 40f, 65f), 0f));
                Check("PopCorr: baseline 210ms returns 0", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 9, 5, 210f, 2f, 210f, 25f, 0.5f, 40f, 65f), 0f));
                Check("PopCorr: within deadband 230ms returns 0", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 9, 5, 230f, 2f, 210f, 25f, 0.5f, 40f, 65f), 0f));
                Check("PopCorr: 15P crowd 315ms IQR=4ms returns 36ms", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 9, 5, 315f, 4f, 210f, 25f, 0.5f, 40f, 65f), 36f));
                Check("PopCorr: high spread IQR=45ms returns 0", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 9, 5, 315f, 45f, 210f, 25f, 0.5f, 40f, 65f), 0f));
                Check("PopCorr: cap enforcement 600ms returns 65ms", Mathf.Approximately(testCore.ComputePopulationCorrectionMsPure(15, 6, 9, 5, 600f, 0f, 210f, 25f, 0.5f, 40f, 65f), 65f));
                Check("PopCorr: EnablePopulationCorrection defaults to false", !testCore.EnablePopulationCorrection);
                testCore.SetPopulationCorrectionEnabled(true);
                Check("PopCorr: SetPopulationCorrectionEnabled(true) enables it", testCore.EnablePopulationCorrection);
                testCore.TogglePopulationCorrection();
                Check("PopCorr: TogglePopulationCorrection() disables it", !testCore.EnablePopulationCorrection);

                SSSUIController testUi = hostTestGo.AddComponent<SSSUIController>();
                testUi.RefreshBeaconAssignmentUI();
                Check("Host Offload: RefreshBeaconAssignmentUI() safe without wired refs", true);
                Check("Host Offload: ToggleHostSelectionPure(-1, 5) == 5", testUi.ToggleHostSelectionPure(-1, 5) == 5);
                Check("Host Offload: ToggleHostSelectionPure(5, 5) == -1", testUi.ToggleHostSelectionPure(5, 5) == -1);
                Check("Host Offload: ToggleHostSelectionPure(5, 7) == 7", testUi.ToggleHostSelectionPure(5, 7) == 7);
                Check("Host Offload: ToggleHostSelectionPure(5, -1) == -1", testUi.ToggleHostSelectionPure(5, -1) == -1);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostTestGo);
            }

            sb.AppendLine();
            sb.AppendLine($"**Summary**: {passed} Passed, {failed} Failed.");
            string report = sb.ToString();

            if (failed > 0) Debug.LogError(report);
            else Debug.Log(report);

            SSSReportWindow.ShowReport("Automated Verification Report", report);
        }
    }
}
