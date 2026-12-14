# Soul-game

Windows PC 向けの 3D チーム対戦アクション。タイトルは未定です。現在は **Phase 1 の操作検証** を進めています。

港を見下ろす屋上コース「BAY 07」で、オレンジのバーをジャンプで越え、青い通路をしゃがんでくぐり、最後のゲートをダッシュで通過してください。移動を始めると計測が始まります。横の足場では高さの異なる段差や壁際のカメラを試せます。

## Windows ですぐ試す

![Windows検証版の起動画面。屋上コースの手前にジャンプ用のバーが見える](docs/preview.png)

この作業環境では `Builds\SoulPreview.exe` を起動できます。単体で動作する WPF の検証版です。Unity 版と移動、衝突、カメラ、コースの配置、操作設定の処理を共有します。描画、アバター、入力機器との接続、設定の保存先は別です。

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
| Esc | 一時停止、操作設定、最初から走る、再開、終了 |

設定画面で変更したい項目をクリックして、キーかマウスボタンを押します。重複した割り当ては自動で交換します。感度とダッシュ・しゃがみの長押し／切替も変更できます。検証版は `%LOCALAPPDATA%\SoulCourse\preview.txt`、Unity は PlayerPrefs の `controls.v1` に保存します。

## Unity プロジェクト

1. [Unity Hub](https://unity.com/download) でサインインし、適用されるライセンスを確認してください。Windows x64 版の Unity 6.3 LTS **6000.3.30f1** を使用します。
2. Hub から `Assets`、`Packages`、`ProjectSettings` が並ぶこのフォルダーをプロジェクトとして開き、パッケージの取得を待ちます。
3. [Course.unity](Assets/Soul/Scenes/Course.unity) を開き、Play を押します。シーンのオブジェクトが実行時に地形、キャラクターとカメラを生成します。Game ビューにフォーカスしてください。
4. エディターの `Soul > Build Windows` で `Builds/Windows/SoulCourse.exe` を作成できます。配布テストには出力フォルダー全体が必要です。

## 検証と進捗

PowerShell 7 で次のコマンドを実行します。Unity をバッチ実行する場合は同一プロジェクトを開いているエディターを閉じてください。

| コマンド | 内容 |
| --- | --- |
| `./Tools/Check.ps1` | Unity メタデータ、シーン参照、C# の移動、衝突、設定、通し走行のテスト |
| `./Tools/Preview/Build.ps1 -Verify` | 検証版でコースを自動走行し、起点、ジャンプ、通路、ゴール、設定の画像を Builds に出力 |
| `./Tools/Unity.ps1 -Task Test` | Unity PlayMode テスト。標準パス以外は `-Editor` で Unity.exe を指定 |
| `./Tools/Unity.ps1 -Task All` | Unity のテストに合格した場合に Windows x64 版をビルド |

共通 C# の 27 項目と Windows 検証版の自動走行は成功。Unity 側はプロジェクトとテストを作成済みで、エディターでの読み込み、PlayMode テスト、Windows ビルド、実機の手動操作確認は未実施です。Phase 1 の完了判定は保留しています。

通信、魂・診断、能力の発動、対戦、ランク、クラン、アカウント、VC は未実装です。Unity の能力キーは割り当てのみ予約しています。コースは操作確認用で、対戦用の市街地は Phase 5 の予定です。

速度、重力、ジャンプ高、カメラ距離、視野角は [Movement.txt](Assets/Soul/Resources/Movement.txt) の暫定値です。変更後は検証版を再ビルドしてください。検証コースの寸法と制限値もプレイテスト用の暫定値です。

[仕様書全文](AGENTS.md) ・ [ゲーム設計](docs/GAME_SPEC.md) ・ [開発計画](docs/ROADMAP.md) ・ [テスト計画](docs/TEST_PLAN.md) ・ [変更履歴](docs/CHANGELOG.md)
