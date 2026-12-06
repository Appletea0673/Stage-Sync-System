# Stage Sync System v2.0.1 手動テストチェックリスト

  

v2.0.1 の修正・改善項目（IwaSync再生直後漏れ修正、Load/Play分離、メインUI停止ボタン、負荷押し付けビーコン3名指定、上映時処理0）に対する手動確認チェックリストです。

  

---

  

## 0. 事前準備（Unity Editor）

- [ ] `Tools/Stage Sync System/Run Automated Verification Tests` を実行し、Console で **Failed = 0** であることを確認する。

※Failedが2で、私の確認できる範囲にまとまったログが出力されていないので、フィードバックを渡すようにまとまったログの出力とコピペ機能も必要かと
分割されて出ていたエラーは以下の通り。
[SSS-Test][FAIL] Beacon Designation Case B (Slot0=2, P4=Slot2) 
[SSS-Test][FAIL] Beacon Designation Case B (Slot0=2, P3=Slot1) 

- [x] `Tools/Stage Sync System/Run Delay Optimization Simulation` を実行し、シミュレーション結果が Console に出力されることを確認する。
※上記同様にまとまったログを出力してほしい

- [ ] シーン上の `Stage Sync System` Inspector を開き、エラーや警告が出ていないことを確認する。

  

---

  

## 1. IwaSync「再生直後に流れる現象」の修正確認

- [x] **Owner低速回線シミュレーション / 実機複数人**: IwaSync3 を使用し、演出ロードを開始した直後、非Owner（観客）側で**直前の動画が流れず、ミュート・0秒地点で確実に停止待機**していること。

- [x] **音漏れなし**: ロード待機中〜`LoadedStandby` 中に動画音声が一切聞こえないこと。

  

---

  

## 2. 動画の Load と Play の分離

- [x] **Main UI**: プレイリストの演出ボタンを押すと `Loading` → 全員完了後 **自動再生せず `Ready to Play : <演出名>` (`LoadedStandby`)** で待機すること。

- [ ] **Main UI `PLAY` 押下**: `LoadedStandby` 状態で緑色の `PLAY` ボタンを押すと、全員同時に0秒（演者はオフセット位置）から再生・Timeline演出が開始すること。
※Iwasyncにて、1回目の再生ではほぼ全員に高負荷がかかり、再生されずそのまま終了。2回目の再生では高負荷がかかった後に再生された。YamaPlayerでは高負荷がかかるだけで何回再生を使用としても再生されなかった。
→ Error Detectionが作動した可能性もあるのでログを確認すること。

- [ ] **Force Play（ロード中）**: ロード完了前に `FORCE PLAY` を押した場合、Owner準備完了済みなら即座に、URL解決中なら完了直後（最大3.5秒フォールバック）に必ず上演開始すること（無反応にならないこと）。

※FORCE PLAYを押す前に再生されず停止した

- [ ] **Performer Portable UI & 子機Trigger**: `LoadedStandby` 中に親機の `PLAY NOW` ボタン、または壇上に持ち込んだ子機トリガー (`Use`) で任意タイミングに上演開始できること。

※未検証

---

  

## 3. メインUI 停止ボタン

- [x] **Idle時**: `PLAY` / `STOP` ボタンがともに無効（グレーアウト）であること。

- [x] **Loading / LoadedStandby時**: `CANCEL` / `STOP` ボタンを押すと全員のロード・待機が中止され `Idle` に戻ること。

- [x] **Playing時**: `STOP` ボタンを押すと再生中の動画とTimelineが即座に全員停止し、`Idle` に戻ること。

- [x] **UIOperatorChecker連動**: 操作エリア外からは `PLAY` / `STOP` ボタンが押せないこと。

  

---

  

## 4. 負荷を押し付ける人（ビーコン3名指定 & Slot 1強制演者モード）

- [ ] **UIデザイン維持**: `Settings > Delay Calculation` 下部に既存レイアウトを崩さず `Beacon Assignment` セクションが表示されていること。

※私が手動で調整したUIが勝手にEditorに修正された

- [ ] **80人対応ページング**: `< Prev` / `Next >` および `Self` / `Reset` / `Refresh` / 各スロット `Clear` が正常に動作すること。
※デバッグは5人で実施したためページング機能は未確認。Clearも未確認。割り当ては確認。Refreshはどういった機能？


- [ ] **Slot 1 強制演者モード**: Slot 1 に指定されたプレイヤーが、演者エリア外にいても上演開始時に**強制的に演者モード（演者タイムゾーン・返しオブジェクト有効）**になり、上演終了後に元の観客状態に戻ること。
※確認が難しい。ランタイムテストでログを出力し、確認するチェックも入れること。

- [ ] **実演者除外**: Slot 1 が指定されている状態で Slot 2/3 が `Auto` の場合、実際の演者にはビーコン負荷が割り当てられないこと。
※ビーコン負荷かは定かではないが、ビーコンを設定したPlayer以外にも高負荷がかかった。ランタイムテストで原因を特定できるようにすること。

- [ ] **途中退室フォールバック**: 指定されたビーコンプレイヤーが退室した場合、残存メンバーで自動補完されること。
※未確認

- [ ] **上演中ロック**: ロード中〜上演中はビーコン割り当て変更ができないこと。
※未確認
  

---

  

## 5. 上映時処理0（ゼロ・オーバーヘッド）

- [ ] **上演中のPingゼロ**: 上演開始後、新規プレイヤーが途中参加・退室しても、上演終了まで遅延再計測Pingが送信されないこと。
※私が確認することはできないため、ランタイムテストのログで確認すること

- [ ] **上演終了後の再計測**: 上演終了後（`OnStagePlaybackEnded`）に保留されていた遅延再計測が実行されること。
※私が確認することはできないため、ランタイムテストのログで確認すること

- [ ] **フレーム負荷**: 上演中の `SSSCore` に毎フレーム処理（`Update`）が存在せず、演者の開始直後の硬直が軽減されていること。
※原因がビーコン負荷かは定かではないが、ビーコンを設定したPlayer以外にも高負荷がかかった。ランタイムテストで原因を特定できるようにすること。

- 気になった点
	- Editor操作時、Build時に以下のエラーが出ている点
```
MissingReferenceException: The object of type 'UdonBehaviour' has been destroyed but you are still trying to access it.
Your script should either check if it is null or you should not destroy the object.
UdonSharpEditor.UdonSharpEditorUtility+<>c__DisplayClass35_0.<RunBehaviourSetup>b__0 () (at ./Packages/com.vrchat.worlds/Integrations/UdonSharp/Editor/UdonSharpEditorUtility.cs:931)
UnityEditor.EditorApplication.Internal_CallDelayFunctions () (at <80a8ce1980c648dca8e68f0d8aa3b930>:0)
```

- 修正が一部上手くいっていない様子なので、docs/下のレポート等を参考に仕組みを把握したうえで修正、改善に取り組んでください
- 再生時に負荷を押し付けられるPlayer以外にもに高負荷がかかり、画面が一瞬硬直する問題
  → 後述するランタイムテストシステムで原因を特定、検証できるようにすること
- YamaPlayerで再生に失敗する問題
- ランタイム上で動作するテストの実装
	- 遅延計算最適化はdocs\v2.0.1 Delay Calculation Optimization Test Plan.mdの設計、バグ等の確認については別の設計書とその実装というように、システムを分けて用意してください
- 私が手動でテストできない(あるいは困難な)項目も本チェックリストに記載されているため、あくまで手動テストが可能なタスクに絞ること。それいがいはすべて自動テストシステムがやること。

以上の詳細についてはVRChatのログを参照してください。
ログが出力される仕様ではない場合、詳細なログを出力するシステム計画をドキュメントに明記し、実装してください。