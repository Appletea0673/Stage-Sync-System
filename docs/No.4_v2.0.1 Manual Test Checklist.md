# No.4 v2.0.1 手動テストチェックリスト

  

自動テスト（`SSSAutomatedTestRunner`）およびランタイム自動検証（`SSSRuntimeVerificationSuite`）でカバーできない、**人間が目視・操作で確認する項目のみ**を記載しています。

  

---

  

## 1. Unity Editor 上での確認

- [x] **自動テスト全件 PASS 確認**

  - メニュー `Tools/Stage Sync System/Run Automated Verification Tests` を実行し、`0 Failed` であることを確認する。

- [x] **UI レイアウト非破壊の確認**

  - `PlaybackControls`、`BeaconAssignmentSection`、`Performer Portable UI` のいずれかの RectTransform（位置・サイズ）を手動で少し変更する。

  - `DirectionController` の演出順変更（▲/▼）および Play モードの開始・終了を行う。

  - 手動変更したレイアウトが元の値に上書きされていないことを確認する。

- [x] **Runtime Verification Suite 配置・コンパイル確認**

  - メニュー `Tools/Stage Sync System/Create Runtime Verification Suite in Scene` を実行し、Console に UdonSharp エラーが出ないこと、Play モード時に `[SSS-RT] Ready` が表示されることを確認する。

  ※[SSS-RT] Initialized | Core=Trueは表示された。`[SSS-RT] Ready`は見当たらなかった。

---

  

## 2. VRChat 実機マルチプレイ確認（`Main_YamaPlayer` / `Main_IwaSync` 両ワールドを再ビルド＆アップロード後に実施）

- [ ] **YamaPlayer / iwaSync3 初回ロード＆連続ロード成功率の確認**

  - `Main_YamaPlayer` と `Main_IwaSync` の両方で、複数本の動画（未キャッシュ動画および**同一動画の連続再生**を含む）を選択し、**1回目のロード**でタイムアウトや無限停止にならず `LoadedStandby` へ到達することを確認する。

  - VRChat ログに `[SSS-Lifecycle] BeginLoading` が出力されていることを確認する。
※YamaPlayerのみで発生する問題。1回目で読み込める動画と、そうでない動画があった。それとは別にLoadedにならない不具合があったため後述する。今回のログを使って解決できない場合は解決手段について考察する必要があるため、詳細なレポートをドキュメント形式で用意せよ

- [x] **Performer Portable UI & Trigger 新フローの確認**

  - `Performer Portable UI` の演出ボタンを押した瞬間に動画ロードが開始され、**Trigger が把持可能なまま**であることを確認する。

  - Trigger を手に持ってステージ上へ移動し、ロード進行に応じて Trigger の色が **赤 → オレンジ → 緑**（メインUIと同一色）に変化することを確認する。

  - 赤・オレンジ状態で Trigger を引いても再生されず、手から離れないことを確認する。

  - 緑状態で Trigger を引くと本番再生が開始され、Trigger がホルスターへ自動帰還することを確認する。

- [ ] **Error Handling（Force Launch）例外ルールの確認**

  - `Ignore Threshold` または `Ignore Performer Error` を ON にした状態でロードし、上書き後の条件を満たした時点で Trigger が緑になり、Trigger から発火できることを確認する。
※未確認

- [x] **Runtime Verification Suite サマリー確認**

  - 1曲の Load → Play → Stop 完了後、ワールド内の `SSS Runtime Verification Suite` 表示および VRChat ログの `[SSS-RT-SUMMARY]` で全 `[ASSERT]` が `PASS` であることを確認する。

- 気になった点
	- おそらくYamaPlayerの動画が読み込まれた後もLoadedにならなかった点
		- 待機していると強制終了された
	- Build時(ワールドアップロード時)に以下のエラーが出ている点
```
MissingReferenceException: The object of type 'UdonBehaviour' has been destroyed but you are still trying to access it.
Your script should either check if it is null or you should not destroy the object.
UdonSharpEditor.UdonSharpEditorUtility+<>c__DisplayClass35_0.<RunBehaviourSetup>b__0 () (at ./Packages/com.vrchat.worlds/Integrations/UdonSharp/Editor/UdonSharpEditorUtility.cs:931)
UnityEditor.EditorApplication.Internal_CallDelayFunctions () (at <80a8ce1980c648dca8e68f0d8aa3b930>:0)
```
- Scene切り替え時に以下のエラーが出ている点
```
NullReferenceException: Object reference not set to an instance of an object
VRC.SDK3.Editor.VRCSdkControlPanelWorldBuilder.CreateContentInfoGUI (UnityEngine.UIElements.VisualElement root) (at ./Packages/com.vrchat.worlds/Editor/VRCSDK/SDK3/VRCSdkControlPanelWorldBuilder.cs:1396)
System.Runtime.CompilerServices.AsyncMethodBuilderCore+<>c.<ThrowAsync>b__7_0 (System.Object state) (at <27124aa0e30a41659b903b822b959bc7>:0)
UnityEngine.UnitySynchronizationContext+WorkRequest.Invoke () (at <cb81df0c49c643b1a04d9fc6ccca2433>:0)
UnityEngine.UnitySynchronizationContext.Exec () (at <cb81df0c49c643b1a04d9fc6ccca2433>:0)
UnityEngine.UnitySynchronizationContext.ExecuteTasks () (at <cb81df0c49c643b1a04d9fc6ccca2433>:0)

```
- 