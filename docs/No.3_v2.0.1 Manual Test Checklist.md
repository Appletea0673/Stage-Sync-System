# No.3 Stage Sync System v2.0.1 手動テストチェックリスト

`No.1` でのフィードバックを受け、**人間が手動操作・目視で確認可能な項目のみ**に厳選したチェックリストです。  
内部ロジック・上演中Pingゼロ・ヒッチ計測・ビーコン自動除外等は、Editor自動テストおよび `SSSRuntimeVerificationSuite` のサマリー確認に集約しています。

---

## 0. Unity Editor 自動テスト・環境確認
- [x] `Tools/Stage Sync System/Run Automated Verification Tests` を実行し、専用レポートウィンドウ上で **Failed = 0** であること（`Copy Report to Clipboard` ボタンでコピー可能）。
- [x] `Tools/Stage Sync System/Run Delay Optimization Simulation` を実行し、レポートウィンドウに結果が出力されること。
- [x] シーンビルド・Play時に `UdonSharpEditorUtility.RunBehaviourSetup` の `MissingReferenceException` が出ないこと。
- [ ] （UI手動調整を行っている場合）Inspector操作やビルド後も、手動調整した `PlaybackControls` / `BeaconAssignmentSection` の位置・サイズが勝手にリセットされないこと。
※されます。もう作業を戻されたくないのでやりませんが、SSSの演出更新が走った際に勝手に戻ります。Play中も戻っています。対策として、EditorからUIを生成するのではなく、既にPrefab内にあるUIを使うようにしてください。仮に新しいUIの実装を依頼した場合も、一度Prefab内に生成したらEditorからの生成はしないようにしてください。

---

## 1. 動画プレイヤー基本動作（IwaSync3 / YamaPlayer 両方）
- [x] **IwaSync3**: 演出ボタン押下後、ロード完了まで音声・映像が流れず `Ready to Play` (`LoadedStandby`) で待機し、`PLAY` 押下で全員同時に再生開始すること。
- [ ] **YamaPlayer**: 演出ボタン押下後、非Owner（観客）側も含めロード完了して `Ready to Play` で待機し、`PLAY` 押下で全員同時に再生開始すること（1回目から再生成功すること）。
※Logを見ないと原因はなんとも言えませんが、かなり高い確率で読み込みに失敗しています。各動画の1回目の読み込みはすべて失敗していました。

- [x] **Force Play（ロード中）**: ロード完了前に `FORCE PLAY` を押した場合、無反応にならずそのまま上演開始すること。
- [x] **Performer Portable UI & 子機Trigger**: `LoadedStandby` 中に親機の `PLAY NOW` ボタン、または子機トリガー (`Use`) で任意タイミングに上演開始できること。

---

## 2. メインUI 停止ボタン・操作保護
- [x] **Idle / Loading / Ready / Playing 各状態**: 状態に応じて `PLAY` / `FORCE PLAY` / `PLAYING` と `STOP` / `CANCEL` が切り替わり、押下時に期待通り停止すること。
- [x] **UIOperatorChecker連動**: 操作エリア外からは `PLAY` / `STOP` ボタンが押せないこと。

---

## 3. ビーコン3名指定 UI（Settings > Delay Calculation）
> **補足 (`Refresh` ボタンの役割)**: プレイヤーの途中入室・退室直後などに、8行ページングリストのプレイヤー一覧・表示名・現在スロット割り当て表示を最新状態へ手動再取得・再描画するためのボタンです。

- [x] **割り当て操作**: Slot 1〜3 を選択し、プレイヤー行クリック / `Self` / `Clear` / `Reset` / `Refresh` が正常に動作すること。
- [x] **上演中ロック**: ロード中〜上演中はスロット割り当て変更・Clear・Reset が操作不可になること。

---

## 4. ランタイム自動検証スイート結果確認（`SSSRuntimeVerificationSuite`）
- [ ] `Tools/Stage Sync System/Create Runtime Verification Suite in Scene` を配置したテストワールドで1曲上演（および上演中の途中入退室）を行い、`output_log.txt` またはワールドCanvasの `[SSS-RT-SUMMARY]` にて以下を確認：
  - `ZeroPlaybackPing: PASS`
  - `PostStageRecalc: PASS`
  - `PerformerExcludedFromAutoBeacon: PASS`
  - `ForcedPerformerSlot0AppliedAndRestored: PASS`
  - `[HITCH]` の各フェーズ最大フレーム時間に異常なスパイクがないこと

※そもそもCreate Runtime Verification Suite in Sceneで生成されたオブジェクトのScriptが機能していません。

- 気になった点
	- 実装後に自動でテストして分かる不具合が大量に残っている問題
		- 基本的に試行ごとにPDCAサイクルを回してデバッグ・テストを終わらせた状態で結果を報告するように努めること
		- 自動テストの利用は**非常に重要**なので、**常に徹底的なテスト**を心がけること
	- Performer Portable UIの再生トリガが意味を成していない
		- 現在の仕様はトリガをインタラクトして読み込み、UIで再生だが、それだと手元からトリガするように実装した意味を成していない
		- UIを操作して選択した演出を読み込ませる
			- 閾値以下の人数しか読み込めていない場合はトリガの色が赤色になり、閾値以上の人数が読み込めた場合にオレンジ色、全員読み込めた際に緑色に変化し、緑色の状態でトリガを押した際に再生が始まるようにする
				- エラーハンドリングの設定を変更していた場合はこの限りではない
			- 色はメインUIのステータス色に用いられている色と同一にすること
	- 事前知識不足
		- 改めて、docs\DOCUMENTATION.mdを熟読しコンテキストを理解すること。もし、現在のシステムと齟齬がある部分があれば、ドキュメントを最新の状態に更新すること