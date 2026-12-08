# 28. Phase 2 実装仕様 ＆ 実機テスト計画書（RTT 適用切替・M1 安定リリース）

> **作成日**: 2026-12-08
> **対象ロードマップ**: [25_ROADMAP.md](25_ROADMAP.md) §3（Phase 2 ＝ 第一マイルストーン「安定リリース可能状態」）
> **前提レポート**: [27_PHASE0_1_TEST_ANALYSIS_REPORT.md](27_PHASE0_1_TEST_ANALYSIS_REPORT.md)
> **関連仕様**: [22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) / [23_AUDIENCE_STAGGERED_START_DESIGN.md](23_AUDIENCE_STAGGERED_START_DESIGN.md)

---

## 1. ロードマップ上の位置づけ

[25_ROADMAP.md](25_ROADMAP.md) §3 および [22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) §4.3 に従い、Phase 2 は以下の 2 段階で実施する：

1. **Step 2A（RTT 適用切替 ＋ 実機ベーク）**:
   - `SSSCore` の `_networkDelay` 供給源を「旧ビーコン／三角測量」から「`Stats.RoundTripTime / 2`」へ切り替える。
   - 本計画 §3〜§4 の実機テスト（Low-Ping / High-Ping / VRChat インスタンス途中参加 / 中規模 6〜8P・低 FPS 擬似負荷）を実施し、No.22 §8 の完了条件を実機で判定する。
2. **Step 2B（旧方式完全削除 ＝ M1 完了）**:
   - Step 2A の全完了条件通過後、旧ビーコン／三角測量／MethodA のコード・UI・テストを完全削除し（1 リリース残さない）、安全網を「固定フォールバック強制フラグ（`+200ms / 0ms`）」へ一本化する。

> **再テスト実施方針（No.29 反映）**:
> [29_PHASE2_PRELIMINARY_TEST_ANALYSIS_REPORT.md](29_PHASE2_PRELIMINARY_TEST_ANALYSIS_REPORT.md) で実施した `Test 2-1`〜`Test 2-3` は **Phase 1 ビルド（Step 2A 未実装）** での先行実施であったため、既存プレイヤー側の `T26-10`（`ZeroPlaybackPing: PASS` / `PostStageRecalc: PASS`）は回収済みである一方、**Phase 2 Step 2A の実装・ビルド後に `Test 2-1`〜`Test 2-5` の全項目を本実施（再実施）する**。

---

## 2. Phase 2 実装仕様サマリー（No.27 実測確定値ベース）

### 2.1 `SSSCore.cs` RTT 推定器・異常値ガード・パラメータ構成
- **推定器**: `Stats.RoundTripTime` を **1.0 秒間隔** でサンプリングし、直近 `N=5` 本の中央値 `medRtt` から `_networkDelay = Mathf.Clamp((medRtt * 0.5f) / 1000f, 0f, 1.0f)` を算出する（上演中は固定・再計算保留）。
- **ウォームアップ確定条件**: `Networking.IsNetworkSettled == true` かつ有効サンプル 1 件以上で即時暫定有効化し、以降は 1.0 秒ごとに `N=5` 中央値へ収束させる。
- **異常値ガード（[22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) §3.5）**:
  - レンジ外（`rtt <= 0` または `rtt > 5000`）または前回比跳躍（`|rtt - prev| > 500`）を検知した場合、そのサンプルを破棄。**3 回連続** で異常を検知したら固定フォールバック（演者 `+200ms` / 観客 `0ms`）へ退避し、構造化ログへ記録する。
- **安全網（固定フォールバック強制フラグ）**: `_forceFixedFallbackDelay`（SerializeField bool）を追加し、ON 時は RTT 推定を行わず常に固定フォールバックで動作させる。
- **オフセット定数と範囲制限**:
  - `BaseSystemDelay = 180`（Advanced／開発者向け設定へ退避、範囲 `0〜500ms`）
  - `PerformerHumanOffsetMs = 0`（通常運用調整用として露出、範囲 `-150〜+150ms`、絶対上限 `±200ms`）
  - 固定フォールバック既定値：`+200ms`（演者）/ `0ms`（観客）
  - Editor 側で旧値 `260` が残存している場合に警告を表示する。

### 2.2 Step 2B（旧ビーコン／三角測量削除範囲）
- Step 2A 合格後に削除：`RequestLatencyUpdate` / `NetRequestBeaconPings` / `TriggerBeaconLatencyPing` / `SendLatencyPing`、三角測量・MethodA 用辞書群、ビーコン割当 UI（`RefreshBeaconAssignmentUI` 等）、`SSSRttShadowMonitor` の影比較用旧参照。
- 存続：`ZeroPlaybackPing` アサーション（「上演中 RPC ゼロ」として維持）、`[SSS-Delay]` 構造化ログ。

---

## 3. テスト条件マトリクス（実施順・リージョン・ログ分割）

> **ログ分割ルール**: `analyze_sss_logs.py` は 1 ログファイル単位で集計するため、**リージョン切替（`jp` → `eu`）および中規模テスト開始前に VRChat を再起動** し、セッションごとにログを分離すること。また **Test 2-2 では途中参加者本人のログも回収** すること。

| 実施順 | テスト | リージョン | 人数 / 役割 | 録画 | VRChat 再起動 / ログ分割 | 再実施区分 | 主な確認項目 |
| :---: | :--- | :---: | :--- | :---: | :--- | :--- | :--- |
| 1 | **Test 2-1**（Low-Ping E2E） | `jp` | 3P（演者 1＋観客 2） | **あり** | **Session A 開始** | **Step 2A で再実施** | RTT 適用後の Low-Ping 誤差（P50 ±30〜40ms / Bias 0〜+20ms） |
| 2 | **Test 2-2**（インスタンス途中参加） | `jp` | 3P（演者 1＋観客 1→**再生 5〜10 秒後に 3 人目入室**） | 任意 | Session A 継続（※**途中参加者本人のログも回収**） | **Step 2A で再実施** | `OnPlayerJoined` → `Mode=SeekJoin`、収束 5 秒以内、`ZeroPlaybackPing: PASS` |
| 3 | **Test 2-3**（フォールバック & ガード） | `jp` | 1P〜2P | なし | Session A 継続 | **Step 2A で再実施** | 固定フォールバック強制フラグ（`+200ms/0ms`）および異常値ガード発火 |
| 4 | **Test 2-4**（High-Ping E2E） | `eu` | 3P（演者 1＋観客 2） | **あり** | **Session B（ここで 1 回再起動）** | **Step 2A で新規実施** | RTT 適用後の High-Ping 誤差、`+105.1ms` 非再現最終確認 |
| 5 | **Test 2-5**（中規模・低 FPS ベーク） | `jp` | **6〜8P** ＋ 擬似描画負荷（45fps 再現） | **あり** | **Session C（別セッション）** | **Step 2A で新規実施** | M1 リリース判定（通信量ゼロ・滞留なし・FPS 劣化なし） |

---

## 4. テスト手順書

### 4.1 事前準備（Unity Editor / CLI）
1. `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` が 14/14 `[PASS]`（終了コード `0`）であることを確認する。
2. `Tools > Stage Sync System > Test > Run Automated Verification Tests` を実行し、全件 PASS を確認する。
3. テストシーンに既にデバッグシステムが配置されている場合、`TestRigSetup` がスクリプト再コンパイル／シーンオープン時に最新構成へ自動同期する（新規シーンへの初回配置のみ `Tools > Stage Sync System > Test > Setup Phase 1 Test Rig (All)` を実行）。変更が入った場合はシーンを保存してからビルド・アップロードする。
4. `python tools\analyze_sss_logs.py --self-test` が `[PASS]` となることを確認する。

### 4.2 Test 2-1：Low-Ping E2E 計測（`region(jp)`・3P・録画あり）
1. `region(jp)` インスタンスに 3 名で集合（観測者は観客役 `Role=Aud`）。
2. テスト動画（`sss_sync_test_60fps_allintra.mp4`）を 1 回再生（30 秒・OBS 1080p60 CFR 録画）。

### 4.3 Test 2-2：VRChat インスタンス途中参加（`region(jp)`・3P）
1. 演者 1 名＋観客 1 名で再生を開始する。
2. **再生開始 5〜10 秒後** に 3 人目が VRChat インスタンスへ入室（`OnPlayerJoined`）する。
3. 確認ポイント：既存プレイヤーで `ZeroPlaybackPing: PASS (rpcCount=0)` が維持され、**途中参加者本人のログ** で入室後 5 秒以内に RTT 確定・`Mode=SeekJoin` で同期すること。

### 4.4 Test 2-3：固定フォールバック強制フラグ ＆ 異常値ガード確認（`region(jp)`・1〜2P）
1. 固定フォールバック強制フラグ ON 状態で再生し、演者 `+200ms` / 観客 `0ms` が適用されることを確認する。
2. 異常値ガード単体テスト（モック値による 3 回連続レンジ外・跳躍）でフォールバック退避することを確認する。

### 4.5 Test 2-4：High-Ping E2E 計測（`region(eu)`・3P・録画あり）
1. **VRChat を 1 回再起動** し、`region(eu)` インスタンスへ 3 名で集合。
2. テスト動画を 1 回再生（30 秒・OBS 1080p60 CFR 録画）。

### 4.6 Test 2-5：中規模（6〜8P）＋擬似描画負荷（45fps）ベーク（`region(jp)`・録画あり）
1. 別セッション（Session C）で 6〜8 名集合し、重い描画負荷（擬似 45fps）下で通常上演シナリオを 1 回再生する。
2. `SteadyFps` 劣化・上演中 RPC ゼロ・大きな音ズレ破綻がないことを確認する。

### 4.7 ログ・動画解析 ＆ M1 完了ゲート判定
```powershell
python tools\analyze_sss_logs.py "<SessionA_jp_log.txt>" --out docs\phase2_log_report_jp.md
python tools\analyze_sss_logs.py "<SessionA_latejoiner_log.txt>" --out docs\phase2_log_report_latejoiner.md
python tools\analyze_sss_logs.py "<SessionB_eu_log.txt>" --out docs\phase2_log_report_eu.md
python tools\analyze_sss_logs.py "<SessionC_mid_log.txt>" --out docs\phase2_log_report_mid.md
```
- **M1 完了ゲート（[22_RTT_DELAY_TRANSITION_SPEC.md](22_RTT_DELAY_TRANSITION_SPEC.md) §8）**:
  - 実機 E2E：`P50` ±30〜40ms 以内、`P95` 100ms 以内（早ズレ側 `-50ms` 以内）、バイアス `0〜+20ms` 目標、`Max/P99 > 250ms` ゼロ、動画先行バグ 0 件。
  - 途中参加：入室からオフセット確定まで 5 秒以内、`ZeroPlaybackPing: PASS`。
  - 合格後、**Step 2B（旧ビーコン／三角測量完全削除）** を実施し、`T28-13`〜`T28-14` で最終回帰確認を行う。

---

## 5. 手動テストチェックリスト（V28：Phase 2 / M1 検証）

本チェックリストは [00_MANUAL_TEST_CHECKLIST_TEMPLATE.md](00_MANUAL_TEST_CHECKLIST_TEMPLATE.md) に準拠する。

### 5.1 自動コンパイル・単体テスト
- [ ] **T28-01 Roslyn コンパイル・静的チェック全パス (`tools\verify_unity_compile.ps1`)**:
  * 全 14 項目が `[PASS]`（終了コード 0）になること。
- [ ] **T28-02 Unity Editor 自動テスト全パス (`AutomatedVerificationTests`)**:
  * RTT 推定器・異常値ガード・範囲制限・Editor 旧値 `260` 警告テストを含む全件がパスすること。
- [ ] **T28-03 Python ログ解析ツール動作チェック (`analyze_sss_logs.py`)**:
  * `--self-test` が `[PASS]` となること。

### 5.2 Step 2A：RTT 適用切替・ガード・E2E 検証
- [ ] **T28-04 RTT 推定器 1.0 秒サンプリング・即時暫定有効化**:
  * `IsNetworkSettled` 後 1 サンプルで有効化され、1.0 秒間隔で `N=5` 中央値へ収束すること。
- [ ] **T28-05 固定フォールバック強制フラグ ＆ 異常値ガード**:
  * 強制フラグ ON で `+200ms / 0ms` が適用され、通常運用で誤発動ゼロ、3 回連続異常値でフォールバックへ落ちること。
- [ ] **T28-06 Low-Ping (`jp`) 実機 E2E 精度**:
  * 録画フレーム解析で `P50` ±30〜40ms 以内、`P95` 100ms 以内（早ズレ `-50ms` 以内）を満たすこと。
- [ ] **T28-07 High-Ping (`eu`) 実機 E2E 精度 ＆ 先行バグ非再現**:
  * 録画フレーム解析で E2E 基準を満たし、動画先行（`+105.1ms` バグ）が 0 件であること。
- [ ] **T28-08 VRChat インスタンス途中参加（`OnPlayerJoined` → `Mode=SeekJoin`）**:
  * 再生開始 5〜10 秒後の入室で `ZeroPlaybackPing: PASS` が維持され、途中参加者が 5 秒以内に同期合流すること。
- [ ] **T28-09 中規模（6〜8P）＋擬似描画負荷（45fps）ベーク**:
  * 上演中 RPC ゼロ・滞留なし・通常上演成立を確認すること。

### 5.3 Step 2B：旧ビーコン／三角測量完全削除後リグレッション
- [ ] **T28-10 旧ビーコン／三角測量コード・UI 完全削除確認**:
  * `verify_unity_compile.ps1` および `AutomatedVerificationTests` が全件パスし、旧ビーコン UI が消えていること。
- [ ] **T28-11 削除後スモークテスト（1P/3P 通常上演）**:
  * 削除後のビルドで通常上演・途中参加・Stop が正常動作すること。

### テスト実施記録
| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 11` | |

---

## 6. 並行クリティカルパス（Phase 3 準備）

- **Exp-5（人間同期テスト）**: 演者 5 名以上・BPM 120 前後・各 30 サイクルの日程確定。
- **No.21 → Phase 3 引き継ぎ**: No.27 で有効性を確認した `Stats.GroupDelay`・`Stats.ReceiveInterval`・`Stats.UpdateInterval` を Phase 3（No.24 T1 交絡分離）の直接入力として組み込む準備を進める。
