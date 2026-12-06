# Stage Sync System (v2.0.1) — 総合技術ドキュメント

本ドキュメントは **Stage Sync System (v2.0.1)** の全体構成・設計思想・スクリプト仕様・同期アルゴリズム・UI/Editor拡張・運用およびテスト手法をまとめた総合リファレンスです。

---

## 1. 概要とディレクトリ構成

### 1.1 システムの目的
VRChatワールドにおいて、演者（Performer）と観客（Audience）間のネットワーク遅延・映像デコード遅延・VRChatアバターIK補間遅延を相殺し、**「演者のパフォーマンス・音響・映像（動画プレイヤー）・Unity Timeline 演出」を高精度に同期させる** UdonSharp システムです。

### 1.2 ディレクトリ構成 (`Assets/Appletea's Item/Stage Sync System/`)
- `v2.0.1/`
  - `Stage Sync System.prefab` — システム本体Prefab
  - `Sample Directions.prefab` — サンプル演出構成Prefab
  - `Script/`
    - `SSSCore.cs` — 同期・遅延計算・ライフサイクル・プレイヤーブリッジの中枢
    - `SSSUIController.cs` — メインUI制御（リスト・設定・再生コントロール・ビーコン指定・ソート同期）
    - `SSSPerformerUIController.cs` — 演者用携帯UI制御（`StandbyPanel` / `LoadingPanel` / `PlayingPanel`・状態色連動トリガー制御）
    - `SSSPerformerTrigger.cs` — 演者用携帯トリガー子機（状態色発光表示・Play発火・ホルスター自動帰還）
    - `SSSPerformerProximityChecker.cs` — 演者の携帯UI近接検知（1.8m）
    - `SSSRuntimeManualSorter.cs` / `SSSManualSortItem.cs` — ランタイム手動並び替えドロワー
    - `DirectionController.cs` / `DirectionObject.cs` / `DirectionSwitch.cs` — 演出定義・スイッチ
    - `PerformerChecker.cs` / `UIOperatorChecker.cs` — エリア判定
    - `SSSYamaBridge.cs` / `SSSIwaSyncBridge.cs` — 各動画プレイヤー専用イベントブリッジ
  - `Editor/`
    - `StageSyncSystem_Editor.cs` — 非破壊バインド専用Inspector/ビルド前処理（Prefab内UIのレイアウト上書きなし）
    - `SSSVideoPlayerDefineManager.cs` — `SSS_YAMAPLAYER` / `SSS_IWASYNC` Scripting Define 自動管理
    - `SSSAutomatedTestRunner.cs` — Editor単体・静的契約・状態マシン自動テスト
  - `Material/Trigger Light.mat` — `SSSPerformerTrigger` 状態発光対応マテリアル
- `Debug Monitor/` — `SSSDelayDebugMonitor`（遅延・VideoShift・SeekErr・TimelineDiff計測用）
- `Runtime Test/` — `SSSRuntimeVerificationSuite`（実機負荷・ヒッチ・回帰アサーション自動検証スイート）

---

## 2. システム全体アーキテクチャと同期ライフサイクル

### 2.1 Load / Play 2段階分離アーキテクチャ
v2.0.1 では動画の読み込みと再生開始を明確に分離しています。

1. **Idle（待機中）**: 演出未選択または停止後。
2. **WaitingForReady（ロード待機中）**:
   - メインUIまたは `Performer Portable UI` の演出ボタンを押すと Owner が `StartHandling(objectIndex)` を実行し、`NetOnBeginLoading` を全プレイヤーへ送信します。
   - 全員がミュート状態で動画をロードし、読み込み完了時に 0秒位置で一時停止（`PauseLocalVideoPlayerAtZero`）して `NetNotifyPlayerLoadStatus` を返します。
   - `SSSCore` は `Update()` を一切持たず、ロード待機中のみ 0.25秒間隔の自己停止型ポーリング `PollLoadingReadyState()` で準備完了を監視します。
   - デフォルトの `ReadyTimeout` は **25.0秒**（YamaPlayerの内部リトライ間隔 5.1秒 + yt-dlp再解決を考慮）。
3. **LoadedStandby（再生待機中）**:
   - エラー閾値判定をパスすると `EnterLoadedStandby()` → `NetEnterLoadedStandby()` により全プレイヤーが再生待機状態へ遷移します。
   - `PreSeekPausedPlayerForStageStart()` により、`GetOffsetSeconds()` 分の事前シークをポーズ中に完了させます。
4. **StagePlaying（上演中）**:
   - メインUIの `PLAY` ボタン、または演者トリガー（Green状態）を引くと `BeginSynchronizedStagePlayback()` → `NetStartStagePlayback()` が発火し、全プレイヤーが `_stageStartServerTime` 基準で一斉に再生・Timelineを開始します。
   - **上演時処理0（Zero-Overhead Playback）**: 上演中は `Update()`・定期Ping・定期シークを一切実行せず、フレームスパイクや音声途切れを防止します。

### 2.2 動画プレイヤー別制御の要点
- **YamaPlayer (`SSSYamaBridge`)**:
  - `EnsureNonOwnerYamaLoad()` により、非Owner環境で `NetOnBeginLoading` と `Controller.OnDeserialization()` の競合による二重ロード（`VideoError.RateLimited`）を回避します。
  - `OnVideoReady()` では `IsVideoPlayerPlaying()` が真になるまで早期Ready報告を抑制します。
  - `OnVideoError()` では `AccessDenied` / `InvalidURL` / `RateLimited` 以外のエラーについて YamaPlayer の内部リトライ余地（`ReadyTimeout` 内）を待機します。
  - 新規ロード時に `VideoPlayerHandle.UseFallbackHandle = false` をリセットします。
- **iwaSync3 (`SSSIwaSyncBridge`)**:
  - `LoadVideoOnPlayer` 内で `PlayURL(_MODE_STREAM, url)` 直後に `Iwasync_core.Pause()` を同一シリアライズで同期し、非Ownerでの旧動画自動再生を防止します。
  - `EnsureNonOwnerIwaSyncLoad()` により、非Ownerで同一URLを連続ロードした際の未ロード取りこぼしを防ぎます。
  - `OnVideoError()` では `Iwasync_core.errorRetry > 0` かつ `ReadyTimeout`（25.0秒）内にリトライ余裕（`6.5s`）がある場合、iwaSync3 の自動リトライ完了を待機します。
  - `SeekDirect()` / `PauseDirect()` / `StopDirect()` により `VideoCore._time` への二重加算ロールバックを回避しています。

---

## 3. 遅延計算と 3-Beacon 負荷分散

### 3.1 双方向クロックスキュー相殺 & 三角測量
- 待機中およびロード完了通知（ピギーバック）時に、`Networking.GetServerTimeInMilliseconds()` を用いた双方向計測（`d(A→B)` と `d(B→A)` の平均）を行い、PC間の時計ズレ δ を完全に相殺します。
- 直近3サンプル窓の最小値フィルタにより、`yt-dlp` 実行時などのメインスレッドスパイクを除去します。
- **上演中ロック**: ステージ再生中は遅延計測RPCを完全に停止（`PlaybackLatencyRpcCount == 0`）し、途中入退室が発生した場合は `_hasPendingLatencyUpdate = true` として上演終了後に再計算します。

### 3.2 ビーコン3名指定と Slot 1 強制演者モード
- メインUIの `Settings Menu > Delay Calculation` 内の `BeaconAssignmentSection` から、最大3名のビーコンプレイヤー（Slot 1〜3）を指定可能です。
- **Slot 1（Performer Beacon）**: 指定されたプレイヤーはステージ中（Loading / LoadedStandby / Playing）に自動的に演者モード（`_isPerformer = true`）として扱われ、終了後に元の状態へ自動復帰します。
- **実演者の自動負荷除外**: Slot 1 が明示指定されている場合、他の実演者は空きビーコンスロットの自動補完対象から除外されます。

---

## 4. UI コントロール仕様

### 4.1 メイン UI (`SSSUIController`)
- **PlaybackControls**: 状態表示（Idle / Loading / Ready to Play / Playing）と `PLAY`（待機中緑 / ロード中オレンジ `FORCE PLAY`）・`STOP`（ロード中 `CANCEL`）ボタンを提供します。
- **Direction Sort & ManualSortDrawer**: Hierarchy順・名前順・手動並び替え（ドラッグ＆`▲`/`▼`ボタン）に対応し、`Performer Portable UI` とも自動同期します。
- **Error Detection (Force Launch)**: `Ignore Threshold` / `Ignore Performer Error` および有効期間（`Once` / `Always`）を設定できます。

### 4.2 演者用携帯 UI (`SSSPerformerUIController` & `SSSPerformerTrigger`)
1. **UIでロード開始**: `Performer Portable UI` の `StandbyPanel`（またはメインUI）で演出を選択すると即座にロードが開始されます。
2. **トリガー持ち出しと状態色連動**:
   - トリガーは **Loading中およびLoadedStandby中も把持可能** です。
   - トリガーの発光色はメインUIのステータス色と完全連動します：
     - **赤 (`#E74C3C`)**: 閾値未達または演者エラー（発火不可）
     - **オレンジ (`#E67E22`)**: 閾値到達済み・100%未達（通常時は発火不可）
     - **緑 (`#2E9E5B`)**: 全員ロード完了 / Ready（トリガーを引くと `PLAY` 発火してホルスターへ帰還）
   - **例外（Error Handling連動）**: `Ignore Threshold` や `Ignore Performer Error` が有効な場合、上書き後の条件を満たした時点でトリガーが **緑** になり、トリガーでの強制発火が可能になります。

---

## 5. Editor 拡張の設計方針（非破壊バインド専用）
- `StageSyncSystem_Editor.cs` は **UIオブジェクトの自動生成やレイアウト・RectTransform・見た目の上書きを一切行いません**。
- **Reference-First バインド**: `SSSUIController`・`SSSRuntimeManualSorter`・`SSSPerformerUIController` 等に既に結線されている参照を最優先で維持し、名前変更や階層移動を行っても参照が外れない設計です（未結線時のみ既定パスで補完）。
- `ManualSortDrawer` の `Content` に `SortItem_*` が 0 件の初期状態では、Edit モード時にのみ初期テンプレート（`SortItem_0`〜）を生成して演出一覧を結線します。
- ワールドビルド中（`BuildPipeline.isBuildingPlayer == true`）の `OnProcessScene` では `AddUdonSharpComponent` や `SortItem_*` の生成・破棄を行わず、一時ビルドシーン破棄後の `UdonSharpEditorUtility.RunBehaviourSetup` `delayCall` による `MissingReferenceException` を防止します。
- ドメインリロード時の自動シーン保存も行いません。手動で再結線したい場合はメニュー `Tools/Stage Sync System/Rebind UI References (No Layout Changes)` を使用してください。

---

## 6. 自動テスト & ランタイム検証
- **Editor 自動テスト**: `Tools/Stage Sync System/Run Automated Verification Tests`
  - `SSSCore` の `Update()` 不在、Load/Play 分離 API、IwaSync 契約（`Pause()` 契約・`EnsureNonOwnerIwaSyncLoad`・リトライ余裕・`clockTime` 復元・`SSSIwaSyncBridge` API）、YamaPlayer 1st-Load / `IsVideoPlayerLoadedForStandby` 修正、UnityVideoPlayer フォールバック & ランタイム URL オーバーライド、ビルド時 `BuildPipeline.isBuildingPlayer` / `SyncDirectionSW` ガード、Editor 非破壊ポリシー、3-Beacon アルゴリズム、Trigger 状態マシン＆Force Launch 例外ルール、RuntimeSuite ログ出力、シーン結線を自動検証します。
- **オプトイン UI 追加ツール**: `Tools/Stage Sync System/Add Minimal URL Override & Fallback UI (Opt-In)`
  - デフォルト UI のシンプルさを維持したまま、折りたたみ式のランタイム URL 入力バーと UnityVideoPlayer フォールバックトグルを追加します（自動実行は行いません）。
  - 既存の `UrlOverrideBar` を最新デザイン（`PlaybackControls` 上配置・閉じるボタン・URL 常時表示）へ更新する場合は `Tools/Stage Sync System/Upgrade URL Override Bar Design (Opt-In)` を使用します。
- **遅延最適化シミュレーション**: `Tools/Stage Sync System/Run Delay Optimization Simulation`
- **ランタイム検証スイート**: `Tools/Stage Sync System/Create Runtime Verification Suite in Scene`
  - `SSSRuntimeVerificationSuite` をシーンへ配置し、VRChat実機上で `ZeroPlaybackPing`・`PostStageRecalc`・`PerformerExcludedFromAutoBeacon`・`ForcedPerformerSlot0AppliedAndRestored`・各フェーズの最大フレーム時間（>33msヒッチ回数）を `[SSS-RT-SUMMARY]` として出力します。
- **オフライン実コンパイル & ログ検証ツール**:
  - `tools/verify_unity_compile.ps1`: Unity 同梱 Roslyn (`csc.dll`) を用いた Runtime / Editor / 4定義マトリクス実コンパイルおよび UdonSharp 静的ガードを一括検証します。
  - `tools/parse_unity_editor_log.ps1`: Unity `Editor.log` 末尾のコンパイル結果・エラー・例外を抽出します。


---

## 1.2 Editor スクリプト分割構成と検証ツール (`v3.0/Editor/`・`Test/`・`tools/`)

- **利用者向け・ビルド・基盤 (`v3.0/Editor/`)**:
  - `Setup/`: `DirectionControllerEditor.cs`, `DirectionListSync.cs`, `UiWiring.cs`, `PerformerPortableUiWiring.cs`, `ManualSortWiring.cs`, `VideoPlayerDefineManager.cs`, `RebindMenu.cs`
  - `Build/`: `StageSyncBuildProcess.cs` (`IProcessSceneWithReport`, `callbackOrder => -20`)
  - `Shared/`: `HierarchyFindUtility.cs`, `SerializedAssignUtility.cs`, `UiEventWiringUtility.cs`, `ProgramAssetUtility.cs`
  - `Maintenance/`: `AssetHealthMaintenance.cs`, `VrcSdkUploadRecovery.cs`
- **開発者向けテスト・測定 (`Test/` — 配布パッケージから除外可能)**:
  - `Test/Editor/`: `AutomatedVerificationTests.cs`, `DelaySimulation.cs`, `ReportWindow.cs`, `TestCanvasSetupUtility.cs`, `RuntimeVerificationSetup.cs`, `DelayMeasurementSetup.cs`
  - `Test/Runtime/`: `SSSDelayDebugMonitor.cs/.asset`, `SSSRuntimeVerificationSuite.cs/.asset`
- **検証スクリプト (`tools/`)**:
  - `tools/verify_unity_compile.ps1`: Runtime / Editor Roslyn コンパイル、4-define マトリクス、UdonSharp 静的規約、Editor 非破壊規約、配布境界分離の計 14 項目を検証します。

---

## 4. v3.0 追加機能（URL Override・Fallback・構造化ログ）

- **Minimal URL Override / Video Fallback**: 演者・運営が再生前に一時的な動画 URL を上書き（Default / Custom）またはフォールバック再生できる UI 結線を追加しました。
- **Beacon Assignment**: 代表 3 名のビーコン割当と Slot 表示の整合性を維持します。
- **構造化ログ (`SSSCore.EnableStructuredLog`)**: `SSSCore` の `EnableStructuredLog` を有効化すると、`[SSS][Event]` 形式で状態遷移・セッション・遅延計測イベントを出力します（デフォルト無効）。

---

## 7. v3.0 移行・互換性ポリシー

- 既存の `v2.0.1/` シーン・Prefab 配置を維持したまま、外部挙動を保って内部構造を整理しています。
- ネットワーク同期の不変条件（`[UdonSynced]` Owner-Only 書き込み原則と現行例外）は `AGENTS.md` §2.1 を正本とします。
