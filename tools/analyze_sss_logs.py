#!/usr/bin/env python3
"""
Stage Sync System Phase 0 / Phase 1 構造化ログ解析ツール (No.22 / No.23 / No.25 準拠)

Usage:
    python tools/analyze_sss_logs.py [output_log.txt] [--out report.md] [--log-dir DIR] [--self-test]
"""

import argparse
import math
import os
import re
import sys
from pathlib import Path
from typing import List, Optional


def percentile(sorted_vals: List[float], p: float) -> float:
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


def parse_kv_pairs(line: str) -> dict:
    out = {}
    for m in re.finditer(r"([A-Za-z0-9_]+)=([^\s]+)", line):
        out[m.group(1)] = m.group(2)
    return out


def parse_finite_float(kv: dict, key: str) -> Optional[float]:
    raw = kv.get(key)
    if raw is None:
        return None
    try:
        val = float(raw)
    except ValueError:
        return None
    return val if math.isfinite(val) else None


def fmt_stats(vals: List[float], unit: str = "ms") -> str:
    if not vals:
        return "N=0"
    s = sorted(vals)
    return (
        f"N={len(s)}, Min={s[0]:.1f}{unit}, P10={percentile(s, 10):.1f}{unit}, "
        f"P50={percentile(s, 50):.1f}{unit}, P90={percentile(s, 90):.1f}{unit}, Max={s[-1]:.1f}{unit}"
    )


def find_latest_vrc_log(log_dir: Optional[Path] = None) -> Optional[Path]:
    if log_dir is None:
        user_profile = os.environ.get("USERPROFILE")
        base = Path(user_profile) if user_profile else Path.home()
        log_dir = base / "AppData" / "LocalLow" / "VRChat" / "VRChat"
    if not log_dir.exists() or not log_dir.is_dir():
        return None
    candidates = sorted(
        log_dir.glob("output_log_*.txt"),
        key=lambda p: p.stat().st_mtime,
        reverse=True,
    )
    return candidates[0] if candidates else None


def analyze_lines(lines: List[str], source_name: str) -> str:
    rtt_changes: List[float] = []
    warmups = []
    shadow_starts = []
    shadow_ends = []
    guards = []
    api_probes = []
    staggered_starts = []
    verify_seeks = []
    verify_summaries = []
    pop_corrs = []
    in_stage = False
    mid_stage_shadow_logs = 0

    for ln, line in enumerate(lines, 1):
        if "[SSS-RttShadow]" in line:
            kv = parse_kv_pairs(line)
            ev = kv.get("Ev", "")
            if ev == "StageStart":
                in_stage = True
                shadow_starts.append((ln, kv))
            elif ev == "StageEnd":
                in_stage = False
                shadow_ends.append((ln, kv))
            else:
                if in_stage:
                    mid_stage_shadow_logs += 1
                if ev == "RttChange":
                    v = parse_finite_float(kv, "DeltaMs")
                    if v is not None:
                        rtt_changes.append(v)
                elif ev == "Warmup":
                    warmups.append((ln, kv))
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
        elif "[SSS-PopCorr]" in line:
            pop_corrs.append((ln, parse_kv_pairs(line)))

    md = []
    md.append("# SSS Phase 0 / Phase 1 ログ解析レポート")
    md.append(f"- **対象ログ**: `{source_name}` ({len(lines)} lines)")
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
    resume_lags = []
    for _, kv in shadow_ends:
        v = parse_finite_float(kv, "ResumeLagMs")
        if v is not None and v >= 0.0:
            resume_lags.append(v)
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
        diffs = [v for _, kv in verify_seeks for v in [parse_finite_float(kv, "DiffMs")] if v is not None]
        did_seeks = sum(1 for _, kv in verify_seeks if kv.get("DidSeek") == "True")
        md.append(f"  - 発火回数: `{did_seeks} / {len(verify_seeks)}`")
        md.append(f"  - ズレ量 (`VideoT - TargetT`): {fmt_stats(diffs)}")
    md.append("")

    md.append("## 3. Phase 1: `No.22` RTT 影モード vs 現行三角測量 ペア比較")
    deltas = [v for _, kv in shadow_ends for v in [parse_finite_float(kv, "DeltaLegacyMinusRttHalfMs")] if v is not None]
    converges = [
        v for _, kv in shadow_ends
        for v in [parse_finite_float(kv, "ConvergeSec")]
        if v is not None and v >= 0.0
    ]
    md.append(f"- **上演中 `[SSS-RttShadow]` ログ数 (0 件必須)**: {mid_stage_shadow_logs} 件")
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
        settled_secs = [v for _, kv in api_probes for v in [parse_finite_float(kv, "SettledSec")] if v is not None and v >= 0.0]
        clogged_cnt = sum(1 for _, kv in api_probes if kv.get("Clogged") == "True")
        g_delays = [v for _, kv in api_probes for v in [parse_finite_float(kv, "GroupDelayMs")] if v is not None and v >= 0.0]
        f_delays = [v for _, kv in api_probes for v in [parse_finite_float(kv, "FinalDelayMs")] if v is not None and v >= 0.0]
        gf_diffs = []
        for _, kv in api_probes:
            gd = parse_finite_float(kv, "GroupDelayMs")
            fd = parse_finite_float(kv, "FinalDelayMs")
            if gd is not None and fd is not None and gd >= 0.0 and fd >= 0.0:
                gf_diffs.append(gd - fd)
        recvs = [v for _, kv in api_probes for v in [parse_finite_float(kv, "RecvIntMs")] if v is not None and v >= 0.0]
        upds = [v for _, kv in api_probes for v in [parse_finite_float(kv, "UpdIntMs")] if v is not None and v >= 0.0]
        hitches = [v for _, kv in api_probes for v in [parse_finite_float(kv, "HitchesPerTick")] if v is not None]
        tpcts = [v for _, kv in api_probes for v in [parse_finite_float(kv, "ThroughputPct")] if v is not None]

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
    md.append("## 6. Phase 3: 人数補正 (`[SSS-PopCorr]`)")
    if not pop_corrs:
        md.append("- `[SSS-PopCorr]` なし")
    else:
        for ln, kv in pop_corrs:
            md.append(
                f"- L{ln}: Session=`{kv.get('Session', '?')}` Role=`{kv.get('Role', '?')}` "
                f"Enabled=`{kv.get('Enabled', '?')}` Applied=`{kv.get('AppliedMs', '?')}ms` "
                f"Est=`{kv.get('EstMs', '?')}ms` Players=`{kv.get('Players', '?')}` "
                f"GroupDelayMed=`{kv.get('GroupDelayMedMs', '?')}ms` IQR=`{kv.get('GroupDelayIqrMs', '?')}ms` "
                f"UpdInt=`{kv.get('UpdIntMs', '?')}ms` RecvInt=`{kv.get('RecvIntMs', '?')}ms`"
            )
    md.append("")
    return "\n".join(md)


def analyze_log(log_path: Path) -> str:
    lines = log_path.read_text(encoding="utf-8", errors="replace").splitlines()
    return analyze_lines(lines, log_path.name)


def run_self_test() -> int:
    synthetic_lines = [
        "[SSS-RttShadow] Ev=Warmup ElapsedSec=0.50 RawRtt=24 RttVar=1.20 ShadowMedRttMs=24.0 ShadowRttHalfMs=12.0 LegacyDelayMs=30.0 DeltaLegacyMinusRttHalfMs=18.0 ValidSamples=1",
        "[SSS-RttShadow] Ev=RttChange ElapsedSec=2.50 PrevRtt=24 NewRtt=26 DeltaMs=2000 RttVar=1.10",
        "[SSS-RttShadow] Ev=ApiProbe TargetPid=2 Settled=True SettledSec=1.20 Clogged=False CloggedFrames=0 HitchesPerTick=0.000 ThroughputPct=100.0 SimDelayMs=18.0 FinalDelayMs=25.0 GroupDelayMs=35.0 RecvIntMs=50.0 UpdIntMs=50.0 RawRtt=26 RttVar=1.10",
        "[SSS-RttShadow] Ev=StageStart Role=Aud ShadowMedRttMs=25.0 ShadowRttHalfMs=12.5 ShadowOffsetMs=0.0 ShadowFallback=False LegacyDelayMs=30.0 LegacyOffsetMs=0.0 DeltaLegacyMinusRttHalfMs=17.5 ResumeLagMs=-1.0",
        "[SSS-Start] Session=1 Role=Aud Mode=StaggeredWait oRepMs=200 oLocalMs=10 WaitMs=190",
        "[SSS-VerifySeek] Session=1 Role=Aud DiffMs=-12.5 DidSeek=False VideoT=1738 TargetT=1750 FrameMs=16.7",
        "[SSS-RttShadow] Ev=StageEnd Role=Aud ShadowMedRttMs=25.0 ShadowRttHalfMs=12.5 ShadowOffsetMs=0.0 ShadowFallback=False LegacyDelayMs=30.0 LegacyOffsetMs=0.0 DeltaLegacyMinusRttHalfMs=17.5 ResumeLagMs=33.3 ConvergeSec=2.10",
        "[SSS-Delay] T=12345 Me=1 Role=Aud Ev=VerifySummary ZeroPingPass=True PostRecalcPass=True Players=3 Performers=1 LoadSec=2.10 LoadingAvg=16.7 LoadingMax=22.0 PlayStartMax=18.5 SteadyFps=60.0 SteadyMax=17.2",
        "[SSS-PopCorr] Session=1 Role=Aud Enabled=True AppliedMs=36.0 EstMs=36.0 Players=15 Samples=9 GroupDelayMedMs=315.0 GroupDelayIqrMs=4.0 UpdIntMs=70.0 RecvIntMs=110.0",
    ]
    report = analyze_lines(synthetic_lines, "synthetic_self_test.txt")
    checks = [
        ("RTT change parsed", "N=1, Min=2000.0ms" in report),
        ("Warmup count == 1", "入室ウォームアップログ数 (`Ev=Warmup`)**: 1" in report),
        ("ResumeLag parsed", "N=1, Min=33.3ms" in report),
        ("StaggeredStart parsed", "Mode=`StaggeredWait`" in report),
        ("VerifySeek parsed", "発火回数: `0 / 1`" in report),
        ("Zero mid-stage shadow logs", "上演中 `[SSS-RttShadow]` ログ数 (0 件必須)**: 0 件" in report),
        ("VerifySummary parsed", "ZeroPingPass=`True`" in report),
        ("ApiProbe parsed", "サンプル数**: 1 件 (`Clogged=True`: 0 件)" in report),
        ("PopCorr parsed", "Applied=`36.0ms`" in report and "GroupDelayMed=`315.0ms`" in report),
    ]
    failed = [name for name, ok in checks if not ok]
    if failed:
        print(f"[FAIL] analyze_sss_logs.py --self-test failed: {', '.join(failed)}", file=sys.stderr)
        return 1
    print(f"[PASS] analyze_sss_logs.py --self-test ({len(checks)}/{len(checks)} checks passed)")
    return 0


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")

    parser = argparse.ArgumentParser(description="Analyze SSS Phase 0/1 structured logs.")
    parser.add_argument("log_file", nargs="?", default=None, help="Path to VRChat output_log_*.txt (defaults to latest in VRChat log dir)")
    parser.add_argument("--out", help="Optional output Markdown path", default="")
    parser.add_argument("--log-dir", help="Optional VRChat log directory override for auto-discovery", default="")
    parser.add_argument("--self-test", action="store_true", help="Run built-in synthetic log parser self-test and exit")
    args = parser.parse_args()

    if args.self_test:
        sys.exit(run_self_test())

    if args.log_file:
        lp = Path(args.log_file)
    else:
        dir_override = Path(args.log_dir) if args.log_dir else None
        lp = find_latest_vrc_log(dir_override)
        if lp is None:
            print("Error: No VRChat output_log_*.txt found. Specify log_file explicitly or check --log-dir.", file=sys.stderr)
            sys.exit(1)
        print(f"[Auto-Detected] {lp}", file=sys.stderr)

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
