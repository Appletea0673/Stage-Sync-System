# No.5. Stage Sync System v2.0.1 手動テストチェックリスト（V5：YamaPlayer ロード完了判定・ビルド時例外修正＆Force Launch 例外確認）

本チェックリストは、前回（No.4 / V4）までに合格済みの項目を除外し、**YamaPlayer ロード完了時の `LoadedStandby` 遷移修正、ワールドビルド時 `MissingReferenceException` 回避、`[SSS-RT] Ready` Console 出力、および No.4 未確認項目（Force Launch 例外ルール）** のみをまとめた確認用リストです。

※ 前回報告されたシーン切り替え時の `VRCSdkControlPanelWorldBuilder.CreateContentInfoGUI` (`NullReferenceException`) は VRChat SDK3 側の非同期 UI コールバック起因であり、本システム側の変更対象外です。

---

## 1. EditMode 自動テスト

- [x] **T5-01 EditMode 自動テスト全件パス (`SSSAutomatedTestRunner`)**:
  * Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` を実行し、新規追加の回帰テスト（`YamaPlayer Fix: SSSCore has no !IsVideoPlayerPlaying() guard on YamaPlayer`, `YamaPlayer Fix: SSSCore.IsVideoPlayerLoadedForStandby exists`, `Build Fix: StageSyncSystem_Editor guards AddUdonSharpComponent during build`, `Runtime Suite: SSSRuntimeVerificationSuite logs [SSS-RT] Ready in Start()`）を含む全項目が `0 Failed` でパスすること。

---

## 2. 前回不具合の再修正確認（Unity Editor / ビルド）

- [x] **T5-02 Runtime Verification Suite `[SSS-RT] Ready` Console 出力確認**:
  * Play モードを開始した際、Unity Console に `[SSS-RT] Initialized | Core=True` と **`[SSS-RT] Ready (Waiting for stage load...)`** の両方が出力されること。
- [x] **T5-03 ワールドビルド時 `MissingReferenceException` 解消確認**:
  * VRChat SDK Control Panel からワールドビルド（`Main_YamaPlayer` / `Main_IwaSync`）を実行した際、ビルド完了後に `UdonSharpEditorUtility.RunBehaviourSetup` 由来の **`MissingReferenceException` が発生しない** こと。
---

## 3. VRChat 実機確認（YamaPlayer ロード修正・未確認引き継ぎ項目）

- [x] **T5-04 YamaPlayer ロード完了 → `LoadedStandby` 遷移・再生確認**:
  * YamaPlayer シーンで複数演出（未キャッシュ URL、同一動画の連続ロード、1回目 `yt-dlp` エラー後の自動リトライを含む）をロードした際、動画読み込み完了後に 25 秒タイムアウト（`PerformerTimeout`）せず **確実に `LoadedStandby` へ遷移する** こと。

  * VRChat ログに `[SSS-Lifecycle] LoadedStandby` が出力され、Trigger が緑になって再生開始できること。
- [x] **T5-05 Error Handling（Force Launch）例外ルール確認（No.4 引き継ぎ）**:
  * `Ignore Threshold` または `Ignore Performer Error` を ON にしてロードを開始し、待機人数不足または演者エラー発生時でも上書き条件を満たした時点で **Trigger が緑になり、Force Launch で再生開始できる** こと。

---

## 気になった点（任意）
- Build時にUI系がエラーを吐いていた
- 再生エラーに対する対応策
	- VRChatで動画を再生する時間帯によってはAVProだとエラーが出続けて再生できない場合がある
		- UnityVideoPlayerにFallbackする機能を搭載すべき
	- ランタイム上でURLをYoutubeでない別サーバーでURL解決したものに変更できるようにするべき
		- 機能実装のためURL入力フォームを設置するべきだが、UIのシンプルさは維持したデザインとすること

---

## テスト実施記録

| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 5` | |
