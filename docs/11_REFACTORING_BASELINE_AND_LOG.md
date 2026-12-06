# 11. Stage Sync System v3.0 リファクタリング ベースライン計測・実施記録

> **ブランチ**: `v3.0`（基準コミット: `69051d8` / マージコミット: `7e33a46`）
> **機能凍結宣言**: 本リファクタリング期間中は新機能追加を凍結し、外部挙動を変えない構造整理・観測基盤・テスト整備のみを実施する（緊急バグ修正は別ブランチへ切り分け）。

---

## 1. 基準環境（Phase 0 確定）

- **Unity**: `2022.3.22f1`
- **VRChat Worlds SDK**: `com.vrchat.worlds` `3.10.5` (`com.vrchat.base` `3.10.5`)
- **YamaPlayer**: `net.kwxxw.yama-stream` `1.5.19`
- **UdonSharp**: `1.x`

---

## 2. Phase 0 ベースライン計測

### 2.1 Udon プログラムサイズ（`.asset`）

| スクリプト | `.asset` サイズ | 備考 |
| :--- | ---: | :--- |
| `v2.0.1/Script/SSSUIController.asset` | 138,770 B (135.5 KB) | 最大 |
| `v2.0.1/Script/SSSCore.asset` | 93,039 B (90.9 KB) | |
| `v2.0.1/Script/SSSPerformerUIController.asset` | 83,326 B (81.4 KB) | |
| `v2.0.1/Script/SSSRuntimeManualSorter.asset` | 28,987 B (28.3 KB) | |
| `Runtime Test/Script/SSSRuntimeVerificationSuite.asset` | 19,496 B (19.0 KB) | 開発専用 |
| `v2.0.1/Script/SSSManualSortItem.asset` | 15,731 B (15.4 KB) | |
| `Debug Monitor/Script/SSSDelayDebugMonitor.asset` | 15,505 B (15.1 KB) | 開発専用 |
| `v2.0.1/Script/SSSPerformerTrigger.asset` | 14,727 B (14.4 KB) | |
| `v2.0.1/Script/UIOperatorChecker.asset` | 12,920 B (12.6 KB) | |
| `v2.0.1/Script/SSSIwaSyncBridge.asset` | 7,647 B (7.5 KB) | |
| `v2.0.1/Script/DirectionObject.asset` | 6,298 B (6.2 KB) | |
| `v2.0.1/Script/DirectionController.asset` | 5,901 B (5.8 KB) | |
| `v2.0.1/Script/SSSPerformerProximityChecker.asset` | 4,923 B (4.8 KB) | |
| `v2.0.1/Script/SSSYamaBridge.asset` | 4,318 B (4.2 KB) | |
| `v2.0.1/Script/DirectionSwitch.asset` | 4,291 B (4.2 KB) | |
| `v2.0.1/Script/PerformerChecker.asset` | 2,984 B (2.9 KB) | |
| **合計（16 ファイル）** | **458,863 B (448.1 KB)** | |

### 2.2 Prefab / Scene / パッケージサイズ

| 対象 | サイズ |
| :--- | ---: |
| `v2.0.1/Demo Direction/Timing Test/TimeLine and Animation/Timing Test.playable` | 15,742,370 B (15,373.4 KB) |
| `v2.0.1/Stage Sync System.prefab` | 1,412,488 B (1,379.4 KB) |
| `Assets/Scenes/Main_YamaPlayer.unity` | 371,773 B (363.1 KB) |
| `Assets/Scenes/Main_IwaSync.unity` | 278,209 B (271.7 KB) |
| `v2.0.1/Sample Directions.prefab` | 37,219 B (36.3 KB) |
| **`v2.0.1/` 合計** | **18.92 MB** |
| **`Stage Sync System/` 全体合計** | **19.00 MB** |

### 2.3 `[UdonSynced]` 変数と `RequestSerialization()`

- **`SSSCore.cs`**（`[UdonSynced]` 13 個、`RequestSerialization()` 20 箇所）:
  - `int _playingObjectIndex` (4B), `bool _isWaitingForReady` (1B), `bool _isLoadedStandby` (1B), `bool _isStagePlaying` (1B), `int _playbackSessionId` (4B), `int _stageStartServerTime` (4B), `bool _stageStartedInFallback` (1B), `int _beaconPlayerId0..2` (12B), `bool _useUnityVideoPlayerForSession` (1B), `int[] _overrideUrlIndices` (可変), `VRCUrl[] _overrideUrlValues` (可変)
- **`SSSUIController.cs`**（`[UdonSynced]` 16 個、`RequestSerialization()` 17 箇所）:
  - `int _syncedReadyCount` (4B), `int _syncedTotalCount` (4B), `int _syncedLoadColorState` (4B), `int _syncedPerformerStatus` (4B), `int _syncedSortMode` (4B), `string _syncedManualOrderPacked` (可変), `bool _syncedIgnoreThreshold` (1B), `bool _syncedIgnorePerformerError` (1B), `bool _syncedForceLaunchAlways` (1B), `bool _syncedForceFallbackDelay` (1B), `bool _syncedIsFallbackDelay` (1B), `int _syncedBeaconId0..2` (12B), `bool _syncedAutoUnityFallback` (1B), `bool _syncedForceUnityVideoPlayer` (1B)

---

## 3. Phase 2 / Phase 3 技術判断記録

### 3.1 `Timing Test.playable`（15.4 MB）肥大化の原因
- **原因**: 6,609 個の `MonoBehaviour` ブロック（内 `ControlPlayableAsset(Clone)...` が約 6,601 個、計 607,479 行、13,202 個の `m_Curve`）が埋め込まれており、パッケージ容量（19.00 MB）の **80% 以上** を占めている。
- **方針**: テスト用デモアセットのため、配布パッケージ（`.unitypackage`）エクスポート時は `Demo Direction/` または `Timing Test.playable` の軽量版差し替え／分離を推奨する。

### 3.2 `SSSPerformerProximityChecker` / `UIOperatorChecker` のコライダー判定
- 両者の `IsLocalPlayerInsideCollider` は約 12 行の軽量ローカル判定であり、共通化のために別 `UdonSharpBehaviour` 参照を持たせると Udon プログラム間通信コストとシリアライズ参照が増えるため、現状維持とする。

---

## 4. Before / After 比較（Phase 4 で記入）

- **Phase 4 完了時点の実測値**:
  - `SSSCore.cs`: 3,647 行
  - `SSSUIController.cs`: 2,309 行
  - `SSSPerformerUIController.cs`: 1,677 行
  - `StageSyncSystem_Editor.cs`: 750 行（他 3 ファイルへ責務分割: `SSSEditor_DirectionSync.cs` / `SSSEditor_UIBinding.cs` / `SSSEditor_BuildPipeline.cs`）
- **静的検証 (`tools\verify_unity_compile.ps1`)**: `13 Passed, 0 Failed`（終了コード 0）
- **残作業（Unity Editor / 実機確認）**:
  1. `Tools > Stage Sync System > Maintenance > Check Prefab & Scene Health` の実行
  2. `Tools > Stage Sync System > Run Automated Verification Tests` の実行
  3. `docs/12_V3_SMOKE_TEST_CHECKLIST.md` に基づく 1P/2P/3P スモークテストの実施
