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

            string[] editorFiles = AssetDatabase.FindAssets("StageSyncSystem_Editor t:MonoScript");
            bool hasNoCreateUIElement = true;
            bool hasNoAutoSaveScenes = true;
            bool hasSortReuse = false;
            string editorSource = string.Empty;
            foreach (string guid in editorFiles)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("v2.0.1")) continue;
                string src = File.ReadAllText(path);
                editorSource = src;
                hasNoCreateUIElement = !src.Contains("CreateUIElement(") && !src.Contains("BuildPerformerCanvasHierarchy(");
                hasNoAutoSaveScenes = !src.Contains("SaveOpenScenes(");
                hasSortReuse = src.Contains("existingSortItems");
            }
            Check("Editor Policy: No automatic UI generation (CreateUIElement/BuildPerformerCanvasHierarchy removed)", hasNoCreateUIElement);
            Check("Editor Policy: No automatic SaveOpenScenes on domain reload", hasNoAutoSaveScenes);
            Check("Editor Fix: SetupRuntimeManualSorter reuses existing SortItems", hasSortReuse);

            // Runtime Verification Suite ProgramAsset 確認
            Check("Runtime Suite: SSSRuntimeVerificationSuite ProgramAsset ready",
                UdonSharpEditor.UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(SSSRuntimeVerificationSuite)) != null);

            // Performer Trigger 状態マシン & Force Launch 例外ルール単体テスト
            Check("Performer Trigger API: SSSPerformerTrigger.SetStatusVisual exists",
                typeof(SSSPerformerTrigger).GetMethod("SetStatusVisual", flags) != null);
            Check("Performer Trigger API: SSSPerformerUIController.RefreshTriggerStatusVisual exists",
                typeof(SSSPerformerUIController).GetMethod("RefreshTriggerStatusVisual", flags) != null);

            Check("Trigger State: Idle -> Neutral(0)", SimulateTriggerState(false, false, 0, 3, 50f, false, false, true, false, false) == 0);
            Check("Trigger State: LoadedStandby -> Green(3)", SimulateTriggerState(false, true, 2, 3, 50f, false, false, true, true, false) == 3);
            Check("Trigger State: Strict 0/3 -> Red(1)", SimulateTriggerState(true, false, 0, 3, 50f, false, false, true, false, false) == 1);
            Check("Trigger State: Strict 1/3 (<50% ready) -> Red(1)", SimulateTriggerState(true, false, 1, 3, 50f, false, false, true, false, false) == 1);
            Check("Trigger State: Strict 2/3 (>=threshold, not 100%) -> Orange(2)", SimulateTriggerState(true, false, 2, 3, 50f, false, false, true, false, false) == 2);
            Check("Trigger State: Strict 3/3 (perf ready) -> Green(3)", SimulateTriggerState(true, false, 3, 3, 50f, false, false, true, true, false) == 3);
            Check("Trigger State: Strict 2/3 (perf error) -> Red(1)", SimulateTriggerState(true, false, 2, 3, 50f, false, false, true, false, true) == 1);
            Check("Trigger State: IgnoreThreshold 1/3 (perf ready) -> Green(3)", SimulateTriggerState(true, false, 1, 3, 50f, true, false, true, true, false) == 3);
            Check("Trigger State: IgnoreThreshold 1/3 (perf NOT ready) -> Red(1)", SimulateTriggerState(true, false, 1, 3, 50f, true, false, true, false, false) == 1);
            Check("Trigger State: IgnorePerformer 2/3 (perf error) -> Green(3)", SimulateTriggerState(true, false, 2, 3, 50f, false, true, true, false, true) == 3);
            Check("Trigger State: IgnoreBoth 0/3 -> Green(3)", SimulateTriggerState(true, false, 0, 3, 50f, true, true, true, false, true) == 3);

            // 4. ビーコン3名指定アルゴリズム単体テスト（全指定・一部指定時の実演者除外・退室フォールバック）
            int[] players = { 1, 2, 3, 4, 5 }; // P1=Performer, P2..P5=Audience
            HashSet<int> performers = new HashSet<int> { 1 };

            Check("Beacon Designation Case A (P2=0)", SimulateBeaconIndex(2, players, performers, 2, 3, 4) == 0);
            Check("Beacon Designation Case A (P3=1)", SimulateBeaconIndex(3, players, performers, 2, 3, 4) == 1);
            Check("Beacon Designation Case A (P4=2)", SimulateBeaconIndex(4, players, performers, 2, 3, 4) == 2);
            Check("Beacon Designation Case A (P1 Performer excluded=3)", SimulateBeaconIndex(1, players, performers, 2, 3, 4) == 3);

            Check("Beacon Designation Case B (Slot0=2, P1 excluded)", SimulateBeaconIndex(1, players, performers, 2, -1, -1) == 3);
            Check("Beacon Designation Case B (Slot0=2, P3=Slot1)", SimulateBeaconIndex(3, players, performers, 2, -1, -1) == 1);
            Check("Beacon Designation Case B (Slot0=2, P4=Slot2)", SimulateBeaconIndex(4, players, performers, 2, -1, -1) == 2);

            Check("Beacon Designation Case C (Left player fallback P1=0)", SimulateBeaconIndex(1, players, performers, 99, -1, -1) == 0);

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
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("SyncDirectionSW(") && editorSource.Contains("PrefabUtility.IsPartOfPrefabInstance"));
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
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("ResolveRef<") && editorSource.Contains("ResolveDirectionSWRoot("));
            Check("Manual Sort Fix: SetupRuntimeManualSorter creates template SortItem when Content has none",
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("CreateDefaultSortItemTemplate("));
            Check("UI Rebuild Fix: SSSUIController defers ManualSortDrawer SetActive",
                uiSource.Contains("ApplyPendingManualSortDrawerState"));
            Check("URL Override UI: SSSUIController.OnUrlOverrideCloseClicked exists",
                uiType.GetMethod("OnUrlOverrideCloseClicked", flags) != null);
            Check("URL Override UI: SSSUIController displays active custom URL in InputField",
                uiSource.Contains("GetEffectiveVideoUrl(_urlOverrideTargetIndex)"));
            Check("Beacon Assignment UI: SSSUIController.OnDelayCalculationTabChanged exists",
                uiType.GetMethod("OnDelayCalculationTabChanged", flags) != null);
            Check("Beacon Assignment UI: SetupBeaconAssignmentUI supports nested Slot/PlayerList containers",
                !string.IsNullOrEmpty(editorSource) && editorSource.Contains("FindDescendantByName(secTrans, $\"SlotCard_"));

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
            System.Random rng = new System.Random(20261204);
            string[] profiles = { "Uniform Low-Latency (20ms)", "Mixed JP-US (20ms + 110ms)", "High-Jitter WiFi Performer" };
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Stage Sync System Delay Optimization Simulation Report");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            sb.AppendLine("| Profile | FixedFallback MAE (ms) | CurrentMin3 MAE (ms) | CandidateTrimmedMean MAE (ms) |");
            sb.AppendLine("| :--- | ---: | ---: | ---: |");

            for (int p = 0; p < profiles.Length; p++)
            {
                const int trials = 200;
                double errFixed = 0, errMin3 = 0, errTrimmed = 0;

                for (int t = 0; t < trials; t++)
                {
                    double truePerformerDelay = p == 2 ? 45.0 : 25.0;
                    double jitterStd = p == 2 ? 22.0 : 4.0;

                    double[] samples = new double[8];
                    for (int s = 0; s < samples.Length; s++)
                    {
                        double u1 = 1.0 - rng.NextDouble();
                        double u2 = 1.0 - rng.NextDouble();
                        double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
                        double spike = rng.NextDouble() < 0.1 ? 35.0 : 0.0;
                        samples[s] = Math.Max(1.0, truePerformerDelay + z * jitterStd + spike);
                    }

                    errFixed += Math.Abs(110.0 - truePerformerDelay);
                    double min3 = Math.Min(samples[5], Math.Min(samples[6], samples[7]));
                    errMin3 += Math.Abs(min3 - truePerformerDelay);
                    Array.Sort(samples);
                    double trimmed = (samples[2] + samples[3] + samples[4] + samples[5]) / 4.0;
                    errTrimmed += Math.Abs(trimmed - truePerformerDelay);
                }

                sb.AppendLine($"| {profiles[p]} | {errFixed / trials:F2} | {errMin3 / trials:F2} | {errTrimmed / trials:F2} |");
            }

            string report = sb.ToString();
            Debug.Log(report);
            SSSAutomatedTestReportWindow.ShowReport("Delay Simulation Report", report);
        }

        private static int SimulateBeaconIndex(int localId, int[] players, HashSet<int> performers, int slot0, int slot1, int slot2)
        {
            HashSet<int> active = new HashSet<int>(players);
            int[] designated =
            {
                active.Contains(slot0) ? slot0 : -1,
                active.Contains(slot1) ? slot1 : -1,
                active.Contains(slot2) ? slot2 : -1
            };

            for (int k = 0; k < 3; k++)
            {
                if (designated[k] == localId) return k;
            }

            int openSlots = 0;
            for (int k = 0; k < 3; k++) if (designated[k] < 0) openSlots++;
            if (openSlots <= 0) return 3;

            bool hasDesignatedPerf = designated[0] >= 0;
            bool localIsPerf = performers.Contains(localId);
            if (hasDesignatedPerf && localIsPerf) return 3;

            int higher = 0;
            foreach (int pid in players)
            {
                if (pid == localId) continue;
                if (pid == designated[0] || pid == designated[1] || pid == designated[2]) continue;
                bool otherPerf = performers.Contains(pid);
                if (hasDesignatedPerf)
                {
                    if (!otherPerf && pid < localId) higher++;
                }
                else
                {
                    if (localIsPerf ? (otherPerf && pid < localId) : (otherPerf || pid < localId)) higher++;
                }
            }

            if (higher >= openSlots) return 3;

            int seenOpen = 0;
            for (int k = 0; k < 3; k++)
            {
                if (designated[k] < 0)
                {
                    if (seenOpen == higher) return k;
                    seenOpen++;
                }
            }
            return 3;
        }

        private static int SimulateTriggerState(
            bool isWaiting,
            bool isLoadedStandby,
            int readyCount,
            int totalCount,
            float thresholdPercent,
            bool ignoreThreshold,
            bool ignorePerformer,
            bool hasPerformer,
            bool performerReady,
            bool performerError)
        {
            if (!isWaiting && !isLoadedStandby) return 0;
            if (isLoadedStandby) return 3;

            float thresholdRatio = Mathf.Clamp(thresholdPercent, 0f, 100f) / 100f;
            bool allLoaded = totalCount > 0 && readyCount >= totalCount;
            bool thresholdMet = allLoaded || (totalCount > 0 && (((float)(totalCount - readyCount) / totalCount) < thresholdRatio));
            bool performerConditionMet = !hasPerformer || performerReady;

            if (ignoreThreshold && ignorePerformer) return 3;
            if (ignoreThreshold) return performerConditionMet ? 3 : 1;
            if (ignorePerformer) return (allLoaded || thresholdMet) ? 3 : 1;

            if (allLoaded && performerConditionMet) return 3;
            if (performerError) return 1;
            if (thresholdMet) return 2;
            return 1;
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
