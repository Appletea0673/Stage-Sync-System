# 29. Test 2-1〜2-3 ＆ 途中参加者ログ解析報告書（Step 2A 実装前最終ベースライン）

> **作成日**: 2026-12-08
> **対象計画**: [28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md](28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md)
> **前提レポート**: [27_PHASE0_1_TEST_ANALYSIS_REPORT.md](27_PHASE0_1_TEST_ANALYSIS_REPORT.md)

---

## 1. エグゼクティブサマリー ＆ 実施ビルド判定

2026-12-08 20:29〜20:52 に実施された `Test 2-1`〜`Test 2-3`（観測者ログ `output_log_2026-12-08_20-27-23.txt` ＋ 途中参加者ログ `Temp\Other Player Log\output_log_2026-12-08_20-41-52.txt` ＋ 60fps 動画 3 本）を解析した。

- **実施ビルド判定**: 今回分も **Phase 1 ビルド（Step 2A 未実装：`Base=260`・旧三角測量・`Fallback=370`）** での実施であることを確認（`oRepMs = 420 / 280 / 370 / 281 ms`、`DeltaLegacyMinusRttHalfMs = +9.5〜+14.5 ms`）。
- **今回の最大成果（Step 2A 実装に直結する 2 件の実機発見）**:
  1. **発見 A（途中参加者本人ログ `20-41-52.txt` 初回収）**: `OnDeserialization()` の `IsVideoPlayerPlaying()` ガードにより、途中参加者が動画ロード中に `Mode=SeekJoin` と `VerifyPostStartVideoSync` をバイパスする不具合（`[SSS-Start]`/`[SSS-VerifySeek]` 0 件、`PlayStartMax=491.3ms`）を実機で特定。同時に、旧方式が `Offset=0.0ms`（無補正）になるのに対し、RTT 方式は入室 `0.07s` で `-9.3ms` を即時適用できることを実証した。
  2. **発見 B（`eu` 5P での `ZeroPlaybackPing: FAIL (rpcCount=24)`）**: 高遅延（RTT `~270ms`）環境では上演開始直前に送出された旧ビーコン Ping/Relay RPC 24 件が `IsStagePlaying == true` 後に遅延到着する構造問題を実機で再現。Phase 2 Step 2B（旧ビーコン完全削除）で根絶される。

---

## 2. 実施データ一覧（タイムスタンプ照合表）

| テスト | リージョン | 動画ファイル (`Temp\Test Video\`) | 対応ログ (`output_log_*.txt`) | セッション・人数・時刻 |
| :--- | :---: | :--- | :--- | :--- |
| **eu 5P 計測** | `eu` | `2026-12-08 20-29-03.mkv` (57.67s, 60fps) | `output_log_2026-12-08_20-27-23.txt` | Session 1 (`Aud`, 5P, `20:29:22〜20:29:52`) |
| **Test 2-1** | `jp` | `2026-12-08 20-40-09.mkv` (73.50s, 60fps) | `output_log_2026-12-08_20-27-23.txt` | Session 1 (`Aud`, 4P, `20:40:43〜20:41:13`) |
| **Test 2-2 (観測者)** | `jp` | `2026-12-08 20-43-01.mkv` (56.47s, 60fps) | `output_log_2026-12-08_20-27-23.txt` | Session 2 (`Aud`, 4P, `20:43:18〜20:43:48`, **`20:43:32` 途中参加**) |
| **Test 2-2 (途中参加者)** | `jp` | — | `Temp\Other Player Log\output_log_2026-12-08_20-41-52.txt` | **`20:43:30` 入室** → `20:43:39` 動画再生開始 (`Players=4`) |
| **Test 2-3** | `jp` | なし | `output_log_2026-12-08_20-27-23.txt` | Session 3 (`Fallback`, `20:50:48〜20:51:18`) ＆ Session 4 (`Operational`, `20:51:34〜20:52:04`, 2P) |

---

## 3. 最重要発見：Step 2A 実装に織り込むべき 2 件の不具合・構造問題

### 3.1 発見 A：途中参加者本人ログ（`20-41-52.txt`）で判明した `Mode=SeekJoin` バイパス
1. **`OnDeserialization` の `IsVideoPlayerPlaying()` バイパス（`SSSCore.cs` L842）**:
   - 途中参加者は `20:43:30` に入室したが、`yt-dlp`（3.97s）＋ AVProVideo 展開（`20:43:39` 開始）の計 9 秒間は `IsVideoPlayerPlaying() == false` のため、`OnDeserialization()` 内の `Mode=SeekJoin` 分岐（L845〜863）を通過せず、`[SSS-Start]` および `[SSS-VerifySeek]` が **0 件** となった（`PlayStartMax = 491.3ms`）。
   - **Step 2A 修正**: `OnVideoStart()` / `OnVideoPlay()` 側の途中参加合流時にも `ExecuteLocalStagePlaybackStart(true)`・`[SSS-Start] Mode=SeekJoin`・`VerifyPostStartVideoSync` を確実に発火させる。
2. **旧三角測量の無補正 vs RTT 即時確定**:
   - 旧方式では上演中 Ping 凍結のため途中参加者が `Est_d = 0.0 / Offset = 0.0`（無補正）で固定された。
   - 一方、影モードでは入室 `0.00s` で `RawRtt = 18ms`、`0.07s` で `Settled = True`、`ShadowOffsetMs = -9.3ms` を取得しており、**Step 2A の RTT 方式なら途中参加者も RPC ゼロで 0.1 秒以内に `-RTT/2` を適用可能** であることを実証した。

### 3.2 発見 B：`eu` 5P での `ZeroPlaybackPing: FAIL (rpcCount=24)`
- `eu` 5P（`20:29:22〜20:29:52`）において、`StageStart` 直前に他クライアントから送出された旧ビーコン Ping/Relay RPC **24 件** が `IsStagePlaying == true` 後に遅延到着し、`ZeroPlaybackPing: FAIL (rpcCount=24)` となった（`Est_d` も `144.0 → 145.0ms` に変動）。
- これは旧ビーコン方式の構造的限界であり、**Step 2B（旧ビーコン完全削除）で根絶される**。

---

## 4. 60fps 動画フレーム解析（計 88 サイクル ＋ 93 HUD フラッシュ）

| 動画（条件） | サイクル | HUD Flash (`VideoT-TargetT`) | Onset 実測 (Bias / P50 / MAE / IQR) | Mid50 実測 (Bias / P50 / MAE) | RTT `Base=180+RTT/2` 反実仮想 (`Onset`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **`20-29-03.mkv` (`eu` 5P)** | N=30 | `Med -16.7ms` (`-16.7〜0.0`) | `-104.4 / -116.7 / 104.4 / 66.7 ms` | `-100.6 / -108.3 / 100.6 ms` | **`Bias +10.6 / P50 -1.7 ms`** (`d=+115ms`) |
| **`20-40-09.mkv` (`jp` 4P Test 2-1)** | N=29 | `Med -16.7ms` (`-33.3〜0.0`) | `-101.7 / -100.0 / 101.7 / 66.7 ms` | `-89.7 / -100.0 / 89.7 ms` | **`Bias -1.7 / P50 0.0 ms`** (`d=+100ms`) |
| **`20-43-01.mkv` (`jp` 4P Test 2-2)** | N=29 | `Med -16.7ms` (`-33.3〜0.0`) | `-171.3 / -166.7 / 171.3 / 83.3 ms`※ | `-91.4 / -83.3 / 91.4 ms` | `VerifySeek -17.6ms` / `ZeroPingPass=True` |

※ `20-43-01.mkv` の演者アバターはロングヘアー・揺れ物が大きく、`Onset` が重心移動より早めに反応したため `Mid50 (-91.4ms)` を基準に評価。

---

## 5. Test 2-3（Fallback / Operational 切替）＆ Phase 0 / No.21 段階 D 再現性

- **Test 2-3 (`jp` 2P)**: Session 3（`Mode=Fallback`, `oRepMs=370ms`, `WaitMs=366ms`, `VerifySeek=-26.3ms`）→ Session 4（`Mode=Operational`, `oRepMs=281ms`, `WaitMs=303ms`, `VerifySeek=-12.2ms`）ともに誤発火ゼロ・`ZeroPingPass=True`。
- **Phase 0 / 影モード**: `Ev=RttChange P50 = 1007.0ms`（観測者）/ `1026.0ms`（途中参加者）、`ResumeLagMs = 40.0〜56.5ms`、`Ev=GuardTriggered = 0`、上演中 `[SSS-RttShadow] = 0`。
- **No.21 段階 D (`Ev=ApiProbe`)**: 観測者 651 件（`Clogged=0`, `GroupDelay P50=218.0ms`, `UpdateInterval=70.0ms`, `ReceiveInterval P50=110.0ms`）、途中参加者 11 件（`GroupDelay P50=198.0ms`, `UpdateInterval=70.0ms`）。

---

## 6. 次のアクション（Step 2A 実装 → No.28 本計測）

1. **`SSSCore.cs` Step 2A 実装**:
   - `Stats.RoundTripTime`（`1.0s` / `N=5` 中央値 / `IsNetworkSettled` 即時有効化）へ `_networkDelay` 供給源を切替。
   - **発見 A 対応**: 途中参加者の `OnVideoStart` / `OnVideoPlay` 経路でも `Mode=SeekJoin` ログと `VerifyPostStartVideoSync` が確実に動くよう修正。
   - 異常値ガード（3 回連続で `+200ms / 0ms` フォールバック）・固定フォールバック強制フラグ・`BaseSystemDelay=180`（Advanced 退避）・`PerformerHumanOffsetMs=0`・Editor 旧値 `260` 警告を実装。
2. **ビルド・アップロード後、No.28 の `Test 2-1`〜`Test 2-5` を本実施**する。
