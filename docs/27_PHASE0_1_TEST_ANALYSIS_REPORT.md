# 27. Phase 0 / Phase 1 テスト解析報告書（No.26 実機検証結果）

> **作成日**: 2026-12-08
> **対象計画**: [26_PHASE0_1_IMPLEMENTATION_AND_TEST_PLAN.md](26_PHASE0_1_IMPLEMENTATION_AND_TEST_PLAN.md) / [25_ROADMAP.md](25_ROADMAP.md)
> **関連仕様**: [21_UNDOCUMENTED_API_AUDIT_PLAN.md](21_UNDOCUMENTED_API_AUDIT_PLAN.md) / [22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) / [23_AUDIENCE_STAGGERED_START_DESIGN.md](23_AUDIENCE_STAGGERED_START_DESIGN.md)

---

## 1. エグゼクティブサマリー ＆ Phase 2 移行ゲート判定

2026-12-08 に実施した Phase 0（最小計測）・Phase 1（No.23 観客順次開始 ＋ No.22 RTT 影モード）・並行枠 No.21（段階 D 相乗りプローブ）の実機テスト（計 4 本の VRChat ログ ＋ 60fps 録画 3 本・計 58 サイクル＋途中参加テスト 2 回）を解析した。

- **総合判定**: **条件付き GO（Phase 2 適用切替へ移行可）**
- **主要成果**:
  1. **No.23 `+105.1ms` クランプバグ完全解消**: High-Ping `eu`（`RTT=276ms`, `oLocalMs=-160ms`）において、旧方式で常時発火していた動画先行バグが **0 / 31 サイクル** で非再現（HUD 実測 `SeekErr = -16.7ms`、`VerifySeek` 誤発火 `0 / 8` セッション）。
  2. **Phase 0 設計値確定**: `Stats.RoundTripTime` の内部更新周期は **中央値約 1.0 秒（936〜1,266ms）**、入室直後 `Elapsed=0.00s` から有効値取得可、`ResumeLagMs` は `39.1〜54.7ms` と安定。
  3. **No.22 RTT 方式の優位性実証（58 サイクル反実仮想）**: 現行（`260ms + 三角測量`）の `MAE 97.7ms / Bias -93.1ms` に対し、RTT 方式（`Base 180ms + RTT/2`）は **`MAE 46.8ms（-52%） / Bias +11.4ms / P50 +2.3ms`** へ改善。
  4. **No.21 段階 D 重要発見**: `Stats.GroupDelay` が RTT を除いた VRChat 側補間バッファ（`jp/eu` とも `P50 205〜214ms`）を直接分離し、`UpdateInterval`（70ms）/ `ReceiveInterval`（100〜113ms）と合わせて **Phase 3（No.24 群衆補正）の交絡分離に直接使える** ことを確認。
- **次フェーズ（No.28）への持ち越し課題**:
  - テスト 3 では「上演中の演者エリア途中参加」で `ZeroPlaybackPing: PASS` を確認したが、**上演中の VRChat インスタンス途中参加（`OnPlayerJoined` → `Mode=SeekJoin`）** は未発生（4 人目の入室が Session 4 と Session 5 の合間 `19:43:20` に発生したため）。Phase 2 テスト（[28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md](28_PHASE2_IMPLEMENTATION_AND_TEST_PLAN.md)）の必須項目として引き継ぐ。

---

## 2. 実施データ一覧（動画・ログ対応表）

撮影順・ログ記録順に基づき、以下の通り対応付けを確定した（※テスト 1 の動画ファイル名は `19-41-34.mkv`、テスト 2 が `19-47-44.mkv`）。

| テスト | リージョン | 動画ファイル (`Temp\Test Video\`) | 対応 VRChat ログ (`output_log_*.txt`) | 該当セッション・人数 |
| :--- | :---: | :--- | :--- | :--- |
| **テスト 0** | `jp` | なし | `output_log_2026-12-08_15-49-56.txt` | Session 1 (`Perf`, 1P) / Session 2 (`Aud`, 1P) |
| **予備計測** | `jp` | なし | `output_log_2026-12-08_16-18-25.txt` | Session 1 (`Aud`, 2P, `19:08〜19:26`) |
| **テスト 1** | `jp` | `2026-12-08 19-41-34.mkv` (56.73s, 60fps) | `output_log_2026-12-08_19-38-17.txt` | Session 3 (`Aud`, 3P, `19:41:49〜19:42:20`) |
| **テスト 3 (Take 1)** | `jp` | `2026-12-08 19-42-33.mkv` (0:00〜1:16) | `output_log_2026-12-08_19-38-17.txt` | Session 4 (`Aud→Perf`, 3P, `19:42:48〜19:43:19`) |
| **テスト 3 (Take 2)** | `jp` | `2026-12-08 19-42-33.mkv` (1:16〜2:03) | `output_log_2026-12-08_19-38-17.txt` | Session 5 (`Aud`, 4P, `19:43:59〜19:44:29`) |
| **テスト 2** | `eu` | `2026-12-08 19-47-44.mkv` (42.82s, 60fps) | `output_log_2026-12-08_19-45-31.txt` | Session 1 (`Aud`, 4P, `19:47:50〜19:48:21`) |

---

## 3. Phase 0 実測結果（RTT 更新周期・ウォームアップ・Resume ラグ）

| ログ（環境） | `Ev=RttChange` 更新間隔 P50 (P10〜P90) | `Ev=Warmup` 初回 (`0.00s`) | `ConvergeSec` | `ResumeLagMs` |
| :--- | :---: | :---: | :---: | :---: |
| `15-49-56` (`jp` 1P) | `1017.0 ms` (`905.6〜2017.0`) | `20 ms` (Valid=1) | `0.40 s` | `54.7 ms` |
| `16-18-25` (`jp` 2P) | `1032.5 ms` (`950.0〜2050.4`) | `19 ms` (Valid=1) | `0.27 s` | `48.8 ms` |
| `19-38-17` (`jp` 3〜4P) | `936.5 ms` (`51.7〜1085.5`) | `19 ms` (Valid=1) | `0.56 s` | `40.7〜42.2 ms` (N=4, P50 `41.0 ms`) |
| `19-45-31` (`eu` 4P) | `1266.0 ms` (`301.8〜2060.7`) | `278 ms` (Valid=1) | `0.58 s` | `39.1 ms` |

- **Phase 2 サンプリング設計の確定**:
  1. `Stats.RoundTripTime` の実効更新周期は **約 1.0 秒** であるため、Phase 2 本番実装のサンプリング間隔は **`1.0 秒`**（`N=5` 中央値）に確定する（0.2 秒サンプリングでは同一値重複になるため不採用）。
  2. 入室直後 `Elapsed=0.00s` から有効値が取得でき、`IsNetworkSettled` も `0.03〜0.04s` で `True` になるため、**`IsNetworkSettled == true` かつ有効サンプル 1 件以上で即時暫定有効化** し、以降 1.0 秒ごとに `N=5` 中央値へ収束させる。
  3. `ResumeLagMs` は全条件で `39.1〜54.7 ms` と安定しており、`VerifySeek` 閾値（`100ms`）を十分下回るため、事前補償は不要（No.23 二重計上禁止原則を維持）。

---

## 4. Phase 1 No.23 検証結果（観客順次開始・非対称検証シーク・途中参加）

### 4.1 開始モード・検証シーク・クランプバグ解消
| テスト | `oRepMs` / `oLocalMs` | `WaitMs` | `[SSS-VerifySeek]` `DiffMs` / `DidSeek` | HUD フラッシュ (`VideoT - TargetT`, 60fps) |
| :--- | :---: | :---: | :---: | :---: |
| **テスト 1 (`jp` 3P)** | `+274 ms` / `-21 ms` | `292 ms` | `-29.2 ms` / `False` | `Med -16.7 ms` (`-33.3〜0.0 ms`, N=31) |
| **テスト 3 Take 1 (`jp` 3P)** | `+279 ms` / `-27 ms` | `303 ms` | `-14.5 ms` / `False` | `Med -16.7 ms` (`-50.0〜0.0 ms`, N=30) |
| **テスト 3 Take 2 (`jp` 4P)** | `+281 ms` / `-28 ms` | `306 ms` | `-17.9 ms` / `False` | `Med -16.7 ms` (`-33.3〜0.0 ms`, N=31) |
| **テスト 2 (`eu` 4P)** | **`+415 ms` / `-160 ms`** | **`572 ms`** | **`-17.4 ms` / `False`** | **`Med -16.7 ms` (`-33.3〜0.0 ms`, N=31)** |

- **`+105.1ms` クランプバグ解消**: `eu` 4P（`oLocalMs=-160ms`）において、`StaggeredWait` が `572ms` 正常待機し、動画先行（`VideoT - TargetT > 0`）は **0 / 31 サイクル**。`VideoDecodeLag` も `Med 0.0ms`（`0.0〜+16.7ms`）で完全に正常。
- **検証シーク誤発火ゼロ**: 全 8 セッション中 `DidSeek=True` は **0 / 8（0%）**。

### 4.2 テスト 3（途中参加）の切り分け
- **確認できたこと**: Session 4（撮影者が上演中に演者エリアへ入室）および Session 5（別プレイヤーが演者エリアへ入室、`Perf=1→2`）の双方で `ZeroPlaybackPing: PASS (rpcCount=0)` を確認。
- **未検証（Phase 2 へ持ち越し）**: 4 人目（`狼白糖_りあにゃりす`）のインスタンス入室時刻が `19:43:20`（Session 4 終了 `19:43:19` の 1 秒後、Session 5 開始前）であったため、**上演中の `OnPlayerJoined` → `Mode=SeekJoin` 合流** は本回では未発生。Phase 2（No.28）で途中参加者本人のログと合わせて必ず回収する。

---

## 5. Phase 1 No.22 影モード評価 ＆ 60fps 動画フレーム反実仮想

### 5.1 影モードログ検証
- **上演中負荷ゼロ**: 全 4 ログで上演中の `[SSS-RttShadow]` 出力は **0 件**。
- **異常値ガード**: 全 4 ログで `Ev=GuardTriggered` は **0 件**（誤発動ゼロ）。
- **`Delta(Legacy - RTT/2)`**: `jp` 2P `+10.5ms`、`jp` 3〜4P `+8.5〜+19.5ms`（`P50 +13.5ms`）、`eu` 4P `+22.0ms`。No.20 で確認した三角測量の構造的バイアス（`+8〜+16ms/人`）と一致。

### 5.2 60fps 動画フレーム解析（Test 1 `jp` 29 サイクル ＋ Test 2 `eu` 29 サイクル、計 58 サイクル）
動画上の画面フラッシュ（`ScreenFlash`）と演者アバターの水平ステップ移動（`Onset` / `Mid50`）を 60fps（16.67ms 刻み）で計測し、現行方式の実測値と No.22 RTT 方式（`Base = 180 / 190 / 200 / 210ms`）の反実仮想値を算出した（正＝アバター遅れ、負＝アバター早ズレ）。

| 方式・条件（Onset 基準） | Bias (平均) | P50 (中央値) | 早ズレ P95 (`P05`) | 遅れ P95 | MAE | 早ズレ率 (`<0`) | `>80ms` 件数 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **現行実測 (`jp`, `260+三角測量`)** | `-81.6 ms` | `-83.3 ms` | `-133.3 ms` | `-16.7 ms` | `85.1 ms` | `96.6%` | `19 / 29` |
| **現行実測 (`eu`, `260+三角測量`)** | `-104.6 ms` | `-116.7 ms` | `-200.0 ms` | `+20.0 ms` | `110.4 ms` | `86.2%` | `19 / 29` |
| **現行実測 (Combined N=58)** | **`-93.1 ms`** | **`-100.0 ms`** | `-200.0 ms` | `+5.0 ms` | **`97.7 ms`** | `91.4%` | `38 / 58` |
| **RTT `Base=180` (`jp`, N=29)** | `+8.4 ms` | `+6.7 ms` | `-43.3 ms` | `+73.3 ms` | `31.8 ms` | `48.3%` | `1 / 29` |
| **RTT `Base=180` (`eu`, N=29)** | `+14.4 ms` | `+2.3 ms` | `-81.0 ms` | `+139.0 ms` | `61.7 ms` | `44.8%` | `11 / 29` |
| **RTT `Base=180` (Combined N=58)** | **`+11.4 ms`** | **`+2.3 ms`** | `-81.0 ms` | `+122.1 ms` | **`46.8 ms`** | **`46.6%`** | **`12 / 58`** |
| RTT `Base=190` (Combined N=58) | `+1.4 ms` | `-7.7 ms` | `-91.0 ms` | `+112.1 ms` | `47.5 ms` | `60.3%` | `12 / 58` |
| RTT `Base=200` (Combined N=58) | `-8.6 ms` | `-17.7 ms` | `-101.0 ms` | `+102.1 ms` | `49.6 ms` | `63.8%` | `12 / 58` |
| RTT `Base=210` (Combined N=58) | `-18.6 ms` | `-27.7 ms` | `-111.0 ms` | `+92.1 ms` | `53.3 ms` | `70.7%` | `10 / 58` |

- **結論**: `Base = 180ms` が唯一 `jp`（`+8.4ms`）・`eu`（`+14.4ms`）・統合（`+11.4ms`）の全てで No.22 §8.1 目標バイアス `0〜+20ms` に収まり、MAE も現行比 **-52%（97.7ms → 46.8ms）** へ改善する。なお `eu` の MAE `61.7ms` は `eu` 自体の IK 受信ジッター（`IQR 116.7ms` vs `jp 33.3ms`）に起因する物理ノイズフロアである。

---

## 6. 並行枠 No.21 段階 D 相乗りプローブ実機裏取り結果

全 4 ログで計 **1,098 サンプル** の `Ev=ApiProbe` を回収した（1P ログ `15-49-56` はターゲット不在のため `GroupDelay`/`FinalDelay`/`ReceiveInterval`/`UpdateInterval` は `N=0`）。

| API (`Ev=ApiProbe`) | `jp` 2P 待機 (`16-18-25`, N=464) | `jp` 3〜4P (`19-38-17`, N=107) | `eu` 4P (`19-45-31`, N=167) | Phase 2 / Phase 3 採否判断 |
| :--- | :---: | :---: | :---: | :--- |
| `Networking.IsNetworkSettled` | `0.0s` で `True` | `0.0s` で `True` | `0.0s` で `True` | **Phase 2 採用**: ウォームアップ完了ガード補助 |
| `Networking.IsClogged` | `0 / 686` | `0 / 107` | `0 / 167` | **Phase 2 採用**: 異常診断ログ（誤検知ゼロ） |
| `Stats.HitchesPerNetworkTick` | `P50 0.0` (`Max 0.2`) | `P50 0.0` (`Max 0.4`) | **`P50 0.1` (`P90 0.7`, `Max 1.1`)** | **Phase 2 監視**: 高遅延ジッターに反応 |
| `Stats.ThroughputPercentage` | `P50 0.1%` | `P50 0.3%` | `P50 0.2%` | **Phase 3 監視**: 大人数帯域飽和指標候補 |
| `Stats.GroupDelay` | `P50 331.5 ms` | **`P50 205.0 ms`** | **`P50 214.0 ms`** | **Phase 3 最有力**: RTT を含まない純粋補間遅延を直接分離 |
| `Stats.FinalDelay` | `P50 337.0 ms` | `P50 223.0 ms` | `P50 427.0 ms` | `GroupDelay - FinalDelay` = `eu` で `-201.0ms`（ほぼ `-RTT` 分） |
| `Stats.ReceiveInterval` | `P50 249.0 ms` | `P50 113.0 ms` | `P50 100.0 ms` | **Phase 3 最有力**: IK 受信間引きの直接観測指標 |
| `Stats.UpdateInterval` | `P50 200.0 ms` | `P50 70.0 ms` | `P50 70.0 ms` | **Phase 3 最有力**: サーバー送信周期の直接観測指標 |

---

## 7. V26 手動テストチェックリスト最終判定

| ID | 項目 | 判定 | 根拠・備考 |
| :--- | :--- | :---: | :--- |
| `T26-01` | Roslyn コンパイル・静的チェック | **PASS** | `verify_unity_compile.ps1` 14/14 PASS |
| `T26-02` | Unity Editor 自動テスト | **PASS** | `AutomatedVerificationTests` 全件 PASS |
| `T26-03` | No.21 API ダンプ検算 | **PASS** | `SSS_ApiSurfaceDump_sdk-3.10.5.md` 出力確認 |
| `T26-12` | Python ログ解析ツール動作チェック | **PASS** | `--self-test` 8/8 PASS・最新ログ自動検出確認 |
| `T26-04` | RTT 実効更新間隔・ウォームアップ | **PASS** | `P50 ≈ 1.0s`、`0.00s` から有効値取得 |
| `T26-05` | No.22 影モード ペア比較・ゼロ負荷 | **PASS** | 上演中ログ 0 件、`Delta +8.5〜+22.0ms` |
| `T26-06` | 異常値ガード非誤発動 | **PASS** | 全 4 ログで `Ev=GuardTriggered = 0` |
| `T26-07` | 演者ノータイム・観客順次開始 (`jp`) | **PASS** | `WaitMs=292〜306ms`、シーク遅延なし |
| `T26-08` | 負オフセット・クランプバグ解消 (`eu`) | **PASS** | `oLocalMs=-160ms` で動画先行 0/31 サイクル |
| `T26-09` | 非対称検証シーク（過剰発火なし） | **PASS** | 全 8 セッションで誤発火 `0 / 8` |
| `T26-10` | 途中参加 1-RPC 漏洩修正 | **PASS (条件付)** | 演者エリア途中参加は `rpcCount=0` PASS。インスタンス途中参加は No.28 で再確認 |
| `T26-11` | No.21 段階 D 相乗りプローブ裏取り | **PASS** | 7 API 全実測完了、`GroupDelay` 等を Phase 3 へ引き継ぎ |

---

## 8. Phase 2 へ引き継ぐ設計確定値

1. **サンプリング間隔**: `1.0 秒`（`N=5` 中央値、`IsNetworkSettled` 後 1 サンプルで即時暫定有効化）。
2. **固定値**: `BaseSystemDelay = 180 ms`（Advanced 退避）、`PerformerHumanOffsetMs = 0 ms`（通常調整用）、固定フォールバック **`+200 ms / 0 ms`**。
3. **異常値ガード**: レンジ外（`<= 0` または `> 5000ms`）または前回比跳躍（`> 500ms`）が **3 回連続** で固定フォールバックへ退避。
4. **残課題**: Phase 2 テスト（No.28）で **VRChat インスタンス途中参加（`OnPlayerJoined` → `Mode=SeekJoin`）** と **中規模（6〜8P）・擬似描画負荷（45fps）** を回収し、M1 完了・旧方式完全削除へ進む。
