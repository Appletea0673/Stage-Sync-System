# No.2 Stage Sync System v2.0.1 ランタイム自動検証・負荷原因特定テストシステム設計書

**作成日：** 2026年12月4日  
**関連ファイル：**
- ランタイム本体：`Assets/Appletea's Item/Stage Sync System/Runtime Test/Script/SSSRuntimeVerificationSuite.cs`
- Editor配置メニュー：`Assets/Appletea's Item/Stage Sync System/Runtime Test/Editor/SSSRuntimeVerificationSuite_Editor.cs`

---

## 1. 設計方針（遅延最適化テストとの完全分離）

- 遅延計算アルゴリズムの精度評価は [v2.0.1 Delay Calculation Optimization Test Plan.md](./v2.0.1%20Delay%20Calculation%20Optimization%20Test%20Plan.md)（`SSSDelayDebugMonitor.cs`）が担当する。
- 本システムは**バグ検証（上演時処理0・Slot 1強制演者・実演者除外・Abort原因）およびフレーム硬直（ヒッチ）原因特定**に特化した独立システムであり、`SSSCore` への片方向参照のみで動作する（本番ビルド時は GameObject ごと削除可能）。

---

## 2. 配置・実行手順

1. Unity メニュー **`Tools/Stage Sync System/Create Runtime Verification Suite in Scene`** を実行し、シーンへ `SSS Runtime Verification Suite` を配置する。
2. VRChat 実機（または複数クライアントテスト）で演出の Load → Play → 終了（または Abort）を実施する。
3. 上演終了時に自動で `output_log.txt` およびワールド空間 Canvas へ `[SSS-RT-SUMMARY]` が出力される。

---

## 3. 自動アサーション項目と判定基準

| 項目 | 検証内容 | 合格基準 |
| :--- | :--- | :--- |
| **ZeroPlaybackPing** | 上演中 (`_isStagePlaying == true`) に遅延Ping RPC (`NetReceiveLatencyPing` / `Record`) が処理されないこと | `PlaybackLatencyRpcCount == 0` |
| **PostStageRecalc** | 上演中に他プレイヤーが入室・退室した場合、上演終了後に保留された再計測が実行されること | `PostStageLatencyRecalcCount > 0` |
| **PerformerExcludedFromAutoBeacon** | Slot 1 指定時、エリア内の実演者が空きビーコン枠へ自動選出されないこと | `LocalBeaconIndex >= 3` |
| **ForcedPerformerSlot0AppliedAndRestored** | Slot 1 指定プレイヤーがエリア外でも上演中のみ演者モードになり、終了後観客へ戻ること | 上演中 `IsPerformer == true` / 終了後復帰 |
| **HITCH プロファイラ** | `Loading` / `LoadedStandby` / `Playing開始0.5s` / `Playing定常` の各フェーズで最大フレーム時間(ms)と `>33.3ms` スパイク回数を計測 | どのフェーズで硬直が発生したかを数値特定 |
| **TRACE** | 予期せぬ中止や再生失敗時に `LastAbortReason` と `LastVideoErrorSummary` を記録 | `[SSS-Lifecycle]` ログと突合可能 |
