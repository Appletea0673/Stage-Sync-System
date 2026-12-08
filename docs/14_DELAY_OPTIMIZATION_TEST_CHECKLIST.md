# 14. Stage Sync System v3.0 手動テストチェックリスト（V4：遅延計算最適化システム群 Exp-0〜Exp-5）

本チェックリストは、[13_DELAY_OPTIMIZATION_DESIGN.md](13_DELAY_OPTIMIZATION_DESIGN.md) に基づき実装した **遅延最適化システム群（方式A Shadow/A-B・APIプローブ・構造化ログ・録画HUD・シミュレータ v2・テスト動画/ログ解析ツール）** を段階的に検証・採択するための確認用リストです。

※ 実測（Exp-0/1）完了まで本番定数（`BaseSystemDelay=260ms`, `AudienceDelays=370ms`）およびデフォルト `_delayEstimatorMode=0` は変更しません。

---

## 1. 自動コンパイル・単体テスト

- [x] **T4-01 Roslyn コンパイル・静的チェック全パス (`tools\verify_unity_compile.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` を実行し、全 14 項目が `[PASS]`（終了コード 0）になること。
- [x] **T4-02 Unity Editor 自動テスト全パス (`AutomatedVerificationTests`)**:
  * Unity メニュー `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、`DelayOpt` 関連テスト（`ComputeServerDeltaMs` ラップアラウンド、`ComputeIQRFromBuffer`、`EvaluateMethodAConfidencePure`、`DelayEstimatorMode == 0`、送信者認証、辞書クリーンアップ、Monitor/Simulator 契約）を含む全件がパスし、`SSSReportWindow` に `0 Failed` で表示されること。

- [x] **T4-03 オフライン・シミュレータ v2 実行 (`DelaySimulation`)**:
  * Unity メニュー `Tools > Stage Sync System > Test > Run Delay Optimization Simulation` を実行し、4プロファイル×5方式（`FixedFallback` / `CurrentMin3` / `MethodA` / `MethodB` / `MethodC`）の MAE / P95 / P99 / Max / `>80ms` 件数レポートが `SSSReportWindow` に出力されること。
結果は以下の通り。
# Stage Sync System Delay Optimization Simulator v2 Report
Timestamp: 2026-12-07 13:45:04 | Trials/Profile: 1000 | Rounds: 9

## 1. Domestic Uniform Low-Latency (8P) (Beacon Relay: 21 pkts/round)
| Method | MAE (ms) | P95 (ms) | P99 (ms) | Max (ms) | >80ms Count | Conv Samples |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| FixedFallback | 57.08 | 74.83 | 80.00 | 87.63 | 10 | 0 |
| CurrentMin3 | 12.60 | 28.69 | 32.42 | 35.02 | 0 | 3 |
| MethodA | 11.57 | 26.90 | 31.01 | 33.39 | 0 | 9 |
| MethodB | 8.41 | 16.97 | 19.44 | 21.30 | 0 | 9 |
| MethodC | 8.41 | 16.97 | 19.44 | 21.30 | 0 | 9 |
- §7.1 Verdict (MethodA vs FixedFallback): MAE improvement = **79.7%**

## 2. International Mixed JP-US-EU (12P) (Beacon Relay: 33 pkts/round)
| Method | MAE (ms) | P95 (ms) | P99 (ms) | Max (ms) | >80ms Count | Conv Samples |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| FixedFallback | 67.91 | 83.71 | 88.14 | 90.64 | 126 | 0 |
| CurrentMin3 | 15.21 | 30.28 | 34.85 | 37.36 | 0 | 3 |
| MethodA | 12.63 | 27.19 | 31.35 | 34.02 | 0 | 9 |
| MethodB | 8.54 | 17.48 | 20.48 | 23.78 | 0 | 9 |
| MethodC | 8.54 | 17.48 | 20.48 | 23.78 | 0 | 9 |
- §7.1 Verdict (MethodA vs FixedFallback): MAE improvement = **81.4%**

## 3. High-Jitter WiFi Performer (8P) (Beacon Relay: 21 pkts/round)
| Method | MAE (ms) | P95 (ms) | P99 (ms) | Max (ms) | >80ms Count | Conv Samples |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| FixedFallback | 9.20 | 20.89 | 24.63 | 27.22 | 0 | 0 |
| CurrentMin3 | 35.82 | 53.44 | 57.09 | 60.82 | 0 | 3 |
| MethodA | 29.43 | 47.50 | 51.59 | 53.61 | 0 | 9 |
| MethodB | 8.48 | 17.16 | 19.83 | 25.25 | 0 | 9 |
| MethodC | 8.48 | 17.16 | 19.83 | 25.25 | 0 | 9 |
- §7.1 Verdict (MethodA vs FixedFallback): MAE improvement = **-219.9%**

## 4. Large Instance Mixed (60P) (Beacon Relay: 177 pkts/round)
| Method | MAE (ms) | P95 (ms) | P99 (ms) | Max (ms) | >80ms Count | Conv Samples |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| FixedFallback | 38.20 | 55.18 | 59.06 | 61.61 | 0 | 0 |
| CurrentMin3 | 23.21 | 40.32 | 43.90 | 48.55 | 0 | 3 |
| MethodA | 18.30 | 34.93 | 38.97 | 43.63 | 0 | 9 |
| MethodB | 8.36 | 16.62 | 19.74 | 23.52 | 0 | 9 |
| MethodC | 8.36 | 16.62 | 19.74 | 23.52 | 0 | 9 |
- §7.1 Verdict (MethodA vs FixedFallback): MAE improvement = **52.1%**




---

## 2. Exp-0：APIプローブ + 最小測定環境（実機録画 1 回）

- [x] **T4-04 All-Intra 60fps テスト動画の生成**:
  * `powershell -ExecutionPolicy Bypass -File tools\generate_sync_test_video.ps1` を実行し、`Temp\sss_sync_test_60fps_allintra.mp4`（60fps、全フレームキーフレーム、1秒ごと白フラッシュ、12bit バイナリフレームカウンタバー描画）が生成されること。
- [x] **T4-05 HUD & Runtime Verification Suite の配置**:
  * Unity メニュー `Tools > Stage Sync System > Test > Setup Delay Measurement HUD` および `Tools > Stage Sync System > Test > Setup Runtime Verification Suite` を実行し、録画画角内に HUD と `SyncFlashBox` が表示されること（`InitializeOnLoad` 自動配置は廃止済み。削除は `Remove Delay Measurement HUD` / `Remove Runtime Verification Suite` を使用）。
- [ ] **T4-06 VRChat 実機 API プローブ確認**:
  * 2人以上で VRChat に入り、`[SSS Delay HUD]` と `output_log_*.txt` の `[SSS-Delay] Ev=Probe` において `SimDelay`（`Networking.SimulationTime` 差分）、`FinalDelay`（`Stats.FinalDelay`）、`Rtt`（`Stats.RoundTripTime`）、`RttVar`（`Stats.RoundTripVariance`）が有効値で記録されること。
  * **上演中負荷ゼロ確認**: `StageStart`〜`StageEnd` 間に `[SSS-Delay]` ログが 0 件、`[SSS-RT-SUMMARY]` の `ZeroPlaybackPing: PASS` であること。

---

## 3. Exp-1：機械的トリガー測定（真値確定・`SimulationTime` 妥当性判定）

- [ ] **T4-07 低 Ping / 高 Ping 2条件での録画フレーム解析**:
  * 演者ローカルでテスト動画のフラッシュに連動した機械的トリガー動作を行い、観客側 60fps 以上で録画し、「動画フラッシュのフレーム」と「アバター動作開始のフレーム」の差から `D_IK固定分` と `d_演者 + d_観客` を分離すること。
  * **判定**: `SimulationTime` 差分（`Est_L`）が真値と相関するか（一致 / 定数差 / 無相関）を記録し、260ms vs 500ms の一次判定を行うこと。

---

## 4. Exp-2 & Exp-3：Shadow モード実機運用 & ログ解析

- [ ] **T4-08 Shadow モードログ解析 (`tools\analyze_delay_logs.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\analyze_delay_logs.ps1` を実行し、`Mid-stage [SSS-Delay] logs: 0`、および `Est_d`（Legacy Min3）と `Est_dA`（Method A Med9）・`ShadowOffsetA/B/C` の分布を比較できること。

---

## 5. Exp-4 & Exp-5：A/B 実機測定・採択判定（§7.1 / §7.2）

- [ ] **T4-09 `_delayEstimatorMode = 1`（Method A）での A/B 実機比較**:
  * `SSSCore` Inspector の `Delay Estimator Mode` を `1` に切り替えて録画比較し、§7.1 採択基準（固定方式比 MAE 改善、P95 ≤ ±45〜50ms、`>80ms` 誤差 0 件、途中参加 5 秒以内収束）と §7.2 中止条件（Kill Criteria）を判定すること。

---

## 気になった点（任意）

- （Exp-0〜Exp-5 で気づいた実機挙動・APIプローブ値・定数確定結果を記載）

---

## テスト実施記録

| 段階 | 実施日 | 結果 | 備考 |
| :--- | :--- | :--- | :--- |
| T4-01〜T4-03 | | | |
| Exp-0 / Exp-1 | | | |
| Exp-2 / Exp-3 | | | |
| Exp-4 / Exp-5 | | | |
