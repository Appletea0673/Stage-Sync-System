#!/usr/bin/env python3
"""
Stage Sync System Phase 0 / Phase 1 構造化ログ解析ツール (No.22 / No.23 / No.25 準拠)

Usage:
    python tools/analyze_sss_logs.py <output_log.txt> [--out report.md]
"""

import argparse
import math
import re
import statistics
import sys
from pathlib import Path


def percentile(sorted_vals, p):
    if not sorted_vals:
        return float("nan")
    if len(sorted_vals) == 1:
        return float(sorted_vals[0])
    idx = (len(sorted_vals) - 1) * (p / 100.0)
    lo = int(math.floor(idx))
    hi = int(math.ceil(idx))
    if lo == hi:
        return float(sorted_vals[lo])
    frac = idx - lo
    return sorted_vals[lo] * (1.0 - frac) + sorted_vals[hi] * frac


def parse_kv_pairs(line):
    out = {}
    for m in re.finditer(r"([A-Za-z0-9_]+)=([^\s]+)", line):
        out[m.group(1)] = m.group(2)
    return out


def fmt_stats(vals, unit="ms"):
    if not vals:
        return "N=0"
    s = sorted(vals)
    return (
        f"N={len(s)}, Min={s[0]:.1f}{unit}, P10={percentile(s, 10):.1f}{unit}, "
        f"P50={percentile(s, 50):.1f}{unit}, P90={percentile(s, 90):.1f}{unit}, Max={s[-1]:.1f}{unit}"
    )


def analyze_log(log_path: Path) -> str:
    lines = log_path.read_text(encoding="utf-8", errors="replace").splitlines()

    rtt_changes = []
    warmups = []
    shadow_starts = []
    shadow_ends = []
    guards = []
    api_probes = []
    staggered_starts = []
    verify_seeks = []
    verify_summaries = []

    for ln, line in enumerate(lines, 1):
        if "[SSS-RttShadow]" in line:
            kv = parse_kv_pairs(line)
            ev = kv.get("Ev", "")
            if ev == "RttChange" and "DeltaMs" in kv:
                rtt_changes.append(float(kv["DeltaMs"]))
            elif ev == "Warmup":
                warmups.append((ln, kv))
            elif ev == "StageStart":
                shadow_starts.append((ln, kv))
            elif ev == "StageEnd":
                shadow_ends.append((ln, kv))
            elif ev == "GuardTriggered":
                guards.append((ln, kv))
            elif ev == "ApiProbe":
                api_probes.append((ln, kv))
        elif "[SSS-Start]" in line:
            staggered_starts.append((ln, parse_kv_pairs(line)))
        elif "[SSS-VerifySeek]" in line:
            verify_seeks.append((ln, parse_kv_pairs(line)))
        elif "[SSS-Delay]" in line and "Ev=VerifySummary" in line:
            verify_summaries.append((ln, parse_kv_pairs(line)))

    md = []
    md.append(f"# SSS Phase 0 / Phase 1 ログ解析レポート")
    md.append(f"- **対象ログ**: `{log_path.name}` ({len(lines)} lines)")
    md.append("")

    md.append("## 1. Phase 0: `Stats.RoundTripTime` 実効更新間隔 & ウォームアップ")
    md.append(f"- **RTT 値変化間隔 (`Ev=RttChange`)**: {fmt_stats(rtt_changes)}")
    md.append(f"- **入室ウォームアップログ数 (`Ev=Warmup`)**: {len(warmups)}")
    if warmups:
        first_w = warmups[0][1]
        last_w = warmups[-1][1]
        md.append(
            f"  - 初回 (`Elapsed={first_w.get('ElapsedSec', '?')}s`): RawRtt=`{first_w.get('RawRtt', '?')}ms`, "
            f"ValidSamples=`{first_w.get('ValidSamples', '?')}`"
        )
        md.append(
            f"  - 最終 (`Elapsed={last_w.get('ElapsedSec', '?')}s`): RawRtt=`{last_w.get('RawRtt', '?')}ms`, "
            f"ShadowMed=`{last_w.get('ShadowMedRttMs', '?')}ms`, Delta(Legacy-RTT/2)=`{last_w.get('DeltaLegacyMinusRttHalfMs', '?')}ms`"
        )
    md.append("")

    md.append("## 2. Phase 0 / 1: Resume ラグ & 検証シーク (`No.23`)")
    resume_lags = [
        float(kv["ResumeLagMs"])
        for _, kv in shadow_ends
        if "ResumeLagMs" in kv and float(kv["ResumeLagMs"]) >= 0.0
    ]
    md.append(f"- **Resume ラグ (`Play()` -> 動画時刻進行)**: {fmt_stats(resume_lags)}")
    md.append(f"- **開始イベント (`[SSS-Start]`)**: {len(staggered_starts)} 件")
    for ln, kv in staggered_starts:
        md.append(
            f"  - L{ln}: Session=`{kv.get('Session', '?')}` Role=`{kv.get('Role', '?')}` "
            f"Mode=`{kv.get('Mode', '?')}` oRepMs=`{kv.get('oRepMs', '?')}` "
            f"oLocalMs=`{kv.get('oLocalMs', '?')}` WaitMs=`{kv.get('WaitMs', '?')}`"
        )
    md.append(f"- **検証シーク (`[SSS-VerifySeek]`)**: {len(verify_seeks)} 件")
    if verify_seeks:
        diffs = [float(kv["DiffMs"]) for _, kv in verify_seeks if "DiffMs" in kv]
        did_seeks = sum(1 for _, kv in verify_seeks if kv.get("DidSeek") == "True")
        md.append(f"  - 発火回数: `{did_seeks} / {len(verify_seeks)}`")
        md.append(f"  - ズレ量 (`VideoT - TargetT`): {fmt_stats(diffs)}")
    md.append("")

    md.append("## 3. Phase 1: `No.22` RTT 影モード vs 現行三角測量 ペア比較")
    deltas = [
        float(kv["DeltaLegacyMinusRttHalfMs"])
        for _, kv in shadow_ends
        if "DeltaLegacyMinusRttHalfMs" in kv
    ]
    converges = [
        float(kv["ConvergeSec"])
        for _, kv in shadow_ends
        if "ConvergeSec" in kv and float(kv["ConvergeSec"]) >= 0.0
    ]
    md.append(f"- **`Delta(Legacy - RTT/2)` (`StageEnd`)**: {fmt_stats(deltas)}")
    md.append(f"- **影モード収束時間 (`ConvergeSec`)**: {fmt_stats(converges, unit='s')}")
    md.append(f"- **異常値ガード発動 (`Ev=GuardTriggered`)**: {len(guards)} 件")
    md.append("")

    md.append("## 4. ランタイムアサーション (`Ev=VerifySummary`)")
    if not verify_summaries:
        md.append("- `Ev=VerifySummary` なし")
    else:
        for ln, kv in verify_summaries:
            md.append(
                f"- L{ln}: Players=`{kv.get('Players', '?')}` Perf=`{kv.get('Performers', '?')}` "
                f"ZeroPingPass=`{kv.get('ZeroPingPass', '?')}` PostRecalcPass=`{kv.get('PostRecalcPass', '?')}` "
                f"SteadyFps=`{kv.get('SteadyFps', '?')}` PlayStartMax=`{kv.get('PlayStartMax', '?')}ms`"
            )
    md.append("")

    md.append("## 5. No.21 段階 D 相乗りプローブ (`Ev=ApiProbe`)")
    if not api_probes:
        md.append("- `Ev=ApiProbe` なし")
    else:
        settled_secs = [float(kv["SettledSec"]) for _, kv in api_probes if "SettledSec" in kv and float(kv["SettledSec"]) >= 0.0]
        clogged_cnt = sum(1 for _, kv in api_probes if kv.get("Clogged") == "True")
        g_delays = [float(kv["GroupDelayMs"]) for _, kv in api_probes if "GroupDelayMs" in kv and float(kv["GroupDelayMs"]) >= 0.0]
        f_delays = [float(kv["FinalDelayMs"]) for _, kv in api_probes if "FinalDelayMs" in kv and float(kv["FinalDelayMs"]) >= 0.0]
        gf_diffs = [
            float(kv["GroupDelayMs"]) - float(kv["FinalDelayMs"])
            for _, kv in api_probes
            if "GroupDelayMs" in kv and "FinalDelayMs" in kv and float(kv["GroupDelayMs"]) >= 0.0 and float(kv["FinalDelayMs"]) >= 0.0
        ]
        recvs = [float(kv["RecvIntMs"]) for _, kv in api_probes if "RecvIntMs" in kv and float(kv["RecvIntMs"]) >= 0.0]
        upds = [float(kv["UpdIntMs"]) for _, kv in api_probes if "UpdIntMs" in kv and float(kv["UpdIntMs"]) >= 0.0]
        hitches = [float(kv["HitchesPerTick"]) for _, kv in api_probes if "HitchesPerTick" in kv]
        tpcts = [float(kv["ThroughputPct"]) for _, kv in api_probes if "ThroughputPct" in kv]

        md.append(f"- **サンプル数**: {len(api_probes)} 件 (`Clogged=True`: {clogged_cnt} 件)")
        if settled_secs:
            md.append(f"- **`Networking.IsNetworkSettled` 到達時刻 (`SettledSec`)**: {fmt_stats(settled_secs, unit='s')}")
        md.append(f"- **`Stats.GroupDelay`**: {fmt_stats(g_delays)}")
        md.append(f"- **`Stats.FinalDelay`**: {fmt_stats(f_delays)}")
        md.append(f"- **`GroupDelay - FinalDelay`**: {fmt_stats(gf_diffs)}")
        md.append(f"- **`Stats.ReceiveInterval`**: {fmt_stats(recvs)}")
        md.append(f"- **`Stats.UpdateInterval`**: {fmt_stats(upds)}")
        md.append(f"- **`Stats.HitchesPerNetworkTick`**: {fmt_stats(hitches, unit='')}")
        md.append(f"- **`Stats.ThroughputPercentage`**: {fmt_stats(tpcts, unit='%')}")
    md.append("")
    return "\n".join(md)


def main():
    parser = argparse.ArgumentParser(description="Analyze SSS Phase 0/1 structured logs.")
    parser.add_argument("log_file", help="Path to VRChat output_log_*.txt")
    parser.add_argument("--out", help="Optional output Markdown path", default="")
    args = parser.parse_args()

    lp = Path(args.log_file)
    if not lp.exists():
        print(f"Error: log file not found: {lp}", file=sys.stderr)
        sys.exit(1)

    report = analyze_log(lp)
    if args.out:
        out_p = Path(args.out)
        out_p.parent.mkdir(parents=True, exist_ok=True)
        out_p.write_text(report, encoding="utf-8")
        print(f"Wrote report to {out_p}")
    else:
        print(report)


if __name__ == "__main__":
    main()
