# 19. 多数演者（10人以上）同時同期テスト 設計書

> **目的**: 演者が 10 人以上同時にステージへ登壇する群舞・大人数ライブにおいて、**演者間の到達時刻ばらつき（揃い具合）**・**VRChat 帯域制御による `D_IK` 膨張**・**負荷押し付け（`BeaconAssignment`）の有効性**・**異常系耐性** を定量的に検証する。
> **前提**: 本設計書は、演者 1 名による基準定数確定（[18_RUNTIME_DELAY_TEST_RUNBOOK.md](18_RUNTIME_DELAY_TEST_RUNBOOK.md)）の **次の段階** として実施する。

---

## 1. なぜ 10 人以上演者テストが重要か（1 人テストで見抜けない 5 つのリスク）

1. **演者間の到達時刻ばらつき (`Spread_perf`)**: 演者 1 名では「演者同士が揃っているか」を一切測れない。10 人いれば各自の `d_i`（片道遅延）と `D_IK` の差がそのまま群舞のズレとして可視化される。
2. **VRChat 帯域制御による `D_IK` 膨張**: 10 体以上のアバターが同時に動くと、VRChat の送信間隔量子化や受信側 IK 補間バッファが 1 人時より大きくなる可能性がある。
3. **演者多数のロード完了・エラー耐性**: 演者全員の `NetNotifyPlayerLoadStatus` 集約や、1 名失敗時の待機・`ForceStart` 挙動は複数演者でしか実戦検証できない。
4. **`BeaconAssignment` の負荷押し付け効果**: 演者 10 名全員を自動 Beacon から除外し、ステージ外の指定プレイヤーへ中継負荷を押し付けられるかは、演者が多いほど重要になる。
5. **大人数同時発火ヒッチ**: 10 名同時ステップ／ダンス開始時のメインスレッド負荷（`PlayStart0.5sMax` / `SteadyMax`）を確認する必要がある。

---

## 2. 評価指標と物理モデル

| 指標 | 定義 | 意味 |
| :--- | :--- | :--- |
| **`Spread_perf`（群舞の揃い幅）** | `t_last - t_first`（ms） | 同じ 1.0 秒境界に対し、10 人のうち**最も早く動いた演者**と**最も遅く動いた演者**の差。理想は `<= 33ms`（2 フレーム以内）。 |
| **`E2E_group`（群舞全体のズレ）** | `t_med - t_screen`（ms） | 10 人の**中央値**と動画フラッシュの差。許容基準 `P95 <= ±50ms`。 |
| **`ΔD_IK_crowd`（大人数による膨張）** | `L_true(10P) - L_true(1P)`（ms） | 1 人時と比べた表示遅延の増加分。 |
| **`NonBeaconZeroRelayPass`** | `SessionRelay == 0`（全演者） | ステージ外 Beacon 指定時、演者全員の中継送信が `0` であること。 |
| **`ZeroPlaybackPing`** | `PlaybackLatencyRpcCount == 0` | 上演中の Ping/Record RPC が `0` であること。 |
| **ヒッチ指標 (`PlayStart0.5sMax`)** | `SSSRuntimeVerificationSuite` | 再生開始直後のフレーム時間スパイク（目標 `< 33.3ms`）。 |

---

## 3. テストシナリオ設計（MP-1〜MP-5）

### MP-1：10 人一斉機械トリガー（均一環境・`D_IK` 膨張と `Spread_perf` 測定）
- **編成**: 演者 10 名以上 ＋ 録画観客 1 名（計 11 名以上）。
- **手順**: `SSSMechanicalSyncTrigger`（`_timeSourceMode = 0` → `1`）で `[Test] Sync Calibration` を再生し、全員一斉に 1.0 秒境界で左右ステップさせる。
- **確認**: 1 人時（Exp-1）と比較し、`ΔD_IK_crowd` と `Spread_perf` を算出する。

### MP-2：混在 Ping 環境での個別前倒し圧縮効果
- **編成**: 演者 10 名のうち 2〜3 名を高 Ping（遠隔または +100ms 遅延）、残りを低 Ping とする。
- **手順**: Case 2/3 (`LegacyMin3`) と Case 3/3 (`MethodA`)、および Shadow `MethodB`（演者固定リード）の比較観点で、高 Ping 演者と低 Ping 演者の `Spread_perf` を測定する。
- **期待結果**: 個別 `d_i` 前倒しにより、回線差があっても `Spread_perf` が圧縮されること。

### MP-3：ステージ外 `BeaconAssignment` 負荷押し付け検証
- **編成**: 演者 10 名以上 ＋ ステージ外観客 3 名（うち 1〜3 名を Beacon Slot へ手動割当）。
- **手順**: ステージ外プレイヤーを Slot 0（または全 3 スロット）に割り当てて 3 回再生し、`tools\analyze_delay_logs.ps1` でログを集計する。
- **期待結果**: 演者全員で `PerfExcludedPass=True`・`NonBeaconZeroRelayPass=True`・`SessionRelay=0` となること。

### MP-4：多数演者ロード待機・1 名失敗・途中離脱耐性
- **手順**:
  1. 10 名同時ロード完了後の `LoadedStandby` → 一斉再生開始を確認。
  2. 演者 1 名が動画ロード失敗（または無効 URL）した際に `PerformerWarning` が正しく立ち、`IgnorePerformerError` / `ForceStart` で進行できることを確認。
  3. 上演中に演者 1 名が退出しても残りの演者・観客の再生が維持され、`PostStageRecalc` が終了後に走ることを確認。

### MP-5：実ダンス／手拍子による群舞 E2E 確認
- **手順**: 機械トリガーを OFF にし、通常のダンス／手拍子演出を 10 人以上で再生して主観・録画の両面で一体感を確認する。

---

## 4. 10 人同時録画の撮影レイアウトと効率的な読み取り手法

1. **撮影レイアウト**:
   - 演者 10 名以上は **ステージ上に横一列（間隔 1.2m 程度）** で並び、全員が同じ方向を向く。
   - **軽量アバター（またはフォールバック統一）** を使用し、観客録画クライアントが **60fps 固定（CFR）** を維持できるようにする。
   - 観客カメラは全員の足元〜腰と `[SSS Delay HUD]`・動画スクリーンが 1 画面に収まる位置に固定する。
2. **3 点読み取り法（10 人全員を 1 人ずつ追う手間を削減）**:
   - `tools\extract_measurement_frames.ps1` で PNG 連番と `frames_pts.csv` を抽出する。
   - 各 1.0 秒境界について、全 10 人を個別に計測する代わりに以下 3 点の `pts_ms` のみを記録する：
     - **`t_first`**: 10 人のうち **最初に 2px 以上動いた演者** のフレーム PTS
     - **`t_med`**: 10 人のうち **5〜6 人目（半数）が動き出したフレーム** の PTS
     - **`t_last`**: 10 人のうち **最後に動き出した演者** のフレーム PTS
   - これにより `Spread_perf = t_last - t_first` と `E2E_group = t_med - t_screen` を高速に算出できる。

---

## 5. 現行ツールの制約と拡張ポイント

- **現行制約**: [SSSDelayDebugMonitor.cs](file:///D:/Development/Unity%20Terminal/VirtualReality/2022_3.22f1/Develop/Stage-Sync-System/Assets/Appletea's%20Item/Stage%20Sync%20System/Test/Runtime/SSSDelayDebugMonitor.cs) の `FindProbeTargetPlayer()` は演者リストの **先頭 1 名のみ** の `SimulationTime` / `FinalDelay` を記録する仕様となっている。
- **拡張ポイント（必要時）**: 10 人全員の `SimulationTime` 分布を自動記録したい場合は、`FindProbeTargetPlayer()` を全演者ループに拡張し、`Est_L_min` / `Est_L_med` / `Est_L_max` を HUD と `[SSS-Delay]` ログへ出力する形に拡張できる。

---

## 6. 合格基準と標準測定レポートテンプレート

### 合格基準（10 人以上群舞）
- **`Spread_perf`（中央値）**: `<= 50 ms`（3 フレーム以内）
- **`E2E_group`（P95）**: `<= ±50 ms`
- **`NonBeaconZeroRelayPass` / `ZeroPlaybackPing`**: 全演者 `PASS`
- **`PlayStart0.5sMax` ヒッチ**: `< 50 ms`（致命的なフリーズなし）

### 標準測定レポートテンプレート

```markdown
# 多数演者（10人以上）同期テストレポート（<実施日>）

## 1. 編成・環境
- 総人数: __ 名（演者: __ 名 / 観客: __ 名）
- High-Ping 演者数: __ 名 | 録画品質: 60fps CFR（ドロップ __ 件）

## 2. MP-1 / MP-2：群舞同期精度（10 サイクル）
- `Spread_perf (t_last - t_first)`: Median = __ ms | Max = __ ms
- `E2E_group (t_med - t_screen)`: Median = __ ms | P95 = __ ms
- `ΔD_IK_crowd (vs 1P)`: __ ms

## 3. MP-3 / MP-4：負荷押し付け・異常系
- `BeaconAssignment` 対象: ステージ外 __ 名
- 全演者 `NonBeaconZeroRelayPass`: PASS / FAIL | `ZeroPlaybackPing`: PASS / FAIL
- `PlayStart0.5sMax`: __ ms | `SteadyMax`: __ ms
- MP-4（1 名失敗 / 途中退出）: PASS / FAIL
```
