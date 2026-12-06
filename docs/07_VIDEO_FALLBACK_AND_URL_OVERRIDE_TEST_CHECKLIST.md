# 07. Stage Sync System v2.0.1 手動テストチェックリスト（V6：ビルド時 UI エラー修正・UnityVideoPlayer フォールバック＆ランタイム URL オーバーライド）

本チェックリストは、前回（No.5 / `05_YAMAPLAYER_BUG_FIX.md`）までに合格済みの項目を除外し、**ビルド時 UI 再構築エラーの修正、AVPro → UnityVideoPlayer フォールバック機能、および折りたたみ式ランタイム URL オーバーライド機能** のみをまとめた確認用リストです。

---

## 1. EditMode 自動テスト

- [ ] **T7-01 EditMode 自動テスト全件パス (`SSSAutomatedTestRunner`)**:
  * Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` を実行し、新規追加の回帰テスト（`Build UI Fix: StageSyncSystem_Editor uses Prefab-safe SyncDirectionSW`, `UnityPlayer Fallback: ...`, `Runtime URL Override: ...`）を含む全項目が `0 Failed` でパスすること。
※[FAIL] IwaSync Fix: Iwasync_core.Pause() called immediately after PlayURL

---

## 2. ビルド時 UI エラー修正 & オプトイン UI 確認（Unity Editor）

- [x] **T7-02 ワールドビルド時 UI 系エラー解消確認**:
  * `Main_YamaPlayer` / `Main_IwaSync` でワールドビルドを実行した際、Console に Prefab インスタンス破壊や UI 結線由来の **エラーが発生しない** こと。
- [x] **T7-03 オプトイン UI のシンプルさ & 折りたたみ確認**:
  * Unity メニュー `Tools > Stage Sync System > Add Minimal URL Override & Fallback UI (Opt-In)` を実行（または手動配置）した際、初期状態では `UrlOverrideBar` が折りたたまれており、`URL` ボタン押下で展開・再押下で格納できること。

---

## 3. VRChat 実機確認（UnityVideoPlayer フォールバック & URL オーバーライド）

- [x] **T7-04 AVPro → UnityVideoPlayer フォールバック動作確認**:
  * `Settings Menu > Error Detection` の `Force UnityVideoPlayer` を ON（または AVPro で `PlayerError` 連続発生時）にしてロードした際、`[SSS-Lifecycle] UnityVideoPlayerFallback` が出力され、YamaPlayer / iwaSync3 の両方で UnityVideoPlayer モードに切り替わって同期再生できること。
- [x] **T7-05 ランタイム URL オーバーライド動作確認**:
  * `URL` ボタンを押してバーを展開し、`<` / `>` で対象演出を選択して別サーバー解決済み URL を `VRCUrlInputField` に入力した際、対象表記が `[Custom]` に切り替わり、その URL でロード・同期再生できること。
  * `Reset` ボタン押下で `[Default]` に戻り、元の `DirectionObject.videoURL` で再生されること。

---

## 気になった点（任意）

- Manual Sortのオプションが動作していない点
	- UI上に演出リストが表示されない状態になっていた
- UIを調整した結果、エラーが出た点
	- エラー自体の修正と仕組みの修正を要求
	- UIの名前や位置関係を変えても参照が外れないようにすること

---

## テスト実施記録

| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 5` | |
