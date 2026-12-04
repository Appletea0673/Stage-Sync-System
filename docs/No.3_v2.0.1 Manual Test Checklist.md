# No.3 Stage Sync System v2.0.1 手動テストチェックリスト

`No.1` でのフィードバックを受け、**人間が手動操作・目視で確認可能な項目のみ**に厳選したチェックリストです。  
内部ロジック・上演中Pingゼロ・ヒッチ計測・ビーコン自動除外等は、Editor自動テストおよび `SSSRuntimeVerificationSuite` のサマリー確認に集約しています。

---

## 0. Unity Editor 自動テスト・環境確認
- [ ] `Tools/Stage Sync System/Run Automated Verification Tests` を実行し、専用レポートウィンドウ上で **Failed = 0** であること（`Copy Report to Clipboard` ボタンでコピー可能）。
- [ ] `Tools/Stage Sync System/Run Delay Optimization Simulation` を実行し、レポートウィンドウに結果が出力されること。
- [ ] シーンビルド・Play時に `UdonSharpEditorUtility.RunBehaviourSetup` の `MissingReferenceException` が出ないこと。
- [ ] （UI手動調整を行っている場合）Inspector操作やビルド後も、手動調整した `PlaybackControls` / `BeaconAssignmentSection` の位置・サイズが勝手にリセットされないこと。

---

## 1. 動画プレイヤー基本動作（IwaSync3 / YamaPlayer 両方）
- [ ] **IwaSync3**: 演出ボタン押下後、ロード完了まで音声・映像が流れず `Ready to Play` (`LoadedStandby`) で待機し、`PLAY` 押下で全員同時に再生開始すること。
- [ ] **YamaPlayer**: 演出ボタン押下後、非Owner（観客）側も含めロード完了して `Ready to Play` で待機し、`PLAY` 押下で全員同時に再生開始すること（1回目から再生成功すること）。
- [ ] **Force Play（ロード中）**: ロード完了前に `FORCE PLAY` を押した場合、無反応にならずそのまま上演開始すること。
- [ ] **Performer Portable UI & 子機Trigger**: `LoadedStandby` 中に親機の `PLAY NOW` ボタン、または子機トリガー (`Use`) で任意タイミングに上演開始できること。

---

## 2. メインUI 停止ボタン・操作保護
- [ ] **Idle / Loading / Ready / Playing 各状態**: 状態に応じて `PLAY` / `FORCE PLAY` / `PLAYING` と `STOP` / `CANCEL` が切り替わり、押下時に期待通り停止すること。
- [ ] **UIOperatorChecker連動**: 操作エリア外からは `PLAY` / `STOP` ボタンが押せないこと。

---

## 3. ビーコン3名指定 UI（Settings > Delay Calculation）
> **補足 (`Refresh` ボタンの役割)**: プレイヤーの途中入室・退室直後などに、8行ページングリストのプレイヤー一覧・表示名・現在スロット割り当て表示を最新状態へ手動再取得・再描画するためのボタンです。

- [ ] **割り当て操作**: Slot 1〜3 を選択し、プレイヤー行クリック / `Self` / `Clear` / `Reset` / `Refresh` が正常に動作すること。
- [ ] **上演中ロック**: ロード中〜上演中はスロット割り当て変更・Clear・Reset が操作不可になること。

---

## 4. ランタイム自動検証スイート結果確認（`SSSRuntimeVerificationSuite`）
- [ ] `Tools/Stage Sync System/Create Runtime Verification Suite in Scene` を配置したテストワールドで1曲上演（および上演中の途中入退室）を行い、`output_log.txt` またはワールドCanvasの `[SSS-RT-SUMMARY]` にて以下を確認：
  - `ZeroPlaybackPing: PASS`
  - `PostStageRecalc: PASS`
  - `PerformerExcludedFromAutoBeacon: PASS`
  - `ForcedPerformerSlot0AppliedAndRestored: PASS`
  - `[HITCH]` の各フェーズ最大フレーム時間に異常なスパイクがないこと
