using System;
using System.Collections.Generic;
using System.Text;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// 設計書 §5.5 オフライン・シミュレータ v2
    /// ビーコン有向Ping（時計ズレδ込み）、双方向平均、三角測量、SimulationTime観測、
    /// フレーム量子化、シーク誤差を再現し、5方式を MAE / P95 / P99 / Max / >80ms率 で比較する。
    /// </summary>
    public static class SSSEditor_DelaySimulatorV2
    {
        private const int Rounds = 9;
        private const int Beacons = 3;
        private const double BaseIkMs = 260.0;
        private const double FixedFallbackLeadMs = 370.0;
        private const double MethodBLeadMs = 400.0;

        public static string RunSimulationReport(int trialsPerProfile = 1000)
        {
            if (trialsPerProfile < 10) trialsPerProfile = 10;

            string[] profiles =
            {
                "1. Domestic Uniform Low-Latency (8P)",
                "2. International Mixed JP-US-EU (12P)",
                "3. High-Jitter WiFi Performer (8P)",
                "4. Large Instance Mixed (60P)"
            };

            string[] methods = { "FixedFallback", "CurrentMin3", "MethodA", "MethodB", "MethodC" };

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Stage Sync System Delay Optimization Simulator v2 Report");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss} | Trials/Profile: {trialsPerProfile} | Rounds: {Rounds}");
            sb.AppendLine();

            System.Random rng = new System.Random(20261207);

            for (int p = 0; p < profiles.Length; p++)
            {
                int playerCount = p == 1 ? 12 : (p == 3 ? 60 : 8);
                int beaconRelayPktsPerRound = Beacons * (playerCount - 1);

                List<double>[] errors = new List<double>[methods.Length];
                for (int m = 0; m < methods.Length; m++) errors[m] = new List<double>(trialsPerProfile);

                for (int t = 0; t < trialsPerProfile; t++)
                {
                    double[] trueD = new double[playerCount];
                    double[] jitterStd = new double[playerCount];
                    double[] spikeProb = new double[playerCount];
                    double[] spikeMs = new double[playerCount];
                    double[] skew = new double[playerCount];

                    for (int i = 0; i < playerCount; i++)
                    {
                        skew[i] = (rng.NextDouble() * 300.0) - 150.0;
                        if (p == 0)
                        {
                            trueD[i] = 15.0 + rng.NextDouble() * 10.0;
                            jitterStd[i] = 3.0; spikeProb[i] = 0.03; spikeMs[i] = 20.0;
                        }
                        else if (p == 1)
                        {
                            int region = i % 3;
                            trueD[i] = region == 0 ? 20.0 : (region == 1 ? 95.0 : 140.0);
                            jitterStd[i] = 6.0; spikeProb[i] = 0.08; spikeMs[i] = 35.0;
                        }
                        else if (p == 2)
                        {
                            bool isPerf = (i == 0);
                            trueD[i] = isPerf ? 45.0 : (18.0 + rng.NextDouble() * 12.0);
                            jitterStd[i] = isPerf ? 22.0 : 4.0;
                            spikeProb[i] = isPerf ? 0.15 : 0.04;
                            spikeMs[i] = isPerf ? 60.0 : 20.0;
                        }
                        else
                        {
                            trueD[i] = 18.0 + (i % 4) * 28.0;
                            jitterStd[i] = 5.0 + (i % 3) * 4.0;
                            spikeProb[i] = 0.06; spikeMs[i] = 30.0;
                        }
                    }

                    int perf = 0;
                    int aud = playerCount - 1;
                    double ikDyn = BaseIkMs + 1.5 * Math.Max(jitterStd[perf], jitterStd[aud]);
                    double txQuant = rng.NextDouble() * 16.67;
                    double seekErr = (rng.NextDouble() * 32.0) - 16.0;
                    double trueL = trueD[perf] + trueD[aud] + ikDyn + txQuant;

                    // 3ビーコンからの有向Ping観測（9ラウンド）
                    double[,] min3Perf = new double[Beacons, 2];
                    double[,] min3Aud = new double[Beacons, 2];
                    double[,] med9Perf = new double[Beacons, 2];
                    double[,] med9Aud = new double[Beacons, 2];

                    double[] buf = new double[Rounds];
                    for (int b = 0; b < Beacons; b++)
                    {
                        int bIdx = b + 1;
                        // b -> perf
                        for (int r = 0; r < Rounds; r++)
                            buf[r] = SampleDirected(rng, trueD[bIdx], trueD[perf], skew[bIdx], skew[perf], jitterStd[bIdx], jitterStd[perf], spikeProb[perf], spikeMs[perf]);
                        min3Perf[b, 0] = MinLast3(buf);
                        med9Perf[b, 0] = Median(buf);
                        // perf -> b
                        for (int r = 0; r < Rounds; r++)
                            buf[r] = SampleDirected(rng, trueD[perf], trueD[bIdx], skew[perf], skew[bIdx], jitterStd[perf], jitterStd[bIdx], spikeProb[perf], spikeMs[perf]);
                        min3Perf[b, 1] = MinLast3(buf);
                        med9Perf[b, 1] = Median(buf);

                        // b -> aud
                        for (int r = 0; r < Rounds; r++)
                            buf[r] = SampleDirected(rng, trueD[bIdx], trueD[aud], skew[bIdx], skew[aud], jitterStd[bIdx], jitterStd[aud], spikeProb[aud], spikeMs[aud]);
                        min3Aud[b, 0] = MinLast3(buf);
                        med9Aud[b, 0] = Median(buf);
                        // aud -> b
                        for (int r = 0; r < Rounds; r++)
                            buf[r] = SampleDirected(rng, trueD[aud], trueD[bIdx], skew[aud], skew[bIdx], jitterStd[aud], jitterStd[bIdx], spikeProb[aud], spikeMs[aud]);
                        min3Aud[b, 1] = MinLast3(buf);
                        med9Aud[b, 1] = Median(buf);
                    }

                    // 三角測量（ビーコン間ペア遅延も観測）
                    double[] biPerfMin3 = new double[Beacons];
                    double[] biAudMin3 = new double[Beacons];
                    double[] biPerfMed9 = new double[Beacons];
                    double[] biAudMed9 = new double[Beacons];
                    for (int b = 0; b < Beacons; b++)
                    {
                        biPerfMin3[b] = Math.Max(0.0, (min3Perf[b, 0] + min3Perf[b, 1]) * 0.5);
                        biAudMin3[b] = Math.Max(0.0, (min3Aud[b, 0] + min3Aud[b, 1]) * 0.5);
                        biPerfMed9[b] = Math.Max(0.0, (med9Perf[b, 0] + med9Perf[b, 1]) * 0.5);
                        biAudMed9[b] = Math.Max(0.0, (med9Aud[b, 0] + med9Aud[b, 1]) * 0.5);
                    }

                    double dPerfMin3 = TriangulateMedian(biPerfMin3, trueD, Beacons);
                    double dAudMin3 = TriangulateMedian(biAudMin3, trueD, Beacons);
                    double dPerfMed9 = TriangulateMedian(biPerfMed9, trueD, Beacons);
                    double dAudMed9 = TriangulateMedian(biAudMed9, trueD, Beacons);

                    // SimulationTime 観測 (Method B / C)
                    double[] simSamples = new double[Rounds];
                    for (int r = 0; r < Rounds; r++)
                    {
                        simSamples[r] = Math.Max(0.0, trueL + NextGaussian(rng) * 8.0);
                    }
                    double estL = Median(simSamples);

                    double relFixed = FixedFallbackLeadMs;
                    double relMin3 = BaseIkMs + dPerfMin3 + dAudMin3;
                    double relMethodA = BaseIkMs + dPerfMed9 + dAudMed9;
                    double relMethodB = estL; // A_i = F, Aud = F - estL => rel = estL
                    double relMethodC = estL; // A_i = BaseIk + dPerfMed9, Aud = A_i - estL => rel = estL

                    errors[0].Add(Math.Abs((relFixed + seekErr) - trueL));
                    errors[1].Add(Math.Abs((relMin3 + seekErr) - trueL));
                    errors[2].Add(Math.Abs((relMethodA + seekErr) - trueL));
                    errors[3].Add(Math.Abs((relMethodB + seekErr) - trueL));
                    errors[4].Add(Math.Abs((relMethodC + seekErr) - trueL));
                }

                sb.AppendLine($"## {profiles[p]} (Beacon Relay: {beaconRelayPktsPerRound} pkts/round)");
                sb.AppendLine("| Method | MAE (ms) | P95 (ms) | P99 (ms) | Max (ms) | >80ms Count | Conv Samples |");
                sb.AppendLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: |");

                double fixedMae = Mean(errors[0]);
                for (int m = 0; m < methods.Length; m++)
                {
                    errors[m].Sort();
                    double mae = Mean(errors[m]);
                    double p95 = Percentile(errors[m], 0.95);
                    double p99 = Percentile(errors[m], 0.99);
                    double max = errors[m][errors[m].Count - 1];
                    int over80 = 0;
                    for (int k = 0; k < errors[m].Count; k++) if (errors[m][k] > 80.0) over80++;
                    int conv = m == 0 ? 0 : (m == 1 ? 3 : Rounds);
                    sb.AppendLine($"| {methods[m]} | {mae:F2} | {p95:F2} | {p99:F2} | {max:F2} | {over80} | {conv} |");
                }
                double methodAMae = Mean(errors[2]);
                double improvePct = fixedMae > 0.01 ? ((fixedMae - methodAMae) / fixedMae) * 100.0 : 0.0;
                sb.AppendLine($"- §7.1 Verdict (MethodA vs FixedFallback): MAE improvement = **{improvePct:F1}%**");
                sb.AppendLine();
            }

            return sb.ToString();
        }

        private static double SampleDirected(System.Random rng, double dSender, double dReceiver, double skewS, double skewR, double jitS, double jitR, double spikeProb, double spikeMs)
        {
            double noise = Math.Abs(NextGaussian(rng)) * Math.Sqrt(jitS * jitS + jitR * jitR) * 0.5;
            double spike = rng.NextDouble() < spikeProb ? spikeMs : 0.0;
            return dSender + dReceiver + (skewR - skewS) + noise + spike;
        }

        private static double TriangulateMedian(double[] biToBeacons, double[] trueD, int beacons)
        {
            List<double> cands = new List<double>(3);
            for (int i = 0; i < beacons; i++)
            {
                for (int j = i + 1; j < beacons; j++)
                {
                    double dBeaconPair = trueD[i + 1] + trueD[j + 1];
                    cands.Add(Math.Max(0.0, (biToBeacons[i] + biToBeacons[j] - dBeaconPair) * 0.5));
                }
            }
            cands.Sort();
            return cands[cands.Count / 2];
        }

        private static double MinLast3(double[] arr)
        {
            int n = arr.Length;
            return Math.Min(arr[n - 1], Math.Min(arr[n - 2], arr[n - 3]));
        }

        private static double Median(double[] arr)
        {
            double[] copy = new double[arr.Length];
            Array.Copy(arr, copy, arr.Length);
            Array.Sort(copy);
            int mid = copy.Length / 2;
            return (copy.Length % 2 == 1) ? copy[mid] : (copy[mid - 1] + copy[mid]) * 0.5;
        }

        private static double Mean(List<double> list)
        {
            double sum = 0.0;
            for (int i = 0; i < list.Count; i++) sum += list[i];
            return sum / list.Count;
        }

        private static double Percentile(List<double> sorted, double q)
        {
            int idx = Math.Min(sorted.Count - 1, Math.Max(0, (int)Math.Ceiling(q * sorted.Count) - 1));
            return sorted[idx];
        }

        private static double NextGaussian(System.Random rng)
        {
            double u1 = 1.0 - rng.NextDouble();
            double u2 = 1.0 - rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        }
    }
}
