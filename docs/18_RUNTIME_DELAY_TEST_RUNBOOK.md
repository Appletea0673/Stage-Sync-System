# 18. ランタイム遅延実測・自動ローテーション 厳密手順書（Exp-0〜Exp-4）

> **目的**: 1 回の VRChat 入室（再ビルドなし）で、`Exp-1 (TargetTime + LegacyMin3)` → `Exp-4A (VideoTime + LegacyMin3)` → `Exp-4B (VideoTime + MethodA)` の 3 条件を自動ローテーションで連続計測・録画し、客観的に解析・報告するための厳密な手順書。

---

## 1. 事前準備（PC / Unity Editor）

### 1.1 テスト動画の生成と配置（初回のみ）
1. All-Intra 60fps テスト動画を生成する：
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\generate_sync_test_video.ps1
   ```
2. 生成された `Temp\sss_sync_test_60fps_allintra.mp4` を **再エンコードされない直リンク HTTPS サーバー**（GitHub Pages 等）へ配置する（YouTube 不可）。

### 1.2 HUD 再生成の要否と Unity セットアップ手順
- **HUD 再生成は必要か？**:
  - **はい（今回の更新で必要）**。`SSSDelayDebugMonitor` に **Manual 同期**・**`VRCUiShape` + `GraphicRaycaster`**・**下部 3 ボタン（`Auto: ON/OFF`・`Next Case`・`Reset (1/3)`）**・**右上 2 色フラッシュ（`SyncFlashBox` + `VideoFlashBox`）** を追加したため、古い HUD がシーンに残っている場合は一度削除して再生成すること。
- **再生成・セットアップ手順**:
  1. 既に古い HUD がある場合は `Tools > Stage Sync System > Test > Remove Delay Measurement HUD` を実行。
  2. `Tools > Stage Sync System > Test > Setup Delay Measurement HUD` を実行。
  3. `Tools > Stage Sync System > Test > Setup Mechanical Sync Trigger` を実行。
  4. `Tools > Stage Sync System > Test > Setup Runtime Verification Suite` を実行。
  5. Hierarchy の `[Test] Sync Calibration Direction` を選択し、`VideoURL` に 1.1 の直リンク HTTPS URL を入力。
  6. `Tools > Stage Sync System > Setup > Rebind UI References (No Layout Changes)` を実行。
  7. `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、`0 Failed` を確認。

---

## 2. 自動ローテーション仕様（誤読防止）

`[Debug] SSS Delay Monitor` は `StageEnd`（2 秒以上のテスト演出再生完了後）ごとに自動で次のケースへ進み、全プレイヤーへ同期する：

| Case | HUD 表示名 | `_timeSourceMode` | `_delayEstimatorMode` | 計測対象 |
| :--- | :--- | :--- | :--- | :--- |
| **1/3** | `Exp1_TargetT_Min3` | `0 (TargetTime)` | `0 (LegacyMin3)` | `SeekErr = 0` での純粋な `L_true` & `SimulationTime` 相関 |
| **2/3** | `Exp4A_VideoT_Min3` | `1 (VideoTime)` | `0 (LegacyMin3)` | 現行 Min3 の体感 E2E 誤差 |
| **3/3** | `Exp4B_VideoT_MethodA` | `1 (VideoTime)` | `1 (MethodA)` | 方式 A（Med9 + 信頼度）の体感 E2E 誤差 |

- **手動ボタン（HUD 下部、Idle 時のみ操作可）**:
  - `Auto: ON/OFF`: 自動ローテーションの一時停止／再開。
  - `Next Case`: 次のケースへ手動送り。
  - `Reset (1/3)`: Case 1/3（Run #1）へリセット。

### 2.1 計測バリアント詳細ガイド（Case 1〜3・基準時刻・推定器の違い）

| 項目 | Case 1/3 (`Exp1_TargetT_Min3`) | Case 2/3 (`Exp4A_VideoT_Min3`) | Case 3/3 (`Exp4B_VideoT_MethodA`) |
| :--- | :--- | :--- | :--- |
| **何を測るか** | **純粋なアバター遅延 `L_true`** と **`SimulationTime` の相関**（システム定数確定用） | **現行方式の体感 E2E 誤差**（`SeekErr` 込み） | **新方式 A の体感 E2E 誤差**（`SeekErr` 込み） |
| **演者トリガー基準** | **`TargetTime`**（`ServerTime + Offset`）<br>→ 演者側の `SeekErr` を **0ms** に固定 | **`VideoTime`**（動画プレイヤー `GetTime()`）<br>→ 実際の映像再生時刻に連動 | **`VideoTime`**（動画プレイヤー `GetTime()`）<br>→ 実際の映像再生時刻に連動 |
| **HUD で見る基準箱** | **水色箱 (`SyncFlashBox`)** と **アバター初動** | **動画白フラッシュ**（または黄箱）と **アバター初動** | **動画白フラッシュ**（または黄箱）と **アバター初動** |
| **遅延推定器** | **Legacy Min3**（直近 3 サンプル最小値） | **Legacy Min3**（直近 3 サンプル最小値） | **Method A**（`N=9` 中央値・異常値除外・60s 鮮度・IQR 信頼度） |
| **比較すべき相手** | 復元した `L_true` vs HUD の `Est_L (SimTime)` | Case 3/3（`Exp4B`）との **E2E MAE / P95 / >80ms 件数** | Case 2/3（`Exp4A`）との **E2E MAE / P95 / >80ms 件数** |

### 2.2 推奨編成・人数・プレイヤー条件（実験条件仕様）

1. **High-Ping 条件（高 Ping プレイヤー招待の扱い）**
   - **問題ありません（実環境に近く有効）**。ただし、高 Ping プレイヤーは **「演者」または「録画担当の観客」のどちらかに割り当てる** こと（3 人目の待機観客にするだけでは、録画ペアの `d_演者 + d_観客` が増えないため）。
   - **回線速度（帯域）と Ping（遅延）の違い**: テスト動画は約 240kbps と軽量なため低帯域でも再生可能ですが、バッファリング停止が起きると測定が中断します。欲しいのは「帯域不足」ではなく **RTT が Low-Ping 条件より +100ms 以上高い状態** です。
   - **Case 1 と Case 2/3 での意味の違い**:
     - **Case 1**: `SeekErr=0` のため、高 Ping 時に **`D_IK補間` がどう増えるか** と **`SimulationTime` がそれを追えるか** を純粋に確認できる。
     - **Case 2/3**: 高 Ping・高ジッター環境で **Min3（ジッター下限に張り付いて過小評価しやすい）と Method A（中央値）の E2E 誤差の差** が最も顕著に現れる。
2. **動画プレイヤー（YamaPlayer vs iwaSync）**
   - **Exp-0 / Exp-1 / Exp-4 の定数確定・推定器採択は YamaPlayer のみで十分** です（Case 1 の `TargetTime` 真値測定は動画プレイヤー非依存であり、推定器ロジックも両プレイヤー共通のため）。
   - 定数確定後、リリース前に **iwaSync3 で 1 回だけスモーク確認**（`SeekErr` と `offsetTime` 反映の健全性確認）を行えば完了です。
3. **参加人数と演者役の最適人数**
   - **インスタンス総人数**: **3 人以上必須（最適：3〜4 人）**。2 人では 3 ビーコン三角測量が動かず 2 人折半モードになるため。
   - **演者役の人数**:
     - **Exp-0 / Exp-1（真値・`D_IK` 確定）**: **1 人（厳守）**。複数演者だと `L(i→a)` のばらつきと `SimulationTime` 対象演者の曖昧さが混入するため。
     - **Exp-3 / Exp-4（A/B 比較）**: **基本 1 人**（複数演者の揃い具合も確認したい場合は **2 人、最大 3 人まで**）。
   - **最小最適編成（3 人）**: **演者 1 人 ＋ 録画観客 1 人 ＋ ビーコン用観客 1 人**。

---

## 3. VRChat 実機計測手順（Low-Ping / High-Ping）

1. **入室 & 設定**: 演者（1名以上）と観客（録画担当、デスクトップ・60fps 以上維持）で VRChat に入室し、両者とも **`Allow Untrusted URLs` を ON** にする。
2. **画角固定**: 観客は「動画スクリーン」「`[SSS Delay HUD]`（上段 Case 表示・右上 2 色フラッシュ含む）」「演者アバター（単色壁など高コントラスト背景の前）」の 3 点が同一画角に入る位置でカメラを固定する。
3. **OBS 録画開始**: **60fps 固定（CFR）** で録画を開始する。
4. **3 連続再生（各 15 秒以上）**:
   - **Run #1 (`Case [1/3] Exp1_TargetT_Min3`)**: `[Test] Sync Calibration (All-Intra 60fps)` を再生 → 15 秒以上経過後に停止（自動または Stop）。停止後、HUD が `Case [2/3] Exp4A_VideoT_Min3` に切り替わったことを確認。
   - **Run #2 (`Case [2/3] Exp4A_VideoT_Min3`)**: 同様に 15 秒以上再生して停止 → `Case [3/3] Exp4B_VideoT_MethodA` へ自動遷移を確認。
   - **Run #3 (`Case [3/3] Exp4B_VideoT_MethodA`)**: 同様に 15 秒以上再生して停止。
5. **High-Ping 条件（第 2 セット）の実施手順**:
   - **重要**: 自動ローテーションは **`1/3 → 2/3 → 3/3 → 1/3` の 3 ケース循環** であり、**4 回目で自動的に High-Ping 条件へ切り替わるわけではありません**（VRChat の通信遅延自体をシステム側で変えることはできないため）。
   - **第 1 セット（Low-Ping）完了後**、以下のいずれかで High-Ping 条件（目安：Low-Ping より RTT +100ms 以上）を作って **第 2 セット** を実施します：
     - **方法 A（高遅延プレイヤーと交代）**: High-Ping のプレイヤーを **演者**（または録画観客）に配置し、Low-Ping だった演者と交代する。
     - **方法 B（遠隔リージョンへ移動・最も再現性が高い）**: 全員で **USW / EU 等の遠隔リージョン** にインスタンスを立て直して入り直す。
     - **方法 C（帯域遅延エミュレータ）**: 演者または観客 PC で Clumsy 等を使い、+100ms 以上の遅延を付与する。
   - **実施手順**:
     1. High-Ping 環境に切り替えた状態で、`Idle` のまま **5〜10 秒待機** し、HUD の `RTT` / `Est_d` / `SimDelay` が新しい高い値に落ち着くのを確認する。
     2. HUD 最上段が **`Case [1/3] Exp1_TargetT_Min3`** に戻っていることを確認する（別のケースになっていたら HUD 下部の **`Reset (1/3)`** を押す）。
     3. 第 1 セットと同様に OBS 録画を開始し、テスト演出を 3 回連続再生する（※ `Exp-1` の定数確定だけなら **Case 1/3 だけでも可**、3 回回せば High-Ping 下の `Exp-4` A/B 比較データも同時に取得できる）。
6. **第 3 セット：大人数負荷測定 & `BeaconAssignment` 負荷押し付け比較（遅延テスト終了後に実施）**:
   - **目的**: 大人数環境でのロード時間・フレーム負荷（`LoadSec` / `LoadingAvg` / `PlayStartMax` / `SteadyFps`）と、ステージ外プレイヤーへの `BeaconAssignment` 負荷押し付け効果（`AutoBeacon` vs `AssignedSlot0`）をログから定量確認する。
   - **手順**:
     1. **Before (`AutoBeacon`)**: Beacon を未指定（`Reset All`）の状態でテスト演出を 1〜2 回再生する。
     2. **After (`AssignedSlot0`)**: Settings Menu の `Beacon Assignment` で **ステージ外のプレイヤー 1 名を Slot 1 に割り当て**（または 3 スロットすべてにステージ外プレイヤーを割り当て）、テスト演出を 2〜3 回再生する。
     3. 再生終了後、`tools\analyze_delay_logs.ps1` を実行し、`## Beacon Assignment & Crowd Load Verification` テーブルで以下を確認する：
        - **実演者端末**: `BeaconMode=AssignedSlot0` で `BeaconIdx=3`、`SessionRelay=0`、`OffloadPass=True`（`NonBeaconZeroRelayPass=True`）になっていること。
        - **ステージ外 Beacon 端末**: `ForcedSlot0=True`、`ForcedSlot0Pass=True`、`SessionRelay > 0` になっていること。
        - **大人数負荷**: `LoadSec`・`PlayStartMax`・`SteadyFps` に異常な劣化がなく、`ZeroPing=True` であること。

---

## 4. 録画フレーム読み取り & ログ解析

1. **フレーム抽出 & CFR 検査**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\extract_measurement_frames.ps1 -VideoPath "<録画.mp4>" -StartSec 5 -DurationSec 15 -OutDir "Temp\exp1_frames"
   ```
2. **VRChat ログ解析**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\analyze_delay_logs.ps1
   ```
   - `Mid-stage [SSS-Delay] logs: 0` と `ZeroPlaybackPing: PASS`、および Case ごとのイベント数を確認する。
3. **読み取り・算出**: [17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md](17_VIDEO_MEASUREMENT_AND_REPORTING_PROTOCOL.md) の §2・§3・§6 テンプレートに従って `L_true` と `E2E_err` を算出・報告する。

---

## 5. 検証後クリーンアップ & 配布準備

- シーンから計測用オブジェクトを削除する：
  - `Tools > Stage Sync System > Test > Remove Delay Measurement HUD`
  - `Tools > Stage Sync System > Test > Remove Mechanical Sync Trigger`
  - `Tools > Stage Sync System > Test > Remove Runtime Verification Suite`
- エンドユーザー向け `.unitypackage` エクスポート時は `Assets/Appletea's Item/Stage Sync System/Test/` を除外する。

---

## 6. 用語集（専門用語・本システム独自用語）

| 用語 | 分類 | 意味・本テストでの役割 |
| :--- | :--- | :--- |
| **E2E (End-to-End 誤差)** | 計測指標 | **観客が実際に見る「動画の映像」と「演者アバターの動き」のズレ**（`t_avatar - t_screen`）。`SeekErr` 込みの最終的な体感精度（理想 0ms）。 |
| **Legacy Min3** | 推定器 | **現行方式**。有向ペアごとに直近 3 サンプルの**最小値**を取る方式。スパイクに強い反面、ジッター下限に張り付いて遅延を過小評価しやすい。 |
| **Method A (方式 A)** | 推定器 | **改良候補（Ping ベース）**。直近 `N=9` サンプルの**中央値**・異常値除外・60 秒鮮度管理・IQR 信頼度判定でロバスト化した推定器。 |
| **Method B / Method C** | 推定器 | **`SimulationTime` ベース候補**。観客がアバター表示遅延 `L_i` を直接観測して動画オフセットを決める方式（`B`: 演者固定リード、`C`: 演者 `C+d_i` + 観客直接観測）。現状は Shadow 計算のみ。 |
| **Shadow モード** | 運用形態 | 実際のオフセット適用は現行（`Legacy Min3`）のまま、**裏で新方式（`Method A/B/C`）の推定値も同時に計算して HUD とログに出す**比較検証モード。 |
| **TargetTime (`TargetT`)** | 時刻基準 | サーバー時刻と適用オフセットから計算される「本来再生しているべき動画時刻」。動画プレイヤーの `SeekErr` を含まない純粋な基準時刻。 |
| **VideoTime (`VideoT`)** | 時刻基準 | 動画プレイヤー（YamaPlayer / iwaSync）が実際に報告している現在再生時刻（`GetTime()`）。`SeekErr` を含む。 |
| **SeekErr** | 誤差 | `VideoTime - TargetTime`（ms）。動画プレイヤーのシーク精度や内部クロックのズレ。 |
| **L_true** | 真値 | 演者アバターの動きが観客画面に表示されるまでの**純粋な表示遅延**（`D_送信間隔 + d_p + d_a + D_IK + D_表示`）。Case 1 で `ΔOffset + (t_avatar - t_target)` から復元する。 |
| **D_IK** | 物理遅延 | VRChat がリモートアバターを滑らかに補間表示するための IK 補間バッファ遅延。ネットワークの揺らぎ（ジッター）に応じて動的に増減する。 |
| **Est_d / Est_dA / Est_L** | 推定値 | `Est_d`: 現行 Min3 による片道遅延推定、`Est_dA`: 方式 A による片道遅延推定、`Est_L`: `SimulationTime` 差分から得た表示遅延 `L` の中央値。 |
| **MAE / P95 / P99 / IQR** | 統計指標 | `MAE`: 平均絶対誤差（平均的なズレ）、`P95 / P99`: 95%/99% 点（ワースト側のズレ）、`IQR`: 四分位範囲（データのばらつき幅、信頼度判定に使用）。 |
| **All-Intra** | 動画形式 | 全フレームをキーフレーム（独立画像）としてエンコードした動画形式。シーク時のキーフレーム吸着誤差をなくすために使用。 |
| **CFR / VFR / PTS** | 録画・解析 | `CFR`: 固定フレームレート、`VFR`: 可変フレームレート、`PTS`: 各フレームの正確な表示タイムスタンプ（ms）。 |
| **Beacon / BeaconAssignment** | 通信負荷分散 | 遅延計測 Ping の送受信と中継を全クライアントではなく**代表 3 名（Beacon）に押し付ける**仕組み。`BeaconAssignment` は任意のプレイヤー（ステージ外など）へ手動で割り当てる機能。 |
