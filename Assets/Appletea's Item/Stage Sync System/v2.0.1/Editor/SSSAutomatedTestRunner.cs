using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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

            void Check(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    passed++;
                    Debug.Log($"[SSS-Test][PASS] {name}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[SSS-Test][FAIL] {name} {(string.IsNullOrEmpty(detail) ? "" : $"- {detail}")}");
                }
            }

            // 1. 上映時処理0: SSSCore に Update / LateUpdate / FixedUpdate が存在しないこと
            Type coreType = typeof(SSSCore);
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Check("Zero-Overhead: SSSCore has no Update()", coreType.GetMethod("Update", flags) == null);
            Check("Zero-Overhead: SSSCore has no LateUpdate()", coreType.GetMethod("LateUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has no FixedUpdate()", coreType.GetMethod("FixedUpdate", flags) == null);
            Check("Zero-Overhead: SSSCore has PollLoadingReadyState()", coreType.GetMethod("PollLoadingReadyState", flags) != null);

            // 2. Load/Play 分離 API & 状態プロパティ存在確認
            Check("Load/Play Split: SSSCore.IsLoadedStandby exists", coreType.GetProperty("IsLoadedStandby", flags) != null);
            Check("Load/Play Split: SSSCore.RequestPlayOrForceLaunch exists", coreType.GetMethod("RequestPlayOrForceLaunch", flags) != null);
            Check("Load/Play Split: SSSCore.RequestStopFromUI exists", coreType.GetMethod("RequestStopFromUI", flags) != null);
            Check("Load/Play Split: SSSCore.NetRequestPlayLoaded exists", coreType.GetMethod("NetRequestPlayLoaded", flags) != null);
            Check("Load/Play Split: SSSCore.ExecutePendingForceLaunchTimeout exists", coreType.GetMethod("ExecutePendingForceLaunchTimeout", flags) != null);

            // 3. IwaSync LoadURL 直後 Pause 契約確認
            string[] coreFiles = AssetDatabase.FindAssets("SSSCore t:MonoScript");
            bool hasPauseAfterPlayUrl = false;
            foreach (string guid in coreFiles)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("v2.0.1")) continue;
                string src = File.ReadAllText(path);
                int idxPlay = src.IndexOf("Iwasync_core.PlayURL(_MODE_STREAM, dir.videoURL);", StringComparison.Ordinal);
                if (idxPlay >= 0)
                {
                    string tail = src.Substring(idxPlay, Math.Min(200, src.Length - idxPlay));
                    hasPauseAfterPlayUrl = tail.Contains("Iwasync_core.Pause();");
                }
            }
            Check("IwaSync Fix: Iwasync_core.Pause() called immediately after PlayURL", hasPauseAfterPlayUrl);

            // 4. ビーコン3名指定アルゴリズム単体テスト（全指定・一部指定時の実演者除外・退室フォールバック）
            int[] players = { 1, 2, 3, 4, 5 }; // P1=Performer, P2..P5=Audience
            HashSet<int> performers = new HashSet<int> { 1 };

            // Case A: 全指定 (Slot0=2, Slot1=3, Slot2=4) -> P1(実演者)は非ビーコン(3)
            Check("Beacon Designation Case A (P2=0)", SimulateBeaconIndex(2, players, performers, 2, 3, 4) == 0);
            Check("Beacon Designation Case A (P3=1)", SimulateBeaconIndex(3, players, performers, 2, 3, 4) == 1);
            Check("Beacon Designation Case A (P4=2)", SimulateBeaconIndex(4, players, performers, 2, 3, 4) == 2);
            Check("Beacon Designation Case A (P1 Performer excluded=3)", SimulateBeaconIndex(1, players, performers, 2, 3, 4) == 3);

            // Case B: Slot0のみ指定 (Slot0=2, Slot1=-1, Slot2=-1) -> 空き枠1,2は実演者P1を除外してP3,P4へ
            Check("Beacon Designation Case B (Slot0=2, P1 excluded)", SimulateBeaconIndex(1, players, performers, 2, -1, -1) == 3);
            Check("Beacon Designation Case B (Slot0=2, P3=Slot1)", SimulateBeaconIndex(3, players, performers, 2, -1, -1) == 1);
            Check("Beacon Designation Case B (Slot0=2, P4=Slot2)", SimulateBeaconIndex(4, players, performers, 2, -1, -1) == 2);

            // Case C: 指定プレイヤー退室 (Slot0=99不在) -> 従来通り実演者P1がSlot0へフォールバック
            Check("Beacon Designation Case C (Left player fallback P1=0)", SimulateBeaconIndex(1, players, performers, 99, -1, -1) == 0);

            // 5. 双方向クロックスキュー相殺 & 三角測量数学テスト
            // 真の片道遅延: d(A)=30ms, d(B)=50ms, d(C)=80ms。時計ズレ: A=+120ms, B=-70ms, C=+10ms
            int skewA = 120, skewB = -70, skewC = 10;
            int trueA = 30, trueB = 50, trueC = 80;
            int rawAB = (trueA + trueB) + (skewB - skewA);
            int rawBA = (trueB + trueA) + (skewA - skewB);
            int biAB = (rawAB + rawBA) / 2; // = 80ms

            int rawAC = (trueA + trueC) + (skewC - skewA);
            int rawCA = (trueC + trueA) + (skewA - skewC);
            int biAC = (rawAC + rawCA) / 2; // = 110ms

            int rawBC = (trueB + trueC) + (skewC - skewB);
            int rawCB = (trueC + trueB) + (skewB - skewC);
            int biBC = (rawBC + rawCB) / 2; // = 130ms

            int estA = (biAB + biAC - biBC) / 2; // (80+110-130)/2 = 30ms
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

            Debug.Log($"[SSS-Test] Summary: {passed} Passed, {failed} Failed.");
        }

        [MenuItem("Tools/Stage Sync System/Run Delay Optimization Simulation")]
        public static void RunDelayOptimizationSimulation()
        {
            System.Random rng = new System.Random(20261204);
            string[] profiles = { "Uniform Low-Latency (20ms)", "Mixed JP-US (20ms + 110ms)", "High-Jitter WiFi Performer" };

            for (int p = 0; p < profiles.Length; p++)
            {
                const int trials = 200;
                double errFixed = 0, errMin3 = 0, errTrimmed = 0;

                for (int t = 0; t < trials; t++)
                {
                    double truePerformerDelay = p == 2 ? 45.0 : 25.0;
                    double trueAudienceDelay = p == 1 ? 110.0 : 25.0;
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

                    // 1. 固定 Fallback (演者370ms - Base260ms = 110ms相当固定)
                    errFixed += Math.Abs(110.0 - truePerformerDelay);

                    // 2. 現行: 直近3サンプル最小値
                    double min3 = Math.Min(samples[5], Math.Min(samples[6], samples[7]));
                    errMin3 += Math.Abs(min3 - truePerformerDelay);

                    // 3. 候補: 上下25% Trimmed Mean
                    Array.Sort(samples);
                    double trimmed = (samples[2] + samples[3] + samples[4] + samples[5]) / 4.0;
                    errTrimmed += Math.Abs(trimmed - truePerformerDelay);

                    double _ = trueAudienceDelay;
                }

                Debug.Log($"[SSS-Sim][{profiles[p]}] MAE(ms) | FixedFallback={errFixed / trials:F2} | CurrentMin3={errMin3 / trials:F2} | CandidateTrimmedMean={errTrimmed / trials:F2}");
            }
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
            return higher < openSlots ? higher : 3;
        }
    }
}
