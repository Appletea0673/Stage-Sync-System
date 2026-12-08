# Stage Sync System (v3.0) — 総合技術ドキュメント

本ドキュメントは **Stage Sync System (v3.0)** の全体構成・設計思想・スクリプト仕様・RTT 同期アルゴリズム・UI/Editor 拡張・運用および検証手法をまとめた総合リファレンスです。

---

## 1. 概要とディレクトリ構成

### 1.1 システムの目的
VRChat ワールドにおいて、演者（Performer）と観客（Audience）間のネットワーク遅延・映像デコード遅延・VRChat アバター IK 補間遅延を相殺し、**「演者のパフォーマンス・音響・映像（動画プレイヤー）・Unity Timeline 演出」を高精度に同期させる** UdonSharp システムです。

### 1.2 ディレクトリ構成 (`Assets/Appletea's Item/Stage Sync System/`)
- `v3.0/`
  - `Stage Sync System.prefab` — システム本体 Prefab
  - `Sample Directions.prefab` — サンプル演出構成 Prefab
  - `Script/`
    - `SSSCore.cs` — 同期・RTT 遅延計算・ライフサイクル・プレイヤーブリッジの中枢（`Update()`/`LateUpdate()`/`FixedUpdate()` ゼロ）
    - `SSSUIController.cs` — メイン UI 制御（リスト・設定・再生コントロール・Host Offload・URL Override・ソート同期）
    - `SSSPerformerUIController.cs` — 演者用携帯 UI 制御（`StandbyPanel` / `LoadingPanel` / `PlayingPanel`・状態色連動トリガー制御）
    - `SSSPerformerTrigger.cs` — 演者用携帯トリガー子機（状態色発光表示・Play 発火・ホルスター自動帰還）
    - `SSSPerformerProximityChecker.cs` — 演者の携帯 UI 近接検知（1.8m）
    - `SSSRuntimeManualSorter.cs` / `SSSManualSortItem.cs` — ランタイム手動並び替えドロワー
    - `DirectionController.cs` / `DirectionObject.cs` / `DirectionSwitch.cs` — 演出定義・スイッチ
    - `PerformerChecker.cs` / `UIOperatorChecker.cs` — エリア判定
    - `SSSYamaBridge.cs` / `SSSIwaSyncBridge.cs` — 各動画プレイヤー専用イベントブリッジ
  - `Editor/`
    - `Setup/`: `DirectionControllerEditor.cs`, `DirectionListSync.cs`, `UiWiring.cs`, `PerformerPortableUiWiring.cs`, `ManualSortWiring.cs`, `VideoPlayerDefineManager.cs`, `RebindMenu.cs`
    - `Build/`: `StageSyncBuildProcess.cs` (`IProcessSceneWithReport`, `callbackOrder => -20`)
    - `Shared/`: `HierarchyFindUtility.cs`, `SerializedAssignUtility.cs`, `UiEventWiringUtility.cs`, `ProgramAssetUtility.cs`
    - `Maintenance/`: `AssetHealthMaintenance.cs`, `VrcSdkUploadRecovery.cs`
  - `Material/Trigger Light.mat` — `SSSPerformerTrigger` 状態発光対応マテリアル
- `Test/`（開発者向けテスト・測定 — 配布パッケージから除外可能）
  - `Test/Editor/`: `AutomatedVerificationTests.cs`, `DelaySimulation.cs`, `ReportWindow.cs`, `TestCanvasSetupUtility.cs`, `RuntimeVerificationSetup.cs`, `DelayMeasurementSetup.cs`
  - `Test/Runtime/`: `SSSDelayDebugMonitor.cs/.asset`, `SSSRuntimeVerificationSuite.cs/.asset`
- `tools/`
  - `tools/verify_unity_compile.ps1`: Runtime / Editor Roslyn コンパイル、4-define マトリクス、UdonSharp 静的規約、Editor 非破壊規約、配布境界分離の計 14 項目を検証
  - `tools/parse_unity_editor_log.ps1`: Unity `Editor.log` 末尾のコンパイル結果・エラー・例外を抽出

---

## 2. システム全体アーキテクチャと同期ライフサイクル

### 2.1 Load / Play 2段階分離アーキテクチャ
1. **Idle（待機中）**: 演出未選択または停止後。
2. **WaitingForReady（ロード待機中）**:
   - メイン UI または `Performer Portable UI` の演出ボタンを押すと Owner（または指定された裏方ホスト）が `StartHandling(objectIndex)` を実行し、`NetOnBeginLoading` を全プレイヤーへ送信します。
   - 全員がミュート状態で動画をロードし、読み込み完了時に 0 秒位置で一時停止（`PauseLocalVideoPlayerAtZero`）して `NetNotifyPlayerLoadStatus` を返します。
   - `SSSCore` は `Update()` を一切持たず、ロード待機中のみ 0.25 秒間隔の自己停止型ポーリング `PollLoadingReadyState()` で準備完了を監視します（デフォルト `ReadyTimeout = 25.0s`）。
3. **LoadedStandby（再生待機中）**:
   - エラー閾値判定をパスすると `EnterLoadedStandby()` → `NetEnterLoadedStandby()` により全プレイヤーが再生待機状態へ遷移します。
4. **StagePlaying（上演中 — 演者ノータイム開始 ＋ 観客順次開始）**:
   - 演者は待機なしで最速開始し、観客は `ComputeAudienceStaggeredWaitMsPure` により `oRepMs - oLocalMs` 分だけ `StaggeredWait` してから再生開始します（これにより負オフセット時の `0.0f` クランプによる `+105.1 ms` 動画先行バグを完全解消）。
   - 再生開始直後に非対称ワンショット検証シーク `VerifyPostStartVideoSync` を実行し、以降の上演中は定期 Ping・定期シークを一切行いません（Zero-Overhead Playback）。
   - **途中参加（Late Join）**: `OnDeserialization()` だけでなく、`yt-dlp` / AVProVideo 展開後に発火する `OnVideoStart()` / `OnVideoPlay()` 経路でも `Mode=SeekJoin` と `VerifyPostStartVideoSync` を確実に実行します。

### 2.2 動画プレイヤー別制御の要点
- **YamaPlayer (`SSSYamaBridge`)**: `EnsureNonOwnerYamaLoad()` による二重ロード防止、`IsVideoPlayerPlaying()` 確認までの早期 Ready 抑制、`ReadyTimeout` 内の内部リトライ待機。
- **iwaSync3 (`SSSIwaSyncBridge`)**: `PlayURL` 直後の `Pause()` 同期、`EnsureNonOwnerIwaSyncLoad()`、`SeekDirect()` / `PauseDirect()` / `StopDirect()` による `VideoCore._time` 二重加算ロールバック回避。

---

## 3. Zero-Ping RTT 遅延計算アーキテクチャ

### 3.1 `Stats.RoundTripTime / 2` 方式
- **計測ソース**: VRChat 標準 API `Stats.RoundTripTime`（整数 ms）を **1.0 秒間隔** でサンプリングし、直近 **`N=5` サンプルの中央値** を `RTT/2` として使用します。
- **即時暫定有効化**: `Networking.IsNetworkSettled == true` かつ有効サンプル 1 件以上で即座に暫定有効化するため、途中参加者も入室 **`0.00〜0.07 秒`** で `-RTT/2` を適用できます。
- **遅延定数**: 実測 60fps 解析に基づく **`BaseSystemDelay = 180 ms`**（Advanced 退避）＋ **`PerformerHumanOffsetMs = 0 ms`**（通常調整用）を採用しています。
- **計測 RPC 完全ゼロ**: 旧 3-Beacon Ping / Relay RPC および Method A は完全削除済みであり、80 人規模でも遅延計測の通信負荷はゼロです。

### 3.2 異常値ガード & フォールバック
- RTT がレンジ外（`<= 0` または `> 5000 ms`）または前回比跳躍（`> 500 ms`）を **3 回連続** で検知した場合、自動的に固定フォールバック（`+200 ms / 0 ms`）へ退避します。
- UI の `Delay Calculation` トグルから手動で Fallback モードへ切り替えることも可能です。
- 実測精度の改善データ詳細は [30_V3_0_PROMOTION_ACCURACY_SUMMARY.md](30_V3_0_PROMOTION_ACCURACY_SUMMARY.md) を参照してください。

---

## 4. 裏方ホストオフロード（1 枠・PlayerList 直接選択）

- **目的**: 演者が `Performer Portable UI` や Main UI から演出を起動した際、`SSSCore` の Ownership 負荷（ロード集計・オフセット集計・VideoPlayer 制御）が演者へ集中しないよう、裏方 1 名へ処理をオフロードします。
- **コア制御 (`SSSCore`)**:
  - `[UdonSynced] int _designatedHostPlayerId = -1;`（`-1 = Auto`）を保持。
  - `StartHandling()` 呼び出し時、指定ホストが在室かつローカルプレイヤーでない場合は `Networking.SetOwner(host, gameObject)` で Ownership を委譲し、`NetRequestStartFromPerformer` を送信します。
  - `OnDeserialization()` / `OnStagePlaybackEnded()` で指定ホストが Ownership を回収し、`OnPlayerLeft()` で指定ホスト退出時に `-1` へ自動リセットします。
- **UI 操作 (`SSSUIController`)**:
  - `Settings Menu > Delay Calculation > BeaconAssignmentSection` の `PlayerList`（`PlayerRow_0..7`）から直接クリックで担当を設定／同じ行を再クリックで解除（`ToggleHostSelectionPure`）。
  - 選択中の行は緑系ハイライト＋`✓` 表示になり、`PickerHeader` に現在の担当（`現在の担当 : Auto (未指定)` または `現在の担当 : <名前> (#ID)`）を表示します。

---

## 5. UI コントロール仕様

### 5.1 メイン UI (`SSSUIController`)
- **PlaybackControls**: 状態表示（Idle / Loading / Ready to Play / Playing）と `PLAY` / `FORCE PLAY`・`STOP` / `CANCEL` ボタン。
- **Direction Sort & ManualSortDrawer**: Hierarchy 順・名前順・GameObject 名順・手動並び替え（D&D / `▲`/`▼`）。
- **Error Detection (Force Launch)**: `Ignore Threshold` / `Ignore Performer Error` および有効期間（`Once` / `Always`）。
- **Minimal URL Override / Video Fallback**: 再生前の一時動画 URL 上書き（Default / Custom）および UnityVideoPlayer フォールバック切替。

### 5.2 演者用携帯 UI (`SSSPerformerUIController` & `SSSPerformerTrigger`)
- `StandbyPanel` / `LoadingPanel` / `PlayingPanel` の状態管理と、トリガー発光色（赤: 発火不可 / オレンジ: 閾値到達・100% 未達 / 緑: Ready または Force Launch 条件達成で発火可能）が完全連動します。

---

## 6. Editor 拡張の設計方針と構造化ログ

- **非破壊バインド専用**: Editor スクリプトは UI オブジェクトの自動生成や `RectTransform`・見た目の上書きを一切行いません。`UiWiring.SetupHostOffloadUI` 等は既存階層を名前で探索して参照・イベントを結線します。
- **手動再結線メニュー**: Prefab 編集後は `Tools > Stage Sync System > Setup > Rebind UI References (No Layout Changes)` で再結線できます。
- **ビルド時ガード**: `BuildPipeline.isBuildingPlayer == true` の間は `AddUdonSharpComponent` や `SortItem_*` の生成・破棄を行いません。
- **構造化ログ (`SSSCore.EnableStructuredLog`)**: 有効化すると `[SSS][Event]` 形式で状態遷移・セッション・遅延計測イベントを出力します（デフォルト無効）。

---

## 7. 自動テスト・オフライン検証・互換性ポリシー

- **オフライン実コンパイル & 静的検証**: `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` で Runtime / Editor Roslyn コンパイル、4-define マトリクス、UdonSharp 静的規約、Editor 非破壊規約、配布境界分離の計 **14 項目** を検証します。
- **Editor 自動テスト**: `Tools > Stage Sync System > Test > Run Automated Verification Tests`（[AutomatedVerificationTests.cs](file:///D:/Development/Unity%20Terminal/VirtualReality/2022_3.22f1/Develop/Stage-Sync-System/Assets/Appletea's%20Item/Stage%20Sync%20System/Test/Editor/AutomatedVerificationTests.cs)）。
- **ネットワーク同期の不変条件**: `[UdonSynced]` Owner-Only 書き込み原則と現行例外は `AGENTS.md` §2.1 を正本とします。
