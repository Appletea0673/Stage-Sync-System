# 29. Test 2-1〜2-3 テスト解析報告書（5P 再現性 ＋ 途中参加回収 ＋ ビルド状態判定）

> **作成日**: 2026-12-08
> **対象計画**: [28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md](28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md)
> **前提レポート**: [27_PHASE0_1_TEST_ANALYSIS_REPORT.md](27_PHASE0_1_TEST_ANALYSIS_REPORT.md)

---

## 1. 最重要発見（実施ビルド判定）

今回実施された `Test 2-1`〜`Test 2-3` のログ（`output_log_2026-12-08_20-09-59.txt`）および 60fps 録画を解析した結果、**本テストは Phase 2 Step 2A（`SSSCore.cs` の RTT 適用切替・`BaseSystemDelay=180`・`Fallback=200/0`・固定フォールバック強制フラグ）が未実装の Phase 1 ビルド** で実行されていることを確認した。

- **根拠**:
  1. `oRepMs = 272 / 285 / 370 ms`（Phase 1 既定の `Base=260`・`Fallback=370` のまま）。
  2. `Est_d = 19.0 / 22.0 / 14.0 ms`、`DeltaLegacyMinusRttHalfMs = +9.0 / +11.5 / +4.0 ms`（旧三角測量が有効のまま）。
  3. 60fps 動画実測が `Onset Bias = -99.4 〜 -121.0 ms`（旧 `260 + 三角測量` 特有の過補償パターン）。
- **結論**: 本回は **「Phase 1 ビルドでの 5P 再現性検証 ＋ No.26 持ち越し課題（`T26-10` インスタンス途中参加）の実機回収」** として極めて価値が高いデータが得られた一方、`Test 2-4 (eu)` / `Test 2-5 (6〜8P)` へ進む前に **Phase 2 Step 2A を `SSSCore.cs` へ実装・ビルドし直す必要がある**。

---

## 2. 実施データ一覧

| テスト | リージョン | 動画ファイル (`Temp\Test Video\`) | 対応 VRChat ログ (`output_log_*.txt`) | セッション・人数・時刻 |
| :--- | :---: | :--- | :--- | :--- |
| **Test 2-1** | `jp` | `2026-12-08 20-15-04.mkv` (55.85s, 60fps) | `output_log_2026-12-08_20-09-59.txt` | Session 1 (`Aud`, 5P, `20:15:24〜20:15:55`) |
| **Test 2-2** | `jp` | `2026-12-08 20-18-31.mkv` (63.65s, 60fps) | `output_log_2026-12-08_20-09-59.txt` | Session 2 (`Aud`, 5P, `20:18:54〜20:19:24`, **`20:19:13` 途中参加**) |
| **Test 2-3** | `jp` | なし | `output_log_2026-12-08_20-09-59.txt` | Session 3 (`Aud`, 5P, `20:22:49〜20:23:19`, `Mode=Fallback`) |

---

## 3. No.26 持ち越し課題 `T26-10`（インスタンス途中参加）の完全回収

Session 2（`Test 2-2`）において、再生開始 19 秒後（`20:19:13`）に `Mashiro_Recon` が VRChat インスタンスへ途中参加（`OnPlayerJoined`）し、以下を実機で初めて完全実証した：

- **`[ASSERT] ZeroPlaybackPing: PASS (rpcCount=0)`**: 上演中の途中参加が発生しても、既存プレイヤー側で Ping/Relay RPC 送信は **0 回**。
- **`[ASSERT] PostStageRecalc: PASS (joinedOrLeft=True, recalcCount=1)`**: 上演終了後にのみ再計算が 1 回発火。
- **上演中負荷ゼロ**: `[SSS-RttShadow]` ログ `0 件`、`SteadyFps = 69.9`、`VerifySeek DiffMs = -43.9ms (DidSeek=False)`。
- **残確認点**: 途中参加者本人（`Mashiro_Recon`）側の `Mode=SeekJoin`・5 秒以内収束ログは、Step 2A 実装後の `Test 2-2` で本人ログを回収して確認する。

---

## 4. 60fps 動画フレーム解析（計 56 サイクル）

| テスト（実測条件） | サイクル数 | HUD Flash (`VideoT-TargetT`) | Onset Bias / P50 / MAE / IQR | Mid50 Bias / P50 | RTT `Base=180+RTT/2` 反実仮想 (`Onset`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Test 2-1 (`20-15-04.mkv`)** | N=29 | `Med -16.7ms` (`-33.3〜0.0`) | **`-99.4 / -83.3 / 99.4 / 50.0 ms`** | `-66.7 / -66.7 ms` | **`Bias -8.4 ms / P50 +7.7 ms`** (`d=+91ms`) |
| **Test 2-2 (`20-18-31.mkv`)** | N=27 | `Med -50.0ms` (`-50.0〜0.0`) | **`-121.0 / -133.3 / 121.0 / 50.0 ms`** | `-60.5 / -100.0 ms` | `SimDelay=151.7ms` の低遅延回で旧方式 `307ms` が過補償 |

- `Test 2-1`・`Test 2-2` ともに `VerifySeek` 誤発火は `0 / 3`、動画先行バグも `0 / 62` サイクル。

---

## 5. Phase 0 / No.22 影モード / No.21 段階 D 5P 再現性

- **Phase 0**: `Ev=RttChange` (`N=120`, `P50=978.0ms`)、`ResumeLagMs` = `43.2 / 44.3 / 55.2 ms`、`ConvergeSec = 0.5s`、`Ev=GuardTriggered = 0`、上演中 `[SSS-RttShadow] = 0`。
- **No.22 影比較**: `Delta(Legacy - RTT/2)` = `+9.0 / +11.5 / +4.0 ms`。
- **Session 3 (`Test 2-3`)**: `Mode=Fallback`（`oRepMs=370ms`, `oLocalMs=0ms`, `WaitMs=367ms`）で `VerifySeek DiffMs=-23.4ms (DidSeek=False)`、`ZeroPlaybackPing: PASS`。
- **No.21 段階 D（5P `jp`, `N=364`）**: `Clogged=0`、`GroupDelay P50=208.0ms`、`FinalDelay P50=232.0ms`、`ReceiveInterval P50=110.0ms`、`UpdateInterval=70.0ms`。No.27 の 3〜4P 結果と完全に一致し、Phase 3 指標の再現性を確認。

---

## 6. 次のアクション

1. **Phase 2 Step 2A の実装・ビルド**: [28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md](28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md) §2 に従い、`SSSCore.cs` へ RTT 推定器（`1.0s` / `N=5` / `IsNetworkSettled` 即時有効化）・異常値ガード・固定フォールバック強制フラグ・`BaseSystemDelay=180` / `Fallback=200/0` を実装し、テストシーンを再ビルドする。
2. **No.28 本計測**: 新ビルドで `Test 2-1`〜`Test 2-5`（`jp` / `eu` / 途中参加者本人ログ / 6〜8P＋45fps）を実施し、M1 完了ゲートを判定する。
