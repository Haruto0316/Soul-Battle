# Soul-game

Windows PC 向けの 3D チーム対戦アクション。タイトルは未定です。現在は **Phase 2 のマルチプレイ** に対応し、一人でも、コードで集まった仲間とも同じ操作コースを走れます。

港を見下ろす屋上コース「BAY 07」で、オレンジのバーをジャンプで越え、青い通路をしゃがんでくぐり、最後のゲートをダッシュで通過してください。移動を始めると計測が始まります。横の足場では高さの異なる段差や壁際のカメラを試せます。

## Windows で遊ぶ

Unity 版は `Builds\Windows-x64\SoulCourse.exe` から起動します。ZIP で受け取った場合は、すべて展開してから `Windows-x64` 内の実行ファイルを開いてください。隣にある `SoulCourse_Data` フォルダーや DLL も必要です。ビルド済みのファイルは Git 管理外です。ソースから作る手順は下の「Unity プロジェクト」を参照してください。

## 2 人で遊ぶ

1. 同じバージョンの Windows 版を起動します。同じ PC で試す場合は実行ファイルを 2 回開きます。
2. 両方で **Esc → マルチプレイ** を開き、同じ PC なら「ローカル」、別の PC なら「Relay」を選びます。ローカルは同一 PC 内に限定されます。Relay はインターネット接続と Unity の匿名認証を使います。
3. ホストが「ルームを作成」を押し、画面上部のコードを参加者に伝えます。コードは参加者だけに共有してください。
4. 参加者はマルチプレイ画面で半角英数字を入力し、Enter または「参加する」を押します。Backspace で一文字消せます。上部に 2 人と表示されたら、隣のプレイヤーと移動を試せます。
5. **Esc → ルーム情報・退出** で退出できます。ホストの退出でルームは解散します。ルームへの出入りで走行記録はリセットされます。

設定中や別ウィンドウを操作中もルームは進行します。戻ったときは「再開」を押してください。ホスト側で移動を計算するため、通信の遅れは参加者の操作感に影響します。

## Unity がない環境での操作検証

![Windows検証版の起動画面。屋上コースの手前にジャンプ用のバーが見える](docs/preview.png)

`Builds\SoulPreview.exe` は一人用の WPF 検証版です。Unity 版と移動、衝突、カメラ、コースの配置、操作設定の処理を共有します。描画、アバター、入力機器との接続、設定の保存先は別です。

ビルド成果物は Git 管理外です。別の PC で作る場合は、64 ビット版 Windows、.NET Framework 4.8 の C# コンパイラーと WPF、PowerShell 7 を用意してリポジトリ直下で実行します。

```powershell
./Tools/Preview/Build.ps1
./Builds/SoulPreview.exe
```

## 操作

| キー | 動作 |
| --- | --- |
| W / A / S / D | カメラの向きに合わせて前後左右に移動 |
| マウス移動 | 固定 TPS のカメラを回転 |
| Space | 接地中にジャンプ |
| 左 Shift | ダッシュ |
| 左 Ctrl | しゃがみ。天井の低い場所では立てる位置まで姿勢を維持 |
| Esc | 一人用の一時停止、操作設定、マルチプレイ、最初から走る、再開、終了 |

設定画面で変更したい項目をクリックして、キーかマウスボタンを押します。重複した割り当ては自動で交換します。感度とダッシュ・しゃがみの長押し／切替も変更できます。検証版は `%LOCALAPPDATA%\SoulCourse\preview.txt`、Unity は PlayerPrefs の `controls.v1` に保存します。

## Unity プロジェクト

1. [Unity Hub](https://unity.com/download) でサインインし、適用されるライセンスを確認してください。Windows x64 版の Unity 6.3 LTS **6000.3.30f1** を使用します。
2. Hub から `Assets`、`Packages`、`ProjectSettings` が並ぶこのフォルダーをプロジェクトとして開き、パッケージの取得を待ちます。
3. [Course.unity](Assets/Soul/Scenes/Course.unity) を開き、Play を押します。シーンのオブジェクトが実行時に地形、キャラクターとカメラを生成します。Game ビューにフォーカスしてください。
4. エディターの `Soul > Build Windows` で `Builds/Windows-x64/SoulCourse.exe` を作成できます。配布テストには出力フォルダー全体が必要です。

## 検証と進捗

PowerShell 7 で次のコマンドを実行します。Unity をバッチ実行する場合は同一プロジェクトを開いているエディターを閉じてください。

| コマンド | 内容 |
| --- | --- |
| `./Tools/Check.ps1` | Unity メタデータ、シーン参照、C# の移動、衝突、設定、通し走行のテスト |
| `./Tools/Preview/Build.ps1 -Verify` | 検証版でコースを自動走行し、起点、ジャンプ、通路、ゴール、設定の画像を Builds に出力 |
| `./Tools/Unity.ps1 -Task Test` | Unity PlayMode テスト。標準パス以外は `-Editor` で Unity.exe を指定 |
| `./Tools/Unity.ps1 -Task All` | Unity のテストに合格した場合に Windows x64 版をビルド |
| `./Tools/RoomTest.ps1` | ビルドした Windows 版を非表示で 2 つ起動し、ローカル接続、双方向の移動、退出を確認 |
| `./Tools/RoomTest.ps1 -Relay` | 同じ検証を Unity Cloud の匿名認証と Relay で実施。接続と転送はサービスの利用量に含まれる |

Windows 版の 2 プロセスでローカルと Relay の両方を確認しました。テストの範囲と残る確認項目は[テスト記録](docs/TEST_PLAN.md)に記載しています。ログは `Builds` に保存され、参加コードを含むため公開しないでください。

魂・診断、能力の発動、対戦、ランク、クラン、永続アカウント、VC は未実装です。Unity の能力キーは割り当てのみ予約しています。コースは操作確認用で、対戦用の市街地は Phase 5 の予定です。

ローカルのポート番号、送信頻度、各タイムアウトは [Network.json](Assets/Soul/Resources/Network.json) の暫定値です。Relay は Unity Cloud の `soul-game` と連携しています。別プロジェクトへの流用時は自分のプロジェクトにリンクし、[利用料金](https://unity.com/products/gaming-services/pricing)と使用量を確認してください。

速度、重力、ジャンプ高、カメラ距離、視野角は [Movement.txt](Assets/Soul/Resources/Movement.txt) の暫定値です。変更後は検証版を再ビルドしてください。検証コースの寸法と制限値もプレイテスト用の暫定値です。

[仕様書全文](AGENTS.md) ・ [ゲーム設計](docs/GAME_SPEC.md) ・ [開発計画](docs/ROADMAP.md) ・ [テスト計画](docs/TEST_PLAN.md) ・ [変更履歴](docs/CHANGELOG.md)
