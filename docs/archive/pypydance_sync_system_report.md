# VRChat「PyPyDance」同期システムの仕組みと技術的分析

**調査日：** 2026年12月4日  
**対象ワールド：** [PyPyDance](https://vrchat.com/home/world/wrld_f20326da-f1ac-45fc-a062-609723b097b1/info)（制作：pypy / 同期開発協力：Judy氏・Natsumi氏）  
**中核情報源：** [sunika氏 note解説記事（2025年11月16日公開）](https://note.com/sunika/n/na77dc96b1491)および[VRChat公式ドキュメント](https://creators.vrchat.com/worlds/udon/networking/network-components)

## 1. 調査概要と結論：PyPyDanceは「固定遅延＋可変遅延」の自動前倒し補正で同時性を実現する

VRChat上の代表的なダンスワールドである[PyPyDance](https://vrchat.com/home/world/wrld_f20326da-f1ac-45fc-a062-609723b097b1/info)は、異なる国や回線環境のプレイヤーが同時に踊る場合でも、マニュアル設定なしでダンサー同士および観客視点の動きが音楽と極めて高い精度で一致することで知られています。同ワールドのコードは一般公開されていませんが、[sunika氏の解説記事（note、2025年11月16日）](https://note.com/sunika/n/na77dc96b1491)において、製作者のJudy氏（`@JudyWei_VRC`）およびNatsumi氏の協力により核心的な技術仕様が明らかにされました。

Judy氏は2025年8月18日に「同期機能の再進化」を告知し、異なる国から集まった3名のダンサーが初見の楽曲でほぼ同時に踊る様子を公開しています。その中核は、VRChat側のアバター動作遅延を**「固定遅延（IKバッファ）」**と**「可変遅延（片道通信時間）」**の2要素に分解し、ドキュメント化されていないUdon機能で取得した各プレイヤーのPing値をもとに、動画プレーヤーの再生位置をダンサー個別に自動前倒し（プラスオフセット）する動的補正アーキテクチャにあります。

> **PyPyDanceの総遅延モデルと自動オフセット算出式**  
> `総遅延 ＝ 固定遅延（IKバッファ 約0.5秒） ＋ 可変遅延（Ping ÷ 2）`  
> 各ダンサーの総遅延をUdonが動的に計算し、該当ダンサーが聴く動画プレーヤーの音声をその時間分だけ前倒し再生することで、観客視点の基準再生時刻 `T` に全員の動きを収束させます。

## 2. 根本原因：VRChatに存在する「2つの時間軸」と5つの遅延要因

PyPyDanceの設計思想を理解するには、VRChatのインスタンス内で「音楽に合わせて踊っているのに観客からはズレて見える」根本原因を把握する必要があります。[sunika氏の分析](https://note.com/sunika/n/na77dc96b1491)および[VRChat公式ドキュメント（Network Components）](https://creators.vrchat.com/worlds/udon/networking/network-components)によれば、VRChatには性質の異なる2つの時間軸が並存しています。

### 2.1 アバター動作の「ふわっと同期」と Simulation Time

VRChatのアバター同期では、厳密な絶対基準時刻を共有するNTP（Network Time Protocol）は採用されておらず、Udon APIにもアバター同期用の絶対時刻関数は存在しません。VRChatはPhotonエンジンを基盤とするP2Pリレー型の同期思想をとっており、ネットワーク遅延やパケット揺らぎによるアバターのカクつき・ワープを防ぐため、クライアント側でリアルタイムより意図的に遅らせて補間（IK interpolation）するバッファを設けています。

VRChat公式ドキュメントではこのバッファ時間を `SimulationTime` と定義しており、「遅延、信頼性、パケット受信頻度などのネットワーク状況に応じて頻繁に調整され、カクつき（hitching）を防ぎつつ可能な限りリアルタイムに近づける」仕様と説明されています（[Network Components](https://creators.vrchat.com/worlds/udon/networking/network-components)、[Player API](https://creators.vrchat.com/worlds/udon/players/)）。実測および公式ドキュメント内の記載例から、このバッファ時間は概ね**約0.4〜0.6秒（代表値500ms）**に達します。

### 2.2 動画プレーヤーの「きっちり同期」と Server Time

対照的に、`iwaSync` や `YamaPlayer` といったVRChat上の動画プレーヤーは、Udonが提供するインスタンス共通時計 `Networking.GetServerTimeInSeconds()`（サーバー起動からの経過秒数）を用いて厳密な時刻同期を行います。[VRChat公式サンプル（Udon Video Sync Player）](https://creators.vrchat.com/worlds/examples/udon-example-scene/udon-video-sync-player/)が示す通り、動画プレーヤーのOwner（再生操作者）が「現在の動画再生位置」と「その時点のServer Time」をセット（`Vector2` 変数 `timeAndOffset` 等）にして全ユーザーへ送信し、受信側クライアントは自身のServer Timeとの差分を加算して再生位置を再現します。

つまり、**動画プレーヤーの音は全ユーザー間でほぼ同一時間軸で再生される一方、アバターの動きだけがIKバッファと通信遅延の分だけ遅れて他者に届く**という非対称性こそが、VRChatダンス同期ズレの本質です。

```mermaid
flowchart LR
    A["動画プレーヤー音声 (Server Time基準)"] --> B["全ユーザーが基準時刻 T で再生"]
    B --> C["演者が時刻 T でローカル動作開始"]
    C --> D["可変遅延 (Ping ÷ 2)"]
    D --> E["固定遅延 (IKバッファ 約500ms)"]
    E --> F["観客視点では T + 約0.5秒〜 で描写（同期ズレ発生）"]
```

### 2.3 同期ズレを引き起こす5つの要因

sunika氏の記事では、ネットワークからローカルハードウェアに至るまで、VRChatのダンス同期に影響する要因を5つに整理しています。ネットワーク起因の遅延だけでなく、PCの描画性能やHMD接続方式も体感上のズレを増幅させます。

| 遅延要因 | 発生メカニズムと技術的背景 | 遅延の目安・実測値 |
| :--- | :--- | :--- |
| **要因1・2：通信ラグとVRChatバッファ処理** | VRChatサーバーへの通信遅延（Ping）に加え、揺らぎを吸収するIK補間バッファ（Simulation Time）が作用する。回線速度（Gbps等）よりPingの「安定性」が重要であり、揺らぎが大きいとバッファがさらに延伸する。 | 日本サーバ：10〜70ms / 欧米・国際間：100〜350ms / IKバッファ：約400〜600ms |
| **要因3：PC処理遅延（FPS低下）** | データ受信後に画面へ描写する間隔がFPS低下によって長くなり、次のフレーム更新まで動き出しが遅れて見える。 | 90FPS：11.1ms間隔 / 10FPS：100ms間隔（最大約99msの追加ズレ） |
| **要因4：PC〜HMD間の伝送遅延** | 無線Wi-Fi接続ではPCでの映像圧縮・HMDでの展開と無線伝送バッファが重なる。音声も画面と同時に遅延するため、PC直差しの有線スピーカー・イヤホン使用で音声遅延をほぼ0に抑えられる。 | 無線Wi-Fi：最大200ms以上 / 有線USB-C：30〜50ms / DisplayPort：ほぼ0ms |
| **要因5：動画プレーヤーOwnerの通信状態** | Ownerが全ユーザーへ再生位置を配信するため、Ownerの回線不安定やPCフリーズはインスタンス全員の動画停止・同期崩れに直結する。 | 不安定時に全員の再生位置がジャンプ・停止 |

## 3. PyPyDance自動同期システムの技術アーキテクチャ

従来の動画プレーヤー手動オフセット方式では、「観客視点に合わせる」ことはできても、Ping値が異なる複数ダンサー間のズレを自動解消することは困難でした。PyPyDanceはこの問題を、以下の3ステップから成るUdonベースの動的制御によって解決しています（[sunika氏 note解説](https://note.com/sunika/n/na77dc96b1491)）。

1. **遅延成分の2層分解（固定遅延と可変遅延）**  
   観客から見たアバターの総遅延を、VRChatクライアント側でIK補間のために発生する**固定遅延（約500msのIKバッファ）**と、ダンサーのアバターIKデータがサーバーへ到達する物理時間である**可変遅延（Ping ÷ 2）**の和としてモデル化します。これにより、全プレイヤー共通のベース遅延と、個別の回線環境に依存する変動遅延を明確に分離して扱えます。
2. **非公開機能 `Stats.RoundTripTime` による低負荷なPing計測**  
   各ダンサーの可変遅延を算出するため、PyPyDanceはVRChat公式ドキュメントに記載されていない `Stats.RoundTripTime` を利用して各プレイヤーの往復通信時間（RTT＝Ping）を直接取得しています。他のプレイヤーアセット（例：YamaPlayerのカラオケ機能）のようにインスタンス全員へ同期パケットを定期送信して擬似的にPingを測る手法と異なり、人数増加に伴うネットワーク負荷の増大を抑えつつ高精度なリアルタイム計測を実現している点が大きな特徴です。
3. **ダンサー個別の自動プラスオフセット適用**  
   Udonスクリプトが取得したPing値を2で割って可変遅延を求め、固定遅延（約500ms）を加算して各ダンサーの総遅延を算出します。そして、そのダンサーが聴く動画プレーヤーの音声だけを総遅延分だけ「早く」再生（プラスオフセット）します。結果として、Pingの異なるダンサー全員が各々の最適タイミングで先行して踊ることになり、サーバー到達・IKバッファ消化後の観客視点では基準再生時刻 `T` に一致します。

```mermaid
flowchart LR
    S1["1. Stats.RoundTripTime でPing取得"] --> S2["2. Udonで総遅延を算出 (約500ms + Ping÷2)"]
    S2 --> A1["演者A (Ping 100ms): +550ms前倒し再生"]
    S2 --> B1["演者B (Ping 200ms): +600ms前倒し再生"]
    A1 --> A2["片道50ms + IKバッファ約500ms"]
    B1 --> B2["片道100ms + IKバッファ約500ms"]
    A2 --> T["観客視点の音声時刻 T に完全収束"]
    B2 --> T
```

### 3.1 具体例：通信環境が異なるダンサー間の収束計算

sunika氏の記事で示された具体的な数値例（演者A：Ping 100ms、演者B：Ping 200ms）を整理すると、個別の自動補正がどのように観客視点の同時性を生み出すかが明確になります。

| 対象プレイヤー | 計測Ping | 可変遅延 (Ping ÷ 2) | 固定遅延 (IKバッファ) | 自動適用オフセット | 観客視点での動作タイミング |
| :--- | ---: | ---: | ---: | ---: | :--- |
| **演者A（低Ping）** | 100 ms | 50 ms | 約 500 ms | **+550 ms** | 時刻 **T** に一致 |
| **演者B（高Ping）** | 200 ms | 100 ms | 約 500 ms | **+600 ms** | 時刻 **T** に一致 |
| **観客（視聴側）** | — | — | — | 0 ms（基準） | 音声 **T** と同期 |

## 4. 既存のVRChatダンス同期手法との比較分析

sunika氏の記事では、PyPyDanceを含め計7種類の実践的な同期ズレ対策が整理されています。それぞれの同期対象、導入・運用コスト、および構造上の強み・弱みを比較すると、PyPyDanceが「手軽さ」「自動化」「複数人での一体感」のバランスで突出していることがわかります。

| 同期手法 | 主な同期対象 | 仕組み・特徴 | 主な制約・課題 |
| :--- | :--- | :--- | :--- |
| **1. 完全ローカル録画** | 自分のみ（録画・配信） | Inviteインスタンスでローカル録画。PC直差し有線音声で踊り、要因1〜4を根本排除。 | 観客や他ダンサーとのリアルタイム共演ができない。 |
| **2. 動画プレーヤー手動オフセット**（[iwaSync](https://site-builder.wiki/posts/65265) / [YamaPlayer](https://booth.pm/ja/items/4768863)） | 観客視点 | 演者が手動で `+0.4〜+0.6秒` 音声を前倒し設定。メトロノーム等で手拍子合わせを実施。 | 毎回手動調整が必要。演者間のズレは解消されず、回線変動によるバッファ変化にも追従不可。 |
| **3. YamaPlayer カラオケ機能**（[GitHub](https://github.com/koorimizuw/YamaPlayer/blob/develop/README-en.md)） | 観客視点（演者登録制） | Ownerが演者を `KaraokeMembers` に登録し、Owner〜演者間のPingを計測して自動オフセット。 | 全プレイヤーへの同期パケット定期送信により大人数で負荷増。3人以上必須。固定バッファ補正は手動併用が望ましい。 |
| **4. ワールド側エリア一律オフセット**（あらいらく氏 GitHub MIT公開） | 観客視点（ステージ演者一律） | ステージCollider内の演者全員へ一律のDelay Timeを適用。事前ロードや照明同期も実装可能。 | 演者ごとの個別Ping差までは調整不可（0.4〜0.6秒の枠内に収める合理的割り切り設計）。 |
| **5. TopazChat / VRCDN＋OBS＋SYNCROOM** | 観客視点＋演者間（高精度） | OBSでマイナスオフセット（例：`-950ms`）して配信し、演者は低遅延なSYNCROOMの受信バッファを個別微調整。YouTube再生問題も回避。 | 運用難易度が高く専任サポート推奨。50〜100ppmのクロック・ドリフト（20〜30分で0.1〜0.2秒ズレ）対策に定期再接続が必要。SYNCROOMは日韓限定・無料版6名上限。 |
| **6. 外部ツール制御**（MS Studio） | 親クライアント（ホスト）視点 | 演者全員がVPN接続し、トラッキングデータのサーバー送信タイミングをホスト側で一括オフセット。 | ホスト録画専用（他視点はズレたまま）。VPN構築によるセキュリティ要件・不安定要因が増える。 |
| **7. PyPyDance 自動動的同期** | **観客視点＋ダンサー間の一体感** | **`Stats.RoundTripTime` でPingを取得し、`約500ms + Ping/2` をUdonで全自動・個別適用。事前設定不要。** | **演者視点では高Pingほど他演者と音楽にズレが残る。0.5秒バッファ超過回線や非公開API変更リスクあり。** |

## 5. 技術的限界・残る課題と実践上の留意点

PyPyDanceの自動同期システムはVRChatの制約下で極めて完成度が高いものの、ネットワーク物理とVRChatクライアント仕様に起因する以下の限界が残されています。

- **演者視点における音楽と他演者の残留ズレ：** PyPyDanceの補正は観客視点の基準時刻 `T` に全ダンサーを揃える設計です。そのため、演者A自身の視点では、自身が聴いている前倒し音声（`T + 自動オフセット`）に対して他の演者Bの動きが自動オフセット相当分だけズレて見える現象は完全には消えません。自身が極端に高Pingであるほど他演者と音楽とのズレは大きく知覚されますが、他の演者（C・D等）同士のタイミングは揃って見えるため、複数人で踊る際の一体感は高く維持されます。
- **0.5秒のIKバッファを超過する極端な回線環境：** 回線品質が著しく悪く、Ping値やジッター（揺らぎ）がVRChatの0.5秒バッファの吸収範囲を超えるプレイヤーに対しては、自動補正によっても完全な同期を維持できません。
- **Udonから観測できないローカル遅延（要因3・4）：** `Stats.RoundTripTime` が捕捉できるのはネットワーク往復遅延のみであり、演者・観客のPCにおけるFPS低下（要因3）や、無線HMD利用時の映像・音声エンコード／伝送遅延（要因4：最大200ms超）はUdon側で直接計測できません。PyPyDance上でも最高の同期精度を引き出すには、有線LAN接続によるPing安定化、十分なFPSの維持、およびPC直差しの有線スピーカー・イヤホンでの聴取が依然として有効です。
- **ドキュメント化されていない機能への依存リスク：** Ping計測に用いられている `Stats.RoundTripTime` はVRChat公式ドキュメント外の機能であるため、今後のVRChatクライアントやSDKのアップデートによって挙動変更・利用制限が生じる可能性を構造的に内包しています。

## 6. 参考文献・一次情報ソース

- **sunika「VRChatダンスの「同期ズレ」解説：原因から実践的対策まで」**（note、2025年11月16日公開）— 本レポートの中核情報源。PyPyDance製作者（Judy氏・Natsumi氏）への取材に基づく同期仕様および7つの対策比較を収録。  
  https://note.com/sunika/n/na77dc96b1491
- **VRChat Official Documentation — Network Components**（VRChat Creation）— `SimulationTime` の動的調整仕様および `Networking.GetServerTimeInSeconds()` 等のAPIリファレンス。  
  https://creators.vrchat.com/worlds/udon/networking/network-components
- **VRChat Official Documentation — Udon Video Sync Player**（VRChat Creation）— 動画プレーヤーOwnerによる再生時刻とServer Timeの同期ロジック（`timeAndOffset` / `Resync`）。  
  https://creators.vrchat.com/worlds/examples/udon-example-scene/udon-video-sync-player/
- **VRChat Official Documentation — Player API**（VRChat Creation）— `VRCPlayerApi.SimulationTime` プロパティ仕様。  
  https://creators.vrchat.com/worlds/udon/players/
- **VRChat World Page — PyPyDance**（Created by pypy）— 対象ワールド公式ページ。  
  https://vrchat.com/home/world/wrld_f20326da-f1ac-45fc-a062-609723b097b1/info
- **YamaPlayer（GitHub / BOOTH）**— VRChat向け動画プレーヤーおよびカラオケモード（ベータ）機能仕様。  
  https://github.com/koorimizuw/YamaPlayer/blob/develop/README-en.md  
  https://booth.pm/ja/items/4768863
- **iwaSync の使い方（Site-Builder.wiki）**— VRChat向け標準動画プレーヤー iwaSync3 の概要・関連リポジトリ情報。  
  https://site-builder.wiki/posts/65265
