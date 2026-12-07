# 17. 動画による遅延実測・読み取り・報告プロトコル

> **目的**: VRChat 録画（60fps CFR）から **`SeekErr`（動画プレイヤーのシーク誤差）** と **純粋なアバター遅延 `L(演者→観客)`** を客観的・再現可能に分離して読み取り、実験結果（Exp-0〜Exp-5）を定型フォーマットで報告するための標準手順書。

---

## 1. 物理モデルと誤差の分離

観客側で録画した映像には、以下の遅延・誤差が混在する：

1. **アバター表示遅延 `L(p→a)`**: `D_送信間隔 + d_p + d_a + D_IK補間(p,a) + D_表示(a)`
2. **動画プレイヤーのシーク誤差 `SeekErr`**: `VideoTime - TargetTime`（プレイヤー内部のクロック誤差・数十 ms 発生しうる）
3. **システム適用オフセット差 `ΔOffset`**: `Offset_p - Offset_a`（Operational 時は `BaseSystemDelay + d_p + d_a`）

これを分離するため、本システムでは以下の 2 モードを使い分ける：

| 実験 | `SSSMechanicalSyncTrigger._timeSourceMode` | 基準時刻 | 目的 |
| :--- | :--- | :--- | :--- |
| **Exp-1（真値測定）** | **`0 = TargetTime`（デフォルト）** | サーバー時刻＋オフセット | 演者側の `SeekErr` を **0ms** にし、観客 HUD の **水色箱（`SyncFlashBox`）** と比較することで **動画プレイヤーの `SeekErr` を完全排除** して `L(p→a)` の真値を測る |
| **Exp-4（E2E 測定）** | **`1 = VideoTime`** | 実際の動画再生時刻（`GetTime()`） | 動画の映像フラッシュ（または黄箱 `VideoFlashBox`）とアバター動作を比較し、`SeekErr` 込みの **体感エンドツーエンド誤差** を測る |

---

## 2. 4 点イベント定義と客観的初動判定ルール

### 2.1 録画画面上で読み取る 4 つの基準イベント（各 1.0 秒境界）

1. **`t_target`（HUD 水色箱 `SyncFlashBox`）**: `TargetTime` の 1.0 秒境界で水色に点灯した最初のフレームの PTS（ms）。
2. **`t_vtime`（HUD 黄箱 `VideoFlashBox`）**: `VideoTime` の 1.0 秒境界で黄色に点灯した最初のフレームの PTS（ms）。
3. **`t_screen`（動画スクリーン白フラッシュ）**: テスト動画の全面白フラッシュがスクリーンに描画された最初のフレームの PTS（ms）。
4. **`t_avatar`（演者アバター初動）**: 演者アバターがステップ／ジャンプを開始した最初のフレームの PTS（ms）。

### 2.2 読み取りの客観性ルール（測定者バイアス排除）

- **カメラ固定**: 観客側はデスクトップモードでカメラを完全に固定し、同一画角内に「動画スクリーン」「`[SSS Delay HUD]`（右上 2 色フラッシュ含む）」「演者アバター」の 3 点を収める。
- **高コントラスト背景**: 演者アバターの背後は単色壁など、1〜2px の移動が明確に判別できる背景にする。
- **初動フレームの定義**: 静止状態の直前フレームと比較し、演者アバターの輪郭が **2px 以上明確に変位した最初のフレーム** を `t_avatar` とする。
- **ウォームアップ除外**: 再生開始直後の **先頭 2.0 秒（2 サイクル）は除外** し、定常状態に入った **連続 10 サイクル以上** を読み取って **中央値・IQR・Min/Max** を算出する。

---

## 3. 符号規約と真値復元式

- **符号規約**: **`+ms` = 基準より遅れ（After）、`-ms` = 基準より先行（Before）**。
- **Exp-1（`_timeSourceMode = 0`）での真値 `L_true` の復元**:
  - 観客画面での観測値：`Δt_obs = t_avatar - t_target`（ms）
  - システムが既に適用している相対オフセット：`ΔOffset = Offset_p - Offset_a`（HUD / `[SSS-Delay]` ログから取得）
  - したがって、アバター表示遅延の真値 `L_true` は次式で復元される：
    ```
    L_true (p→a) = ΔOffset + Δt_obs
    ```
  - **検算例**: `Offset_p = +300ms`, `Offset_a = -40ms`（`ΔOffset = 340ms`）のとき、`t_avatar` が `t_target` より 1 フレーム（`+16.7ms`）遅れて見えた場合、`L_true = 340 + 16.7 = 356.7 ms` となる。
- **動画側 `SeekErr` の独立確認**:
  - `SeekErr_visual = t_screen - t_target`（HUD の `SeekErr` 表示と一致することを確認）。
  - Exp-1 では `t_target` 基準で発火しているため、`SeekErr_visual` が ±50ms 揺れていても `L_true` の算出には一切影響しない。
- **Exp-4（`_timeSourceMode = 1`）での体感 E2E 誤差**:
  - `E2E_err = t_avatar - t_screen`（理想値 `0 ms`、許容基準 P95 ≤ ±45〜50ms、`|E2E_err| > 80ms` が 0 件）。

---

## 4. 録画仕様・品質検証手順

1. **OBS 録画設定**: **60fps 固定（CFR）**・解像度 1080p 以上・ドロップフレーム 0 を目標とする（観客クライアント FPS ≥ 60）。
2. **フレーム抽出 & CFR 検査**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\extract_measurement_frames.ps1 -VideoPath "<録画ファイル.mp4>" -StartSec 5 -DurationSec 15 -OutDir "Temp\exp1_frames"
   ```
   - `frames_pts.csv` を参照し、フレーム番号ではなく **`pts_ms` 列の差分** で `t_avatar - t_target` を計算する（万一 1 フレームドロップしても PTS 差分で正確に補正される）。
3. **VRChat ログ解析**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\analyze_delay_logs.ps1
   ```
   - `Mid-stage [SSS-Delay] logs: 0` および `ZeroPlaybackPing: PASS` を確認し、`SimDelay` / `FinalDelay` / `Rtt` / `RttVar` / `Est_d` / `Est_dA` / `Est_L` / `SeekErr` を記録する。

---

## 5. Exp-1 定数確定 & Exp-4 採択判定基準

- **Exp-1（Low-Ping / High-Ping 2 条件）**:
  - `L_true` と `SimulationTime` 差分（`Est_L`）の差が定数以内かつ安定しているか（方式 B/C の可否判定）。
  - Low-Ping と High-Ping の回帰から `D_IK_fixed`（260ms vs 500ms 問題）を確定する。
- **Exp-4（`DelayEstimatorMode = 0` vs `1` A/B 比較）**:
  - §7.1 採択基準: 固定方式比 MAE 改善、P95 ≤ ±45〜50ms、`>80ms` 誤差 0 件。
  - §7.2 中止条件: 方式 A と現行 min3 の実機 MAE 差が 15ms 未満なら推定器のさらなる高度化を中止。

---

## 6. 標準測定レポートテンプレート

```markdown
# 遅延実測レポート（Exp-<番号> / <実施日>）

## 1. 測定環境・条件
- 条件: Low-Ping / High-Ping（Ping 目安: Perf=__ms, Aud=__ms）
- `SSSMechanicalSyncTrigger._timeSourceMode`: 0 (TargetTime) / 1 (VideoTime)
- `SSSCore._delayEstimatorMode`: 0 (LegacyMin3) / 1 (MethodA)
- 録画品質 (`extract_measurement_frames.ps1`): 60fps CFR / ドロップフレーム __ 件

## 2. ログ指標 (`analyze_delay_logs.ps1`)
- `Mid-stage [SSS-Delay] logs`: __ 件（0 であること）
- `ZeroPlaybackPing`: PASS / FAIL
- `Offset_p`: __ ms | `Offset_a`: __ ms | `ΔOffset`: __ ms
- `Est_d (Min3)`: __ ms | `Est_dA (Med9)`: __ ms | `Est_L (SimTime)`: __ ms
- `FinalDelay`: __ ms | `Rtt`: __ ms | `RttVar`: __
- `SeekErr` (HUD/Log): Med __ ms (Min __ / Max __)

## 3. フレーム読み取り結果（10 サイクル、先頭 2 秒除外）
| Cycle | `t_target` (pts_ms) | `t_screen` (pts_ms) | `t_avatar` (pts_ms) | `Δt_obs = t_avatar - t_target` | `L_true = ΔOffset + Δt_obs` | `E2E = t_avatar - t_screen` |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | | | | | | |

- **`L_true` 集計**: Median = __ ms | IQR = __ ms | Min/Max = __ / __ ms
- **`E2E` 集計**: Median = __ ms | P95 = __ ms | `>80ms` 件数 = __ 件

## 4. 判定・所見
- `SimulationTime` (`Est_L`) と `L_true` の差: __ ms（相関あり / なし）
- 次アクション:
```
