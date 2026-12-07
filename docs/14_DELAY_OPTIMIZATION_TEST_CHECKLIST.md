# 14. Stage Sync System v3.0 手動テストチェックリスト（V4：遅延計算最適化システム群 Exp-0〜Exp-5）

本チェックリストは、[13_DELAY_OPTIMIZATION_DESIGN.md](13_DELAY_OPTIMIZATION_DESIGN.md) に基づき実装した **遅延最適化システム群（方式A Shadow/A-B・APIプローブ・構造化ログ・録画HUD・シミュレータ v2・テスト動画/ログ解析ツール）** を段階的に検証・採択するための確認用リストです。

※ 実測（Exp-0/1）完了まで本番定数（`BaseSystemDelay=260ms`, `AudienceDelays=370ms`）およびデフォルト `_delayEstimatorMode=0` は変更しません。

---

## 1. 自動コンパイル・単体テスト

- [ ] **T4-01 Roslyn コンパイル・静的チェック全パス (`tools\verify_unity_compile.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` を実行し、全 14 項目が `[PASS]`（終了コード 0）になること。
- [ ] **T4-02 Unity Editor 自動テスト全パス (`AutomatedVerificationTests`)**:
  * Unity メニュー `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、`DelayOpt` 関連テスト（`ComputeServerDeltaMs` ラップアラウンド、`ComputeIQRFromBuffer`、`EvaluateMethodAConfidencePure`、`DelayEstimatorMode == 0`、送信者認証、辞書クリーンアップ、Monitor/Simulator 契約）を含む全件がパスし、`SSSReportWindow` に `0 Failed` で表示されること。
- [ ] **T4-03 オフライン・シミュレータ v2 実行 (`DelaySimulation`)**:
  * Unity メニュー `Tools > Stage Sync System > Test > Run Delay Optimization Simulation` を実行し、4プロファイル×5方式（`FixedFallback` / `CurrentMin3` / `MethodA` / `MethodB` / `MethodC`）の MAE / P95 / P99 / Max / `>80ms` 件数レポートが `SSSReportWindow` に出力されること。

---

## 2. Exp-0：APIプローブ + 最小測定環境（実機録画 1 回）

- [ ] **T4-04 All-Intra 60fps テスト動画の生成・配置**:
  * `powershell -ExecutionPolicy Bypass -File tools\generate_sync_test_video.ps1` を実行し、`Temp\sss_sync_test_60fps_allintra.mp4`（60fps、全フレームキーフレーム、1秒ごと白フラッシュ、12bit バイナリフレームカウンタバー描画）が生成されること。
  * **配置先**: YouTube 等は再エンコードされて長 GOP になるため不可。GitHub Pages 等の再エンコードされない直リンク HTTPS サーバーへ配置し、VRChat 側の `Allow Untrusted URLs` を ON にすること。
- [ ] **T4-05 HUD & Runtime Verification Suite の配置**:
  * Unity メニュー `Tools > Stage Sync System > Test > Setup Delay Measurement HUD` および `Tools > Stage Sync System > Test > Setup Runtime Verification Suite` を実行し、録画画角内に HUD と `SyncFlashBox` が表示されること（`InitializeOnLoad` 自動配置は廃止済み。削除は `Remove Delay Measurement HUD` / `Remove Runtime Verification Suite` を使用）。
- [ ] **T4-06 VRChat 実機 API プローブ確認**:
  * 2人以上で VRChat に入り、`[SSS Delay HUD]` と `output_log_*.txt` の `[SSS-Delay] Ev=Probe` において `SimDelay`（`Networking.SimulationTime` 差分）、`FinalDelay`（`Stats.FinalDelay`）、`Rtt`（`Stats.RoundTripTime`）、`RttVar`（`Stats.RoundTripVariance`）が有効値で記録されること。
  * **上演中負荷ゼロ確認**: `StageStart`〜`StageEnd` 間に `[SSS-Delay]` ログが 0 件、`[SSS-RT-SUMMARY]` の `ZeroPlaybackPing: PASS` であること。

---

## 3. Exp-1：機械的トリガー測定（真値確定・`SimulationTime` 妥当性判定）

- [ ] **T4-07 低 Ping / 高 Ping 2条件での録画フレーム解析**:
  * 詳細な読み取り・`SeekErr` 分離・報告手順は [17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md](17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md) に従うこと。
  * Unity メニュー `Tools > Stage Sync System > Test > Setup Mechanical Sync Trigger` を実行して `[Test] SSS Mechanical Sync Trigger`（デフォルト `_timeSourceMode = 0`：`TargetTime` 基準で演者 `SeekErr = 0ms`）と `[Test] Sync Calibration Direction` を配置し、後者の `VideoURL` にテスト動画の直リンク HTTPS URL を設定後、`Setup > Rebind UI References` を実行すること（終了後は `Test > Remove Mechanical Sync Trigger` で削除可能）。
  * `[Test] Sync Calibration (All-Intra 60fps)` を再生し（他の演出では動作しない）、観客側 60fps CFR で録画後、`tools\extract_measurement_frames.ps1` で `frames_pts.csv` を抽出し、`t_target`（HUD 水色箱）と `t_avatar`（アバター初動）の差から `L_true = ΔOffset + Δt_obs` を算出すること。
  * **判定**: `SimulationTime` 差分（`Est_L`）が `L_true` と相関するか（一致 / 定数差 / 無相関）を記録し、260ms vs 500ms の一次判定を行うこと。

---

## 4. Exp-2 & Exp-3：Shadow モード実機運用 & ログ解析

- [ ] **T4-08 Shadow モードログ解析 (`tools\analyze_delay_logs.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\analyze_delay_logs.ps1` を実行し、`Mid-stage [SSS-Delay] logs: 0`、および `Est_d`（Legacy Min3）と `Est_dA`（Method A Med9）・`ShadowOffsetA/B/C` の分布を比較できること。

---

## 5. Exp-4 & Exp-5：A/B 実機測定・採択判定（§7.1 / §7.2）

- [ ] **T4-09 `_delayEstimatorMode = 1`（Method A）での A/B 実機比較**:
  * `SSSMechanicalSyncTrigger._timeSourceMode = 1`（`VideoTime` 基準）に切り替え、`SSSCore` Inspector の `Delay Estimator Mode` を `0` vs `1` で録画比較し、[17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md](17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md) の標準レポートテンプレートで §7.1 採択基準（固定方式比 MAE 改善、P95 ≤ ±45〜50ms、`>80ms` 誤差 0 件、途中参加 5 秒以内収束）と §7.2 中止条件（Kill Criteria）を判定すること。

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
