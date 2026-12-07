# 20. 遅延実測データ分析・最適遅延計算実装 報告書

> **実施日**: 2026-12-07
> **対象環境**: VRChat Worlds SDK `3.10.5` / Unity `2022.3.22f1` / UdonSharp `1.x` / YamaPlayer バックエンド
> **対象ログ**: `output_log_2026-12-07_20-47-10.txt`（Test 1〜4）、`output_log_2026-12-07_21-17-26.txt`（大人数テスト）
> **対象録画**: `Temp\Test Video\` 配下 8 本（Test 1〜4 ＋ 大人数テスト Before 2 本・After 2 本、全て 1920×1080・60.000fps CFR）
> **関連設計書**: [13_DELAY_OPTIMIZATION_DESIGN.md](13_DELAY_OPTIMIZATION_DESIGN.md) / [17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md](17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md) / [18_RUNTIME_DELAY_TEST_RUNBOOK.md](18_RUNTIME_DELAY_TEST_RUNBOOK.md) / [19_MULTI_PERFORMER_SYNC_TEST_DESIGN.md](19_MULTI_PERFORMER_SYNC_TEST_DESIGN.md)

---

## エグゼクティブサマリー

Test 1〜4（計 **111 サイクル** の 1080p/60fps フレーム解析、およびランタイム構造化ログ `[SSS-Delay]` 1,620 イベント）の定量分析により、以下 5 点の決定的知見を得た。

1. **ランタイム自動検証・ゼロ負荷原則は 100% PASS**: 上演中の `[SSS-Delay]` ログ出力 **0 件**、上演中 Ping/Relay 送信 **0 回**（`ZeroPlaybackPing=True`）、定常 FPS `70.6〜71.6 fps`、再生開始時フレーム時間最大 `19.1〜21.7 ms`（33ms 超スパイク 0 件）。
2. **`Stats.RoundTripTime` の実機動作を確認**: VRChat SDK `3.10.5` 実機上で `Stats.RoundTripTime`（整数 ms）が正常に取得でき、Low-Ping（`med = 21.0 ms`, `stdev = 2.42 ms`）・High-Ping（`med = 283.5 ms`, `stdev = 2.02 ms`）の両条件で極めて安定していることを確認した。一方、`Networking.SimulationTime(player)`（および同値である `Stats.FinalDelay(player)`）は High-Ping 条件で **`stdev = 53.6 ms`（328.9〜517.7 ms の ±100ms 振動）** を示し、単独での直接オフセット適用には不適（[13_DELAY_OPTIMIZATION_DESIGN.md](13_DELAY_OPTIMIZATION_DESIGN.md) §7.2 の中止条件に該当）と判定した。
3. **「260ms vs 500ms」問題の決着**: 低遅延（`region(jp)`）と高遅延（`region(eu)`）の 2 条件から純粋なシステム固定遅延 `D_IK固定分` を分離した結果、アバター動作開始基準（Onset）で **`約 180 ms`**（Low-Ping: `187.7 ms`、High-Ping: `170.2 ms`）、リモート補間 50% 到達基準（Mid50）で **`約 210 ms`** と確定した。**500ms（PyPyDance 報告値）は純粋なシステム遅延としては約 300ms 過大**（Combined MAE `244.2 ms`、55/55 サイクルで ±80ms 超）であり、**現行 SSS の `260 ms`＋Ping 三角測量も約 90〜115ms 過補償**（Combined MAE `99.7 ms`、38/55 サイクルで ±80ms 超）となっていた。
4. **重大バグの発見（`SeekErr = +105.1 ms` 負オフセット・クランプ問題）**: Test 4（High-Ping、`Offset_a = -148.0 ms`）において、動画が目標再生時刻より **`+105.1 ms` 先行** する重大バグを発見した。原因は `SSSCore.cs` の `GetTargetStageVideoTime()` が `elapsed + Offset < 0` を `0.0f` にクランプし、`NetStartStagePlayback()` が待機せず即座に `0.0f` から再生を開始するためである。
5. **最適実装案（`Stats.RoundTripTime / 2` Zero-Ping 方式 ＋ `START_LEAD_MS = 500` 待機シーク）**:
   - **主推定器**: `Stats.RoundTripTime / 2`（`N=5` 中央値）＋ `BaseSystemDelay = 180 ms`（人間反応用 `PerformerHumanOffsetMs = 0` を分離）へ移行する。これにより Combined MAE は **`99.7 ms → 32.3 ms`**（±80ms 超は **`38/55 → 2/55`**）、収束時間は **0.0 秒**、ビーコン Ping/Relay RPC は **完全ゼロ（80 人規模でも負荷ゼロ）** となる。
   - **同時修正**: `BeginSynchronizedStagePlayback` で開始時刻を未来（`+500 ms`）に設定し、負オフセット時の遅延再生と 0.35 秒後のワンショット検証シークを導入することで、`SeekErr` を `< 15 ms` に抑える。
6. **大人数テスト（13〜15 人・演者 10〜12 人 / §10）による統合知見**:
   - **Ping 三角測量の RPC ストーム破綻**: 13〜15 人環境でビーコン RPC が **23〜25 倍** に激増し、VRChat のレート制限により **17.4〜25.2% のサンプルが >500 ms キュー滞留**（`Raw P95 = 2,391 ms`、`SkewAnom = 700`）を起こした。一方、`Stats.RoundTripTime` は RPC ストームの影響を一切受けず **`17〜20 ms`（`stdev = 1.9〜2.8 ms`）** で完全安定していた。
   - **群衆 IK バッファ拡大の発見と統合式**: `RTT = 19 ms` のままでも、13〜15 人（45 fps）環境では VRChat 側の群衆 IK バッファが拡大し、実測 `L_true (Onset)` が **`209 ms → 265〜290 ms`**、`SimDelay` が **`210 ms → 312〜321 ms`（かつ `IQR = 1.5〜7.0 ms` と極めて安定）** へ上昇した。このため、最終実装案は **`RTT/2` を主軸としつつ、`SimDelay_IQR <= 25 ms` ゲート付きで観客側の群衆 IK 超過分（最大 `+120 ms`）を安全に吸収する統合アーキテクチャ（§10.5）** へ進化させた。

---

## 1. テスト環境と録画・計測メタデータ

### 1.1 録画ファイル一覧（観測クライアント: `P1` / `Role=Aud` / Instance Owner）

| テスト | 録画ファイル (`Temp\Test Video\`) | 再生時間帯 | リージョン / 人数 | テストケース (`CaseName`) | 有効サイクル数 `N` |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **Test 1** | `2026-12-07 20-59-31.mkv` (128.18s) | `21:00:03–21:00:33` | `region(jp)` / 3P (`Perf=P2`) | `Case [1/3] Exp1_TargetT_Min3` | 28 (`k=2..29`) |
| **Test 2** | `2026-12-07 21-01-42.mkv` (50.30s) | `21:01:50–21:02:20` | `region(jp)` / 3P (`Perf=P2`) | `Case [2/3] Exp4A_VideoT_Min3` | 28 (`k=2..29`) |
| **Test 3** | `2026-12-07 21-02-35.mkv` (55.47s) | `21:02:54–21:03:25` | `region(jp)` / 3P (`Perf=P2`) | `Case [3/3] Exp4B_VideoT_MethodA` | 28 (`k=2..29`) |
| **Test 4** | `2026-12-07 21-06-42.mkv` (46.07s) | `21:06:54–21:07:24` | `region(eu)` / 4P (`Perf=P3`) | `Case [1/3] Exp1_TargetT_Min3` | 27 (`k=2..28`) |

- 全 4 本とも `1920×1080`、**`60.000 fps` CFR（1 フレーム = `16.67 ms`）**、カメラ完全固定。
- 機械的トリガー（`SSSMechanicalSyncTrigger`）: `HorizontalStep`（1.0 秒間隔、`±0.5 m`、`teleportLerpOnRemote = true`）。

### 1.2 光学トラッキング手法と対称性検証

- 初期のバウンディングボックス差分法では、動画スクリーン前面に重なる演者アバターの白フラッシュ混入および PhysBone（髪・衣装）の揺れ遅れにより、左右ステップ間で最大 133ms の見かけ非対称が生じた。
- これを排除するため、ネイティブ 1080p/60fps で演者頭部の剛体オブジェクト（緑色リーフ装飾、中央値 `544〜780 px`）の重心 X 座標を全フレーム追跡し、速度立ち上がり（`sgn * vx >= max(12, 3 * idle + 8) px/frame`）で動作開始フレーム `t_avatar (Onset)` を検出した。
- 12 フレーム連続ストリップの目視確認および偶数/奇数サイクル比較により、Test 1 で `Even = -83.3 ms / Odd = -75.0 ms`（差 `8.3 ms`）、Test 3 で `Even = -91.7 ms / Odd = -100.0 ms`（差 `8.3 ms`）と高い方向対称性を確認した。

---

## 2. ランタイム自動検証・ゼロ負荷アサーション結果

`output_log_2026-12-07_20-47-10.txt` の `Ev=VerifySummary` および全 `[SSS-Delay]` イベント（計 1,620 件）の集計結果は以下の通り。

| 検証項目 | Test 1 | Test 2 | Test 3 | Test 4 | 判定 |
| :--- | :---: | :---: | :---: | :---: | :---: |
| 上演中 `[SSS-Delay]` ログ出力 | 0 件 | 0 件 | 0 件 | 0 件 | **PASS** |
| `ZeroPlaybackPing`（上演中 Ping/Relay=0） | True | True | True | True | **PASS** |
| `PostRecalcPass` / `PerfExcludedPass` / `NonBeaconZeroRelayPass` | All True | All True | All True | All True | **PASS** |
| `SteadyFps`（定常 FPS） | `71.1 fps` | `71.5 fps` | `71.6 fps` | `70.6 fps` | **PASS** |
| `PlayStart0.5sMax`（再生開始時最大フレーム時間） | `20.9 ms` | `20.3 ms` | `19.1 ms` | `21.7 ms` | **PASS** (<33ms) |
| `LoadSec`（ロード時間） | `5.69 s` | `5.43 s` | `5.45 s` | `5.45 s` | **PASS** |
| `Outliers` / `SkewAnom` / `RejectedRpcs` | `0 / 0 / 0` | `0 / 0 / 0` | `0 / 0 / 0` | `0 / 0 / 0` | **PASS** |

---

## 3. API プローブ結果（[13_DELAY_OPTIMIZATION_DESIGN.md](13_DELAY_OPTIMIZATION_DESIGN.md) §5.1 の確定）

| API | 実機動作 | Low-Ping (Test 1, N=16) | High-Ping (Test 4, N=18) | 評価・設計判断 |
| :--- | :---: | :--- | :--- | :--- |
| **`Stats.RoundTripTime`** | **動作** (`int` ms) | `med = 21.0 ms`, `stdev = 2.42 ms` (`[16..23]`) | `med = 283.5 ms`, `stdev = 2.02 ms` (`[279..286]`) | **最優秀**。`RTT/2` の標準偏差は `1.0〜1.2 ms`、RPC 負荷ゼロ、時計ズレ無関係、収束 0.0 秒。 |
| **`Stats.RoundTripVariance`** | **動作** (`float`) | `med = 6.0`, `[2..11]` | `med = 5.0`, `[1..9]` | ジッター監視・信頼度指標として利用可能。 |
| **`Networking.SimulationTime`** | **動作** (`float` s) | `med = 220.2 ms`, `stdev = 19.2 ms` (`[190.2..247.4]`) | `med = 414.1 ms`, **`stdev = 53.6 ms` (`[328.9..517.7]`)** | **High-Ping で不安定**。`RttVar=3..6` の安定回線下でも ±100ms 振動し、`Est_L(Med9)` も 1 秒間で `395→508 ms`（`+113 ms`）へ急変した。 |
| **`Stats.FinalDelay(player)`** | **動作** (`float` s) | `SimDelay` と全 534 プローブで `< 0.5 ms` 差 | `SimDelay` と全プローブで `< 0.5 ms` 差 | 実質的に `Time.realtimeSinceStartup - SimulationTime(player)` と同値。 |

### Ping 三角測量（`LegacyMin3` / `MethodA Med9`）のバイアスと時計ズレ

- **Udon フレーム受信オーバーヘッド**: 三角測量による片道遅延推定 `Est_d` / `Est_dA` は、`RTT/2` に対して **1 クライアントあたり `+8〜+16 ms`（演者＋観客合算で `+25〜+30 ms`）** の上振れバイアスを含む（Low-Ping: `RTT/2 = 10.5 ms` に対し `Min3 = 19.0 ms`, `Med9 = 25.0 ms`／High-Ping: `RTT/2 = 141.8 ms` に対し `Min3 = 148.0 ms`, `Med9 = 157.0 ms`）。
- **クライアント間時計ズレ (`GetServerTimeInMilliseconds`)**: 有向ペア遅延の双方向差から、`clock_p - clock_a` は Test 1: `-5.5 ms`、Test 2: `-3.8 ms`、Test 3: `-4.3 ms`、Test 4: `+18.0 ms` であった。三角測量では双方向平均で相殺されるが、真値 `L_true` の算出時には明示的に補正（`L_true_corr = ΔOffset + Δt_obs + (clock_p - clock_a)`）を行った。

---

## 4. 全 4 テスト フレーム単位計測結果（計 111 サイクル）

| 指標 | Test 1 (`TargetT+Min3`, JP) | Test 2 (`VideoT+Min3`, JP) | Test 3 (`VideoT+MethodA`, JP) | Test 4 (`TargetT+Min3`, EU) |
| :--- | :---: | :---: | :---: | :---: |
| 演者 `d_p` / 観客 `d_a`（適用値） | `18.5 / 19.0 ms` | `25.8 / 21.0 ms` | `24.0 / 22.0 ms` | `142.5 / 148.0 ms` |
| 相対オフセット `ΔOffset = Offset_p - Offset_a` | `+297.5 ms` | `+306.8 ms` | `+306.0 ms` | `+550.5 ms` |
| 時計ズレ補正 `clock_p - clock_a` | `-5.5 ms` | `-3.8 ms` | `-4.3 ms` | `+18.0 ms` |
| `SeekErr_HUD` (`t_vtime - t_target`) med / mean | `+16.7 / +18.5 ms` | `+16.7 / +23.8 ms` | `+0.0 / +6.5 ms` | **`-100.0 / -102.5 ms`** |
| `SeekErr_Vis` (`t_screen - t_target`) med / mean | `+16.7 / +19.0 ms` | `+16.7 / +23.8 ms` | `+16.7 / +15.5 ms` | **`-100.0 / -101.2 ms`** |
| `RenderDelay` (`t_screen - t_vtime`) med / mean | `0.0 / +0.6 ms` | `0.0 / 0.0 ms` | `+16.7 / +8.9 ms` | `0.0 / +1.2 ms` |
| `Δt_obs (Onset)` (`t_avatar - t_target`) med / IQR | `-83.3 ms` (`33.3`) | `-66.7 ms` (`50.0`) | `-100.0 ms` (`66.7`) | `-133.3 ms` (`50.0`) |
| `Δt_obs (Mid50)` med / IQR | `-50.0 ms` (`70.8`) | `-33.3 ms` (`70.8`) | `-50.0 ms` (`54.2`) | `-100.0 ms` (`58.3`) |
| リモート補間時間 (`StepDur`) med | `100.0 ms` | `100.0 ms` | `100.0 ms` | `100.0 ms` |
| **`L_true_corr (Onset)`** med / mean (IQR) | **`208.7 / 211.6 ms`** (`33.3`) | **`236.3 / 225.0 ms`** (`50.0`) | **`201.7 / 211.2 ms`** (`66.7`) | **`435.2 / 436.4 ms`** (`50.0`) |
| **`L_true_corr (Mid50)`** med / mean (IQR) | **`242.0 / 255.1 ms`** (`70.8`) | **`269.7 / 267.3 ms`** (`70.8`) | **`251.7 / 254.7 ms`** (`54.2`) | **`468.5 / 478.4 ms`** (`58.3`) |
| `E2E (Onset)` (`t_avatar - t_screen`) med / MAE / `>80ms` | `-100.0 / 99.4 ms` (`22/28`) | `-100.0 / 101.8 ms` (`20/28`) | `-116.7 / 106.0 ms` (`20/28`) | `-33.3 / 43.2 ms` (`3/27`)* |

> **\*Test 4 の見かけ E2E に関する重要注記**: Test 4 で `E2E (Onset)` が `-33.3 ms` と小さく見えたのは、**「約 -133ms の過補償（アバター先行）」と「約 -100ms の動画先行バグ（`SeekErr = +105.1 ms`）」が偶然相殺したため**である。Test 1 で `TargetTime`（シアン）と `VideoTime`（黄）・画面白フラッシュを分離していなければ、この重大バグは完全に隠蔽されていた。

---

## 5. 物理モデル分解と「260ms vs 500ms」の決着

### 5.1 固定遅延 `D_IK固定分` とネットワーク遅延 `d_p + d_a` の分離

真の片道通信遅延 `d_p + d_a`（`RTT_p/2 + RTT_a/2`：Test 1 は `10.5 + 10.3 ≈ 21 ms`、Test 4 は観客 `d_a = 140.8 ms`・演者 `d_p ≈ 124 ms` で合計 `≈ 265 ms`）を `L_true_corr` から差し引くと、純粋なシステム固定遅延は以下となる。

- **`D_IK固定分 (Onset)`**: Low-Ping `208.7 - 21.0 = 187.7 ms` / High-Ping `435.2 - 265.0 = 170.2 ms` → **`約 180 ms`**（RTT が 14 倍に増加しても 1 フレーム以内で一致）。
- **`D_IK固定分 (Mid50)`**: Low-Ping `242.0 - 21.0 = 221.0 ms` / High-Ping `468.5 - 265.0 = 203.5 ms` → **`約 210 ms`**（`100 ms` のリモート補間により Onset より約 `+33 ms` 後ろに重心がある）。

### 5.2 260ms vs 500ms の結論

- **500ms（PyPyDance 報告値）は不採用**: 純粋なシステム遅延としては約 300ms 過大であり、人間側の聴覚・反応遅延や平均観客 Ping を暗黙に吸収した経験値と解釈できる。
- **現行 SSS の `260 ms` も過大**: 実測の `D_IK固定分 (Onset) ≈ 180 ms` に対して `+80 ms` 過大であり、さらに Ping 三角測量の `+25〜30 ms` バイアスが重なるため、現行方式は **Low-Ping で `-88.8 ms`、High-Ping で `-115.3 ms` の系統的過補償** を起こしていた。
- **物理ノイズフロア**: `RttVar = 3〜6 ms` の極安定回線かつ機械的トリガーでも、VRChat のリモートアバター同期ティック量子化により、サイクル毎の `IQR = 33.3〜50.0 ms`（`MAE 下限 ≈ 25〜35 ms`）が不可避の物理下限として存在する。
- **動画描画遅延**: `RenderDelay (S - Y)` は全 4 テストで `med = 0.0 ms`（`mean = 0.0〜8.9 ms`）であり、`YamaPlayer.VideoPlayerHandle.VideoTime` は実表示フレームと 1 フレーム未満で一致している。

---

## 6. 重大バグの原因特定：`SeekErr = +105.1 ms`（負オフセット・クランプ問題）

- **観測事実**: HUD 上の `SeekErr = VideoT - TargetT` は Test 1 (`Offset=-19ms`) で `-16.6 ms`、Test 2 (`-21ms`) で `-22.6 ms`、Test 3 (`-22ms`) で `-11.9 ms`、**Test 4 (`-148ms`) で `+105.1 ms`** となり、厳密に `SeekErr ≈ -Offset_a - 40 ms` に従っていた。
- **原因（`SSSCore.cs` L2299–2305, L3858–3900）**:
  1. `NetStartStagePlayback` 実行時、`elapsed + Offset_a < 0` の場合（`Offset_a = -148 ms` の Test 4 等）、`GetTargetStageVideoTime()`（L3863）が `Mathf.Max(0f, elapsed + Offset_a)` により **`0.0f` へクランプ** する。
  2. そのため、`ResumeLocalVideoPlayer()`（L2302）が待機せずに即座に `0.0f` から再生を開始してしまい、直後の `SeekLocalVideoToCurrentStageTime()`（L3892）も `|VideoTime(0) - targetTime(0)| < 0.005f` のためシークをスキップする。
  3. 以降 `SSSCore.cs` は上演中に再シークを行わないため、動画は `|Offset_a| - AVPro再開ラグ(約40ms) ≈ +105 ms` 先行したまま再生され続ける。

---

## 7. 候補アーキテクチャの反実仮想評価（Test 1 + Test 4 計 55 サイクル）

| 候補アーキテクチャ | Low Bias (Onset) | Low MAE / P95 / `>80` | High Bias (Onset) | High MAE / P95 / `>80` | **Combined MAE (Onset)** | **`>80ms` 合計** | 通信負荷 / 収束 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| 現行 SSS (`260 + Min3`) | `-88.8` | `85.9 / 138.8 / 16` | `-115.3` | `114.1 / 177.0 / 22` | `99.7 ms` | `38/55` | 3-Beacon Ping+Relay |
| 固定フォールバック (`+370 / 0`) | `-161.3` | `158.4 / 211.3 / 27` | `+65.2` | `66.6 / 143.5 / 11` | `113.3 ms` | `38/55` | ゼロ |
| PyPyDance (`500 + RTT_p/2`) | `-301.8` | `298.9 / 351.8 / 28` | `-188.8` | `187.6 / 250.5 / 27` | `244.2 ms` | `55/55` | ゼロ |
| 方式 A (`260 + Med9`) | `-105.3` | `102.4 / 155.3 / 22` | `-120.8` | `119.6 / 182.5 / 22` | `110.8 ms` | `44/55` | 3-Beacon Ping+Relay |
| 方式 A* (`155 + Med9`) | `-0.3` | `26.8 / 61.2 / 1` | `-15.8` | `36.3 / 82.5 / 3` | `31.5 ms` | `4/55` | 3-Beacon Ping+Relay |
| 方式 B/C (`Est_L` @ StageStart) | `+0.7` | `27.0 / 60.6 / 1` | `-72.8` | `74.4 / 134.5 / 12` | `50.3 ms` | `13/55` | ゼロ(B) / 同期(C) |
| **★ RTT/2 直接方式 (`180 + RTT/2`)** | **`+7.9`** | **`29.6 / 58.5 / 1`** | **`-9.6`** | **`35.1 / 76.3 / 1`** | **`32.3 ms`** | **`2/55`** | **RPC ゼロ / 0.0秒 / 80人対応** |
| RTT/2 直接方式 (`200 + RTT/2`, Bal) | `-12.1` | `28.5 / 68.0 / 0` | `-29.6` | `43.6 / 91.3 / 2` | `35.9 ms` | `2/55` | RPC ゼロ / 0.0秒 / 80人対応 |

- **中止条件の適用**:
  - **方式 B / 方式 C**: High-Ping での `SimulationTime` ±100ms 振動（`High MAE = 74.4 ms`, `12/27` 件が ±80ms 超）により **不採用**。
  - **Test 2 (`Min3`) vs Test 3 (`MethodA`)**: 実機 E2E 差は `4.2 ms`（`< 15 ms` 中止条件に該当）。Ping 三角測量は主方式としては廃止し、フォールバック専用とする。

---

## 8. 最適遅延計算実装案（推奨本番アーキテクチャ）

`SSSCore.cs` の **`Update()`/`LateUpdate()`/`FixedUpdate()` ゼロ原則**・**上演中負荷ゼロ原則**・**UdonSharp 1.x 準拠** を維持したまま、以下の 2 本柱を実装することを提案する。

```mermaid
flowchart TD
    A["上演前サンプリング (イベント駆動 / 途中参加即適用)"] --> B{"Stats.RoundTripTime > 0 ?"}
    B -- Yes --> C["Tier 1: RTT/2 Zero-Ping 方式<br/>N=5 中央値 / Ping・Relay RPC 完全停止"]
    B -- No --> D{"Ping 三角測量 有効?"}
    D -- Yes --> E["Tier 2: MethodA Med9 フォールバック<br/>BaseSystemDelay = 155 ms"]
    D -- No --> F["Tier 3: 固定フォールバック<br/>演者 +250 ms / 観客 0 ms"]
    C --> G["Offset_p = +(180 + HumanOffset + RTT/2)<br/>Offset_a = -(RTT/2)"]
```

### 8.1 第 1 の柱：`Stats.RoundTripTime / 2` Zero-Ping 推定器（3 段階フォールバック付き）

1. **Tier 1（主方式）**: `Stats.RoundTripTime > 0` の場合、リングバッファ（`N = 5`）の中央値 `rttMedMs` を用い、以下を適用する（初回サンプル取得時点で即適用可能なため、途中参加者の収束時間は **0.0 秒**）。
   - 演者: `Offset_p = +(BaseSystemDelayMs + PerformerHumanOffsetMs + rttMedMs * 0.5f) / 1000f`
   - 観客: `Offset_a = -(rttMedMs * 0.5f) / 1000f`
   - 既定値: `BaseSystemDelayMs = 180`（実測物理 IK 定数）、`PerformerHumanOffsetMs = 0`（Exp-5 人間トリガー測定で別途調整可能に分離）。
   - **ビーコン Ping / Relay RPC の完全停止**: Tier 1 稼働中は 3 ビーコン Ping・中継 RPC を一切送信しない。これにより 80 人規模でも遅延計測の通信負荷が **完全ゼロ** になる。
2. **高ジッター安全ガード**: `Stats.RoundTripVariance` を監視し、高ジッター環境（例: `RttVar > 40 ms`）ではログ記録および有界マージン（例: `Mathf.Clamp(rttVar * 0.5f, 0f, 60f)`）の適用を検討する（高ジッター環境での追加検証対象）。
3. **Tier 2 / Tier 3（フォールバック）**: 将来の SDK 変更等で `Stats.RoundTripTime <= 0` の場合のみ既存の Ping 三角測量（`MethodA Med9`、`BaseSystemDelayMs = 155`）へ縮退し、さらに計測不能時は固定フォールバック（演者 `+250 ms`・観客 `0 ms`）へ落とす。

### 8.2 第 2 の柱：負オフセット時の遅延再生とワンショット検証シーク（`SeekErr = +105 ms` 修正）

1. **未来開始タイムスタンプ（`START_LEAD_MS = 500`）**: `BeginSynchronizedStagePlayback()` にて `_stageStartServerTime = Networking.GetServerTimeInMilliseconds() + 500` とする。
2. **負オフセット時の遅延再開**: `NetStartStagePlayback()` で `rawTarget = (now - _stageStartServerTime) / 1000f + GetOffsetSeconds()` を計算し、`rawTarget < -0.005f` の場合は動画を `0.0f` で一時停止したまま `SendCustomEventDelayedSeconds(nameof(DelayedResumeLocalStage), -rawTarget)` を予約する（セッション ID 一致チェックで古い予約を破棄）。
3. **ワンショット検証シーク**: ローカル再生開始の `0.35 秒後` に `SendCustomEventDelayedSeconds(nameof(VerifyPostStartVideoSync), 0.35f)` を 1 回だけ実行し、`|VideoTime - targetTime| >= 0.015f` の場合のみ `SeekLocalVideoToCurrentStageTime()` を実行する。これにより `Update()` 負荷ゼロのまま `SeekErr` を `< 15 ms` に収める。

---

## 9. 次の検証ステップ

1. **本実装案の適用と Exp-1 再測定**: `SSSCore.cs` に第 1・第 2 の柱を実装し、Low-Ping (`jp`) / High-Ping (`eu`) で再測定して `MAE ≈ 30〜35 ms`・`|SeekErr| < 15 ms` を確認する。
2. **大人数テスト（[19_MULTI_PERFORMER_SYNC_TEST_DESIGN.md](19_MULTI_PERFORMER_SYNC_TEST_DESIGN.md)）**: 演者 10 人以上環境で Ping/Relay RPC ゼロおよび演者間同期を確認する。
3. **Exp-5 人間トリガー測定**: 実演者の手拍子・ダンスにより `PerformerHumanOffsetMs`（例: `0` vs `+30〜+60 ms`）の最適値を確定する。


---

## 10. 大人数テスト分析（13〜15 人・演者 10〜12 人 / BeaconAssignment Before vs After）

### 10.1 テスト環境・録画とセッション対応表

- **対象ログ**: `output_log_2026-12-07_21-17-26.txt`（観測クライアント: `P7` / `Role=Aud` / `region(jp)`）
- **対象録画**: `Temp\Test Video\` 配下 4 本（全て `1920×1080`・`60.000 fps` CFR、`Case [3/3] Exp4B_VideoT_MethodA`, `AutoRot=OFF`）

| セッション | 録画ファイル | 再生時間帯 | ビーコン構成 | 人数 (`Perf`) | `P7` Mode / Offset |
| :--- | :--- | :--- | :--- | :---: | :--- |
| **Before #1 (Sess 2)** | `2026-12-07 21-31-23.mkv` (111.3s) | `21:32:11–21:32:42` | `AutoBeacon` (`-1/-1/-1`, 演者 `P2,P3,P5`) | 13 (`10`) | `Fallback (Samples=2)` / `0.0 ms` |
| **Before #2 (Sess 3)** | `2026-12-07 21-33-15.mkv` (40.5s) | `21:33:19–21:33:49` | `AutoBeacon` (`-1/-1/-1`, 演者 `P2,P3,P5`) | 13 (`10`) | `Fallback (Samples=1)` / `0.0 ms` |
| **After #1 (Sess 4)** | `2026-12-07 21-34-41.mkv` (60.5s) | `21:35:05–21:35:35` | `AssignedSlot0` (`11/7/4`, ステージ外観客) | 13 (`10`) | `Fallback (Samples=1)` / `0.0 ms` |
| **After #2 (Sess 5)** | `2026-12-07 21-35-45.mkv` (前半) | `21:36:04–21:36:34` | `AssignedSlot0` (`11/7/4`, ステージ外観客) | 14 (`10`) | `Fallback (Samples=1)` / `0.0 ms` |
| **After #3 (Sess 6)** | `2026-12-07 21-35-45.mkv` (後半) | `21:37:54–21:38:24` | `AssignedSlot0` (`11/7/4`, ステージ外観客) | 15 (`12`) | `Fallback (Samples=1)` / `0.0 ms` |

### 10.2 `BeaconAssignment` 負荷押し付け効果（Before vs After）

21:34:06〜21:34:28 にステージ外観客 3 名（`Slots = 11/7/4`）へビーコンを割り当てた結果、**演者 10〜12 名からの Ping/Relay RPC 負荷を 100% 除去**（`PerfExcludedPass=True`, `ForcedSlot0Pass=True`, `NonBeaconZeroRelayPass=True`）できた。

| 指標 | Before #1 (13P) | Before #2 (13P) | After #1 (13P) | After #2 (14P) | After #3 (15P) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| `LoadSec` / `LoadingMax` | `16.44s` / `63.8ms` | `11.89s` / `72.6ms` | `11.69s` / **`44.3ms`** | `12.12s` / **`43.7ms`** | `13.99s` / `63.2ms` |
| `SteadyFps` / `SteadyMax` | `45.0` / `85.7ms` | `47.5` / `49.1ms` | `47.3` / **`39.9ms`** | `46.3` / **`39.4ms`** | `43.4` / `54.1ms` |
| `PlayStart0.5sMax` (>33ms:0) | `26.3 ms` | `29.8 ms` | `26.2 ms` | `29.1 ms` | `31.2 ms` |
| `ZeroPlaybackPing` | **PASS** (`0`) | **PASS** (`0`) | **PASS** (`0`) | **FAIL (`rpcCount=1`)** | **PASS** (`0`) |
| `PostStageRecalc` | PASS | PASS | PASS | PASS (`joinedOrLeft=True`) | PASS |
| 演者側 `MethodA` 収束数 | `9 / 13` (一部 Fallback) | `12 / 13` | `12 / 13` | **`13 / 13`** | **`15 / 15`** |
| 観客 `E2E MAE` (代表演者) | `94.4〜150.6 ms` | `119.8〜143.8 ms` | **`52.4 ms`** | **`60.1 ms`** | `86.9〜88.7 ms` |

- **`Session 5` 途中参加時の 1-RPC 漏洩バグ**: 再生開始 6 秒後（21:36:10）に 14 人目が途中参加した際、`ZeroPlaybackPing: FAIL (rpcCount=1)` が検出された。`PostStageRecalc` による遅延再計算自体は `StageEnd` まで正常に保留されたが、途中参加ハンドシェイク経路に上演中 1-RPC 送信が残留している。

### 10.3 Ping 三角測量 RPC ストーム破綻分析 vs `Stats.RoundTripTime`

- **RPC 量の爆発**: 3 人環境（`SessionPing=9`, `SessionRelay=26`）と比較し、13〜15 人環境ではビーコン 1 人あたり **`SessionPing=169〜211`、`SessionRelay=508〜639`（約 23〜25 倍）** に膨張した（`P7` 単独で 3 セッション計 `770 Ping + 2,186 Relay = 2,956 RPCs`、3 ビーコン合計約 `8,800 RPCs`）。
- **VRChat レート制限によるキュー滞留**: 全サンプルの **17.4〜25.2%** が `>500 ms` 遅延し、`Raw P95 = 1,946〜2,391 ms`（最大 `3,005 ms`）、`SkewAnom = 700` 件、`RejectedRpcs = 24` 件が発生。`Sess 4` では `7->11` 中央値が `1,103 ms` に達し、`P7/P11` の推定遅延が `277〜295 ms` へ誤騰した。
- **`minEdgeSamples` 毒化バグ（`SSSCore.cs` L3176, L3218）**: `EstimatePlayerServerDelayMsInternal` が全エッジの最小サンプル数を取るため、1 つでもサンプル数 1〜2 の古いエッジがあると `P7` 全体が `Mode=Fallback (Offset=0.0 ms)` に固定された（全 5 セッション中 5 回発生）。
- **`Stats.RoundTripTime` の完全耐性**: 同じ 15 人 RPC ストーム下でも、`Stats.RoundTripTime` は **`med = 17.0〜20.0 ms`, `stdev = 1.89〜2.82 ms`** と一切劣化しなかった。

### 10.4 複数演者同時トラッキングと「群衆 IK バッファ拡大」の実証

4 名の演者（`Pink`, `Leaf`, `GreenDress`, `BlueTwin`）を 1080p/60fps で同時追跡した計測結果は以下の通り。

| セッション | `SimDelay` med (`Est_L` / HUD IQR) | `HUD SeekErr` (`S-C`) | `Pink` (`AvOn-C`) | `Leaf` (`AvOn-C`) | `GreenDress` / `BlueTwin` | 演者間スプレッド (`max-min`) | 実測 `L_true (Onset)` |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Before #1** (13P) | `321.1 ms` (`339` / `1.5`) | `-43.5 ms` | `-106.5 ms` | `-56.5 ms` | — | `med=50.0 ms` (`27 cyc`) | `264〜314 ms` |
| **Before #2** (13P) | `315.8 ms` (`351` / `13.5`) | `-3.1 ms` | `-113.6 ms` | `-130.2 ms` | `-150.0 / -125.0 ms` | **`med=83.3 ms`** (`std=34.2`) | `240〜256 ms` |
| **After #1** (13P) | `320.6 ms` (`328` / `4.0`) | `-34.0 ms` (`+58.3`) | **`+0.0 ms`** | — | — | — | `~290 ms` |
| **After #2** (14P) | `312.2 ms` (`309` / `7.0`) | `-35.4 ms` (`+50.0`) | **`+0.0 ms`** | — | — | — | `~290 ms` |
| **After #3** (15P) | `316.5 ms` (`380` / `6.0`) | `-42.3 ms` (`+66.7`) | **`-16.7 ms`** | **`-16.7 ms`** | **`-33.3 / -16.7 ms`** | **`med=83.3 ms`** (`std=32.0`) | `~270〜285 ms` |

- **重大発見（群衆 IK バッファ拡大）**: `RTT` が `18〜20 ms` のままでも、13〜15 人（45 fps）環境では VRChat 側の補間バッファが拡大し、**`L_true (Onset)` が 3 人環境の `209 ms` から `265〜290 ms`（`+60〜80 ms`）へ、`SimDelay` が `210 ms` から `312〜321 ms`（`+100〜110 ms`）へ上昇**した。さらに 45 fps 下では `RenderDelay (S-Y)` も `0.0 ms → +16.7 ms` へ増加した。
- **演者間同期精度**: `After #3`（15P/12 演者）では 4 名の演者全員の中央値が **1 フレーム（`16.7 ms`）以内** に揃い、サイクル毎の 4 名間スプレッド（`max - min`）は `med = 83.3 ms`（`std = 32.0 ms`）であった。

### 10.5 改訂・最終最適遅延計算実装案（全環境統合 3 本柱アーキテクチャ）

3 人環境（JP/EU）と 15 人大人数環境（45 fps）の双方を単一ロジックで破綻なく統合するため、§8 の第 1 の柱を以下のように改訂する。

1. **第 1 の柱（改訂）：`Stats.RoundTripTime / 2` ＋ IQR ゲート付き観客側 `SimulationTime` 群衆 IK 超過補正**
   - **演者 `i`（RPC ゼロ）**: `Offset_p = +(180 + PerformerHumanOffsetMs + RTT_i / 2) / 1000f`。自身の `perfLeadMs` 整数値のみを入室・開始時に 1 回同期する（Ping/Relay RPC は完全廃止）。
   - **観客 `a`（RPC ゼロ）**: `RTT_a / 2` をベースとしつつ、上演前に演者の `SimDelay_i = Time.realtimeSinceStartup - SimulationTime(perf_i)` をサンプリング（`N=9` 中央値＋`IQR`）。**`SimDelay_IQR <= 25 ms` かつ `N >= 7` を満たす場合のみ**（4P High-Ping の `IQR = 47 ms` 振動を自動遮断し、15P 大人数環境の安定拡大 `IQR = 1.5〜7.0 ms` のみを通過させる）、超過分 `CrowdIkExcess = Clamp(0.75 * Med_i(Med(SimDelay_i) - (perfLeadMs_i + RTT_a / 2)), 0, 120 ms)` を加算し、`Offset_a = -(RTT_a / 2 + CrowdIkExcess) / 1000f` とする。
   - **全 3 環境での予測誤差**:
     - **3P Low-Ping (`jp`, 72fps)**: `Excess ≈ +15 ms` → `ΔOffset ≈ 211 ms` vs 実測 `209 ms`（誤差 **`-2 ms`**）
     - **4P High-Ping (`eu`, 72fps)**: `IQR = 47 ms > 25 ms` で遮断 → `ΔOffset = 445 ms` vs 実測 `435 ms`（誤差 **`-10 ms`**）
     - **15P 大人数 (`jp`, 45fps)**: `IQR = 1.5〜7.0 ms <= 25 ms` で通過（`Excess ≈ +90 ms`） → `ΔOffset ≈ 290 ms` vs 実測 `275〜290 ms`（誤差 **`0〜-15 ms`**）
     - **80 人スケーラビリティ**: `SessionPing = 0`、`SessionRelay = 0`、`SkewAnom = 0`、`RejectedRpcs = 0`、手動 `BeaconAssignment` 不要。
2. **第 2 の柱（継続）**: `START_LEAD_MS = 500` 未来開始タイムスタンプ ＋ 負オフセット遅延再生 ＋ 0.35 秒後ワンショット検証シーク（45 fps 環境での `SeekErr = -34〜-43.5 ms` も同時に `< 15 ms` へ圧縮）。
3. **第 3 の柱（大人数テストで判明したバグ修正）**:
   - `Session 5` で判明した途中参加時の上演中 1-RPC 漏洩を遮断し、`ZeroPlaybackPing` を途中参加ありでも 100% PASS させる。
   - Tier 2 フォールバック用 `EstimatePlayerServerDelayMsInternal` の `minEdgeSamples` 計算を「有効エッジ（`>=3` サンプル）のみ」に限定し、1 本の古いエッジによる全滅を防ぐ。
