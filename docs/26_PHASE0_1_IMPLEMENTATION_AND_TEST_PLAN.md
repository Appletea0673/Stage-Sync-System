# 26. Phase 0 / Phase 1 実装詳細 ＆ 次回テスト手順・計画書

> **作成日**: 2026-12-08
> **対象ロードマップ**: [25_ROADMAP.md](25_ROADMAP.md)（Phase 0 ＋ Phase 1 ＋ 並行枠 No.21）
> **関連仕様**: [21_UNDOCUMENTED_API_AUDIT_PLAN.md](21_UNDOCUMENTED_API_AUDIT_PLAN.md) / [22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) / [23_AUDIENCE_STAGGERED_START_DESIGN.md](23_AUDIENCE_STAGGERED_START_DESIGN.md) / [24_CROWD_CORRECTION_TEST_PLAN.md](24_CROWD_CORRECTION_TEST_PLAN.md)

---

## 1. ロードマップ上の位置づけと今回実装範囲

[25_ROADMAP.md](25_ROADMAP.md) に従い、今回は **Phase 0（最小計測・反実仮想）＋ Phase 1（No.23 実装 ＋ No.22 独立影モード並行）＋ 並行枠 No.21（API 洗い出しツール）** を実装した。

> **重要（Phase 2 への順序厳守）**:
> - 本段階では `SSSCore` の `_networkDelay` 供給源を RTT へ**まだ切り替えない**（旧ビーコン／三角測量もまだ削除しない）。
> - 理由：[22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) §7 の投入順序制約により、まず **No.23（観客順次開始）のリグレッション確認（`+105.1ms` クランプバグ解消）と No.22 影モードの実機精度・更新周期確認を同時回収** した上で、Phase 2 で適用切替・旧方式削除へ進むためである。

---

## 2. Phase 0 既存ログ反実仮想結果（フォールバック値の確定）

[22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) §3.4 で未決定だった固定フォールバック値（演者 `+X ms` / 観客 `0 ms`）について、Test 1（Low-Ping `jp`）および Test 4（High-Ping `eu`）の実測 `L_true`（計 55 サイクル）を用いた反実仮想計算を実施した。

| 候補 (演者 / 観客) | Low P50 (Onset) | Low 早ズレ率 (`<0`) | Low 早ズレ P95 | Low MAE | High P50 (Onset) | High MAE | **Combined MAE** | **Mid50 Low P50 / 早ズレ率** |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `180 ms / 0` | `+28.7 ms` | `21.4%` | `-21.3 ms` | `39.6 ms` | `+255.2 ms` | `256.4 ms` | `146.0 ms` | `+62.0 ms` / `0.0%` |
| **`200 ms / 0`（採用）** | **`+8.7 ms`** | **`32.1%`** | **`-41.3 ms`** | **`29.9 ms`** | `+235.2 ms` | `236.4 ms` | `131.3 ms` | **`+42.0 ms` / `10.7%`** |
| `210 ms / 0` | `-1.3 ms` | `57.1%` | `-51.3 ms` | `27.0 ms` | `+225.2 ms` | `226.4 ms` | `124.9 ms` | `+32.0 ms` / `25.0%` |
| `220 ms / 0` | `-11.3 ms` | `57.1%` | `-61.3 ms` | `28.4 ms` | `+215.2 ms` | `216.4 ms` | `120.7 ms` | `+22.0 ms` / `25.0%` |
| `250 ms / 0` | `-41.3 ms` | `82.1%` | `-91.3 ms` | `43.8 ms` | `+185.2 ms` | `186.4 ms` | `113.8 ms` | `-8.0 ms` / `57.1%` |
| `370 ms / 0`（現行） | `-161.3 ms` | `100.0%` | `-211.3 ms` | `158.4 ms` | `+65.2 ms` | `66.6 ms` | `113.3 ms` | `-128.0 ms` / `100.0%` |

- **確定判断**: **`+200 ms / 0 ms`** を第 1 候補として採用する（`SSSRttShadowMonitor` の `_shadowFallbackPerformerMs = 200` に設定済み）。`210〜250 ms` では Low-Ping での早ズレ率が `57〜82%` に跳ね上がるのに対し、`200 ms` は Onset 基準で遅れ側 `+8.7 ms`・早ズレ P95 `-41.3 ms`、Mid50 基準でも早ズレ率 `10.7%` と早ズレ回避方針に最も整合する。

---

## 3. 実装仕様サマリー

### 3.1 No.23 観客順次開始＋非対称検証シーク＋演者オフセット共有（`SSSCore.cs`）
- **演者オフセット共有（上演前・入室時のみ、上演中凍結）**:
  - `SyncLocalPerformerState()` / `ReportLocalPlayerReady()` / `NetEnterLoadedStandby()` から `NetReportPerformerOffset(int offsetMs)` を Owner へ送信（`NetworkCalling.CallingPlayer` 認証、上演中は無視）。
  - Owner は `BeginSynchronizedStagePlayback()` で `AggregateRepresentativePerformerOffsetMs()`（暫定：`Max`、上限 `1000 ms`、`_repPerformerOffsetMode = 0/1` で `Median` 切替可）を集約し、同期変数 `_stageRepPerformerOffsetMs` および `NetStartStagePlayback` RPC 第 5 引数で配信。
- **演者ノータイム開始 ＋ 観客順次開始**:
  - ロード完了待機（`NetEnterLoadedStandby`）で全員位置 `0.0f` 一時停止を維持（`PreSeekPausedPlayerForStageStart` は `_enableAudienceStaggeredStart == false` 時のみ）。
  - 演者は `T_perf` に位置 `0.0f` から即時再生（`elapsed > 100ms` の遅刻時のみシーク）。
  - 観客は `waitMs = (o_rep - o_a) - elapsedMs` を計算し、`waitMs > 5ms` なら `0.0f` で一時停止のまま `SendCustomEventDelayedSeconds(nameof(OnAudienceStaggeredStart), waitMs / 1000f)` を予約。`waitMs <= 5ms`（遅れ・途中参加）は統一シーク合流パスへ分岐。
  - `OnVideoPlay()` / `OnVideoStart()` に `_isWaitingForStaggeredStart` ガードを追加し、Owner-Audience が YamaPlayer の同期解除で先行再生しないよう保護。
- **非対称検証シーク（`VerifyPostStartVideoSync`）**:
  - ローカル再生開始の `1.75 秒後`（`_verifySeekDelaySeconds`）に 1 回だけチェック：
    - 観客遅れ側：`diff < -max(100ms, 3 * Time.deltaTime)` でシーク
    - 観客早ズレ側：`diff > +50ms` でシーク
    - 演者側：原則無効（`250ms` 超の致命的フリーズ時のみ）
- **途中参加 1-RPC 漏洩バグ修正**: `UpdatePerformerIdList()` の `RequestLatencyUpdate()` 呼び出しを `!_isStagePlaying` でガード。

### 3.2 Phase 0 最小計測 ＋ No.22 独立影モード ＋ No.21 段階 D 相乗りプローブ（`SSSRttShadowMonitor.cs` / `RttShadowSetup.cs`）
- 読み取り専用の独立コンポーネントとして実装（`Update()` 内、上演中 `isStageActive` はログ出力完全停止）。
- **Phase 0 計測**:
  - `Stats.RoundTripTime` の毎フレーム値変化検出（`Ev=RttChange`, `DeltaMs`）
  - 入室後 15 秒間の 0.5 秒間隔ウォームアップログ（`Ev=Warmup`）
  - `LocalResumeSeq` / `LocalResumeRealtime` を用いた `Play()` → 動画時刻進行までの `ResumeLagMs` 計測
- **No.22 影モード**: `N=5` 中央値、レンジ/跳躍異常値ガード（3 回連続でフォールバック）、`StageStart` / `StageEnd` での現行方式とのペア比較ログ `[SSS-RttShadow]`。
- **No.21 段階 D 相乗りプローブ（上演前 2 秒間隔 `Ev=ApiProbe`）**: `VRC.Udon.VRCWrapperModules.dll` で extern 公開確認済みの 7 API（`Networking.IsNetworkSettled`, `Networking.IsClogged`, `Stats.GroupDelay`, `Stats.ReceiveInterval`, `Stats.UpdateInterval`, `Stats.HitchesPerNetworkTick`, `Stats.ThroughputPercentage`）を読み取り専用で記録（`BaseVRCVideoPlayer.SetIndexMarker` / `SyncIndexPosition` は extern 未公開のため除外）。

### 3.3 並行枠 No.21（`SSSApiSurfaceDump.cs`）
- Unity メニュー `Tools > Stage Sync System > Test > Dump SDK API Surface (No.21)` から `Stats` / `Networking` / `VRCPlayerApi` / `BaseVRCVideoPlayer` の public メンバーを決定的にダンプし、`docs/api-audit/SSS_ApiSurfaceDump_sdk-3.10.5.md` へ出力（`RoundTripTime` が `[UNDOCUMENTED CANDIDATE]` に出ることを検算）。

### 3.4 構造化ログ解析ツール（`tools/analyze_sss_logs.py`）
- `[SSS-RttShadow]` / `[SSS-Start]` / `[SSS-VerifySeek]` / `[SSS-Delay]` を自動集計し、Phase 0 分布・No.23 検証シーク発火率・No.22 ペア比較・上演中 `[SSS-RttShadow]` ゼロ件検証を Markdown 出力する。
- 引数省略時は `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat\output_log_*.txt` の最新ファイルを自動検出し、`--self-test` で内蔵の動作チェックを実行できる。

---

## 4. 次回テスト手順書（Phase 0 最小計測 ＋ Phase 1 少人数テスト 1 回目）

### テスト条件マトリクス（実施順・リージョン・ログ分割）
> **ログ分割ルール**: `analyze_sss_logs.py` は 1 ログファイル単位で集計するため、**リージョン（`jp` と `eu`）を切り替えるタイミングでのみ VRChat を再起動** し、2 本のログに分けること（同一リージョン内の連続テストは再起動不要）。

| 実施順 | テスト | リージョン | 人数 / 役割 | 録画 | VRChat 再起動・ログ分割 | 主な確認項目 |
| :---: | :--- | :---: | :--- | :---: | :--- | :--- |
| 1 | **テスト 0**（ウォームアップ & Resume） | `jp` | 1P〜2P（演者 1） | 任意 | **Session A 開始** | 15 秒静止で `Ev=Warmup`/`RttChange`、1 回再生で `ResumeLagMs` |
| 2 | **テスト 1**（少人数 Low-Ping） | `jp` | 3P（演者 1＋観客 2） | **あり** | Session A 継続（再起動不要） | 演者ノータイム開始、観客 `waitMs` 順次開始（`[SSS-Start]`） |
| 3 | **テスト 3**（上演中途中参加） | `jp` | 3P（演者 1＋観客 1→途中参加 1） | 任意 | Session A 継続（再起動不要） | 途中参加 `Mode=SeekJoin`、`ZeroPlaybackPing: PASS` |
| 4 | **テスト 2**（少人数 High-Ping） | `eu` | 3P（演者 1＋観客 2） | **あり** | **Session B（ここで 1 回再起動）** | `-140ms` 級環境で `+105.1ms` バグ非再現（`SeekErr < 30ms`） |

### 4.1 事前準備（Unity Editor）
1. `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` が終了コード `0` で通ることを確認する。
2. Unity メニュー `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、新規追加テスト（No.23 / No.22 / No.21）を含む全件が PASS することを確認する。
3. Unity メニュー `Tools > Stage Sync System > Test > Dump SDK API Surface (No.21)` を実行し、`docs/api-audit/SSS_ApiSurfaceDump_sdk-3.10.5.md` に `RoundTripTime` が `[UNDOCUMENTED CANDIDATE]` として出力されることを検算する。
4. テスト対象シーンに以下をセットアップする（テスト終了後は `Remove All Test Monitors` で一括除去可能）：
   - `Tools > Stage Sync System > Test > Setup Phase 1 Test Rig (All)`
5. Python ログ解析ツールの事前動作チェックを実行する：
   ```powershell
   python --version
   python tools\analyze_sss_logs.py --self-test
   python tools\analyze_sss_logs.py
   ```
   * `--self-test` が `[PASS]` となり、引数なし実行で最新 `output_log_*.txt` が自動検出されることを確認する。
6. テスト動画（`sss_sync_test_60fps_allintra.mp4`）を使用し、OBS（1920×1080・60fps CFR・カメラ固定）で録画準備を行う。

### 4.2 テスト 0：入室ウォームアップ ＆ Resume ラグ計測（`region(jp)`・1P/2P・約 1 分）
1. ワールドへ入室し、**15 秒間操作せず待機** する（`Ev=Warmup` と `Ev=RttChange` を収集）。
2. 演者エリアに入り、テスト動画を 1 回再生（30 秒）→ 停止する（`ResumeLagMs` を収集）。

### 4.3 テスト 1：少人数 Low-Ping `region(jp)`（3P：演者 1 名＋観客 2 名）
1. `region(jp)` インスタンスに 3 名で集合（観測者は観客役 `Role=Aud`）。
2. テスト動画を 1 回再生（30 秒・録画あり）。
3. 確認ポイント：演者が待ち時間なしで位置 0 から開始し、観客が `waitMs` 後に位置 0 から開始すること（`[SSS-Start]` ログ）。

### 4.4 テスト 2：少人数 High-Ping `region(eu)`（3P：負オフセット・リグレッション確認）
1. `region(eu)` インスタンスへ移動し 3 名で集合（観測者は観客役 `Role=Aud`）。
2. テスト動画を 1 回再生（30 秒・録画あり）。
3. **最重要確認ポイント**：観客オフセットが `-140 ms` 級になる環境で、HUD の `SeekErr` が **`+105.1 ms`（動画先行バグ）にならないこと**（`VerifyPostStartVideoSync` により `< 15〜30 ms` に収まること）。

### 4.5 テスト 3：上演中途中参加（`region(jp)`・3P）
1. 演者 1 名＋観客 1 名で再生を開始し、再生開始 5〜10 秒後に 3 人目が途中参加する。
2. 確認ポイント：`ZeroPlaybackPing: PASS (rpcCount=0)` が維持され、途中参加者がシーク合流（`Mode=SeekJoin`）で同期すること。

### 4.6 ログ解析・判定手順
テスト終了後、Session A（`jp`）と Session B（`eu`）のそれぞれについて解析を実行する（引数省略時は最新の `output_log_*.txt` を自動検出。`jp` 側の過去ログを指定する場合は第 1 引数にパスを渡す）：
```powershell
# Session B（直近の eu ログ）を自動検出して解析
python tools\analyze_sss_logs.py --out docs\phase0_1_log_report_eu.md

# Session A（jp ログ）をパス指定して解析
python tools\analyze_sss_logs.py "<path-to-jp-output_log.txt>" --out docs\phase0_1_log_report_jp.md
```
- **Phase 2 移行ゲート（合格条件）**:
  1. **No.23 リグレッション**: Test 2（`eu`）で `+105.1 ms` 動画先行バグが非再現、正常系で検証シークが過剰発火しない、途中参加で `ZeroPlaybackPing: PASS`。
  2. **No.22 影モード**: `Delta(Legacy - RTT/2)` が `+8〜+16 ms/人` の範囲に整合し、異常値ガード誤発動ゼロ、収束時間 5 秒以内。
  3. **Phase 0**: `RttChange` 実効更新間隔と `Warmup` 安定時間から、Phase 2 本番実装のサンプリング間隔と確定条件を決定できること。
- **No.21 段階 D 相乗りプローブ → Phase 2/3 取り込み分岐**:
  - `Networking.IsNetworkSettled`: ウォームアップ完了（`Warmup` 安定）と一致すれば Phase 2 の確定条件補助に採用。
  - `Networking.IsClogged` / `HitchesPerNetworkTick` / `ThroughputPercentage`: 異常時のみ反応すれば Phase 2 信頼度補助指標へ。
  - `Stats.GroupDelay` / `ReceiveInterval` / `UpdateInterval`: 有効値が得られれば Phase 3（No.24 T1 交絡分離・群衆補正）の直接入力として採用（M1 完了後に投入）。

---

## 5. 手動テストチェックリスト（V26：Phase 0 / Phase 1 検証）

本チェックリストは [00_MANUAL_TEST_CHECKLIST_TEMPLATE.md](00_MANUAL_TEST_CHECKLIST_TEMPLATE.md) に準拠し、今回実装した Phase 0 / Phase 1 / No.21 のみを対象とする。

### 5.1 自動コンパイル・単体テスト
- [ ] **T26-01 Roslyn コンパイル・静的チェック全パス (`tools\verify_unity_compile.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` を実行し、全 14 項目が `[PASS]`（終了コード 0）になること。
- [ ] **T26-02 Unity Editor 自動テスト全パス (`AutomatedVerificationTests`)**:
  * `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、No.23 / No.22 / No.21 の新規テストを含む全件がパスすること。
- [ ] **T26-03 No.21 API ダンプ検算 (`SSSApiSurfaceDump`)**:
  * `Tools > Stage Sync System > Test > Dump SDK API Surface (No.21)` を実行し、`RoundTripTime` が `[UNDOCUMENTED CANDIDATE]` として出力されること。
- [ ] **T26-12 Python ログ解析ツール動作チェック (`analyze_sss_logs.py`)**:
  * `python tools\analyze_sss_logs.py --self-test` が `[PASS]` で終了し、引数なし実行 `python tools\analyze_sss_logs.py` で最新 `output_log_*.txt` が自動検出されてレポート出力できること。

### 5.2 Phase 0 最小計測・No.22 影モード
- [ ] **T26-04 RTT 実効更新間隔・ウォームアップ取得**:
  * 入室後 15 秒間の `Ev=Warmup` と `Ev=RttChange` がログに出力され、`analyze_sss_logs.py` で集計できること。
- [ ] **T26-05 No.22 影モード ペア比較・ゼロ負荷**:
  * 上演中に `[SSS-RttShadow]` ログが 0 件であり、`StageEnd` で `DeltaLegacyMinusRttHalfMs` と `ResumeLagMs` が出力されること。
- [ ] **T26-06 異常値ガード非誤発動**:
  * 通常運用（Low-Ping / High-Ping）で `Ev=GuardTriggered` が 0 件であること。

### 5.3 No.23 観客順次開始・非対称検証シーク・途中参加
- [ ] **T26-07 演者ノータイム開始・観客順次開始（Low-Ping `jp`）**:
  * `[SSS-Start]` で演者が `Mode=PerfNoWait`、観客が `Mode=StaggeredWait` となり、観客が位置 `0.0f` から待機後に再生開始すること。
- [ ] **T26-08 負オフセット・クランプバグ解消（High-Ping `eu`）**:
  * `Offset` が `-140 ms` 級となる環境で動画が `+105.1 ms` 先行せず、HUD の `SeekErr` が正常範囲（`< 30 ms`）に収まること。
- [ ] **T26-09 非対称検証シーク（過剰発火なし）**:
  * `[SSS-VerifySeek]` が開始約 1.75 秒後に 1 回だけ記録され、正常系で不要な再シークが連発しないこと。
- [ ] **T26-10 途中参加 1-RPC 漏洩修正**:
  * 上演中の途中参加が発生しても `ZeroPlaybackPing: PASS (rpcCount=0)` が維持され、途中参加者がシーク合流で同期すること。
- [ ] **T26-11 No.21 段階 D 相乗りプローブ実機裏取り**:
  * Low-Ping / High-Ping 両条件で `Ev=ApiProbe` が記録され、`analyze_sss_logs.py` の Section 5 で集計・Phase 2/3 取り込み判断ができること。

### テスト実施記録
| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 12` | |

---

## 6. 並行クリティカルパス（人集めタスク）

[25_ROADMAP.md](25_ROADMAP.md) §0・§1 に基づき、Phase 1 テストと並行して以下を進める：
1. **Exp-5（人間同期テスト）被験者募集**: 演者 5 人以上（熟練度に幅）、BPM 120 前後、各自ローカル録画 30 サイクル以上。
2. **大人数テスト（Phase 3）の日程打診**: 既存練習会・イベント開始前 10 分の相乗り計測枠の確保。
