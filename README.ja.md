<div align="center">

<img src="docs/logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HuiJui--forge-2ea44f?logo=github&logoColor=white)](https://github.com/HuiJui-forge)
[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HuiJui-forge/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#動作環境)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#動作環境)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Docs](https://img.shields.io/badge/docs-5%20languages-8A2BE2)](#言語)
[![Last commit](https://img.shields.io/github/last-commit/HuiJui-forge/PCL-Ultra?label=last%20commit&color=green)](../../commits)

# PCL Ultra

**PCL 2.14 の公式オープンソースコードを再コンパイルし、深くカスタマイズした Minecraft ランチャー**

見た目だけの改造ではありません — 再ビルド + ソースレベル改変。

[简体中文](README.md) · [English](README.en.md) · **日本語** · [繁體中文](README.zh-TW.md) · [Русский](README.ru.md)

<a href="https://github.com/Meloong-Git/PCL">上流 PCL</a> · <a href="../../issues">不具合報告</a> · <a href="../../issues/new">機能要望</a> · <a href="../../releases">変更履歴</a>

</div>

> **この翻訳は 2.0.0 時点のものです。** 最新版は **2.1.9** です。最新の紹介は [README.md](README.md)、変更点は [docs/RELEASE-2.1.9.md](docs/RELEASE-2.1.9.md) を参照してください。



## バージョン 2.0.0

[リリース・ダウンロード](https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v2.0.0) · [詳細](docs/RELEASE-2.0.0.md)

PNG/JPEG/GIF/MP4のローカル壁紙、カード・サイドバー・タイトルバーの透明度、自動保存、フォント切替、外観設定の入出力を追加。160色の検索、120種類の動作組合せ、環境診断のプレビュー、Modファイルのハッシュ一覧にも対応します。Modrinthの一括取得はゲーム版・ローダー・必須依存を確認し、一覧確認後に一時保存とハッシュ検証を行います。既存ファイルは上書きしません。

UIは主に中国語です。完全なダークモード、デスクトップ背景のリアルタイムぼかし、全画面再設計、全ログイン・ゲーム起動の検証は未完了です。以下の画像は旧版です。[V2描画画像](docs/screenshots/v2)と[検証範囲](docs/VALIDATION-2.0.md)をご覧ください。

![トップバーのガラス Dock — スライダーが覆った範囲だけ文字が濃くなる](docs/screenshots/screenshot-06-dock-cover.png)

---

## これは何か

PCL Ultra は [PCL](https://github.com/Meloong-Git/PCL)（Plain Craft Launcher）の深いカスタマイズ派生版です：

- **オリジナルの全機能を維持**：ダウンロード、起動、バージョン管理、Mod、Modパック、リソースパック、シェーダー…
- **トップバーのナビゲーションを再設計**：ガラス Dock — クリック可、ドラッグ可、離すとスナップ、ピクセル単位のカバーハイライト
- **Ultra パネルを追加**：テーマ、パフォーマンス、プロキシ、カスタム背景、アカウント、ネットワーク診断、ダウンロード高速化
- **全体のビジュアルを刷新**：カード、リスト、ボタン、入力欄、コンボボックス、スクロールバー
- **テーマシステム**：デフォルトブルー / クールシアン / ウォームオレンジ / ニュートラル

## スクリーンショット

| 起動ページ | ダウンロードページ |
|---|---|
| ![起動](docs/screenshots/screenshot-01-launch.png) | ![ダウンロード](docs/screenshots/screenshot-02-download.png) |

| Ultra パネル | 設定 |
|---|---|
| ![Ultra](docs/screenshots/screenshot-03-ultra.png) | ![設定](docs/screenshots/screenshot-04-settings.png) |

| Dock（停止時） | Dock（ドラッグ中・半分カバー） |
|---|---|
| ![Dock](docs/screenshots/screenshot-05-dock.png) | ![Dock カバー](docs/screenshots/screenshot-06-dock-cover.png) |

## 機能

### ガラス Dock（トップバーナビゲーション）

| 機能 | 説明 |
|---|---|
| ガラスカプセル | タイトルバーに半透明のガラスバーを内蔵。枠線、上部ハイライト、寒色の影付き |
| 多層スライダー | グラデーション + 上部光沢 + 細い枠線 + 寒色の影。下の色が透ける |
| ピクセル単位カバーハイライト | スライダーが覆った範囲の文字だけが濃くなる。項目全体が先に変色しない |
| クリックで切替 | 任意の項目をクリックしてページ移動 |
| ドラッグ追従 | スライダーを押したまま左右にドラッグするとポインターに追従 |
| 離してスナップ | 離すと最も近い項目にスナップして切替。Dock の両端を超えても有効 |
| 安全なフォールバック | 初期化は全て `Try` で包み、失敗時は元のナビゲーションに自動で戻る |
| ページ同期 | 戻るボタンなどでページを移動してもスライダーが自動同期 |

実装：各項目は白文字と濃色文字の2層を持ち、濃色層は**スライダーの矩形をクリップマスク**として
毎フレーム更新されます。文字層はスライダーの上にあるため、覆われた部分だけが濃くなります。

### Ultra パネル

- 六角形パワーレーダー + データバンド（バージョン / Mod / Java / スコア）
- 4系統ネットワーク診断（Cloudflare / Modrinth / Mojang / BMCLAPI）
- ダウンロード高速化（スレッド / ソース / 速度制限）
- テーマ切替、ランチャープロキシ、アカウント、カスタム背景
- 「雑魚語」スキン層（可逆・永続化）

### 全体ビジュアル

- カード：角丸12、淡い縦グラデーション、1px枠線、段階的フェードイン
- リスト行：高さ70、アイコン54・角丸10、インセットホバーカプセル
- ボタン / 入力 / コンボボックス / スクロールバー：角丸 7 / 6 / 8 / 4
- モーショントークン：6段階の時間 + 3種のイージング

## 動作環境

| 項目 | 要件 |
|---|---|
| OS | Windows 10 / 11（x64） |
| ランタイム | .NET Framework 4.8（Win10/11 に同梱） |
| ビルド | Visual Studio 2022/2026（.NET デスクトップ開発）+ .NET SDK |

## ダウンロード

[Releases](../../releases) から `PCL-Ultra-<バージョン>.zip` を取得し、解凍して `PCL Ultra.exe` を実行してください。

## ソースからビルド

```powershell
# 1. PCLCS の依存関係を復元
dotnet restore PCLCS\PCLCS.csproj

# 2. MSBuild でメインプロジェクトをビルド
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release

# 3. 出力
# "Plain Craft Launcher 2\bin\PCL Ultra.exe"
```

> `MeloongCore` はサブモジュールです（`.gitmodules` 参照）。本リポジトリにはソースを含みます。
> 個別に更新する場合は https://github.com/Meloong-Git/MeloongCore をクローンしてください。

## プロジェクト構成

```
├─ Plain Craft Launcher 2/     # メインプロジェクト（VB.NET / WPF）
│  ├─ Controls/                # カスタムコントロール（UltraDock.vb を含む）
│  ├─ Pages/                   # ページ
│  ├─ Modules/                 # モジュール（ModUltra*.vb を含む）
│  └─ ...
├─ PCLCS/                      # C# 補助ライブラリ
├─ MeloongCore/                # 上流の共通ライブラリ
├─ patches/                    # 上流バージョンのパッチ
└─ docs/screenshots/           # スクリーンショット
```

## 技術メモ

- **アイコン**：システムの `Segoe Fluent Icons`（代替 `Segoe MDL2 Assets`）のベクター字形。手書き Path は不使用。
- **ModernWpf について**：その `SymbolIcon` の実体は上記のシステムアイコンフォントです。7.5MB の dll を
  取り込みリソースディクショナリを結合すると、アプリ全体のコントロールスタイルを乗っ取るため、
  リスクが利点を上回ります。よって「システムアイコンフォント + Fluent イージング」のみ採用し、
  実行時依存は追加していません。
- **コンテナを自作した理由**：「48px のタイトルバー内にカプセル」という形を提供できる既存 UI ライブラリが
  ありません。HandyControl にセグメントコントロールはなく、Wpf.Ui は net6+ 必須、
  ModernWpf の NavigationView はサイドバー用です。

## 既知の制限

- ダークテーマは未提供（セマンティックカラーパレットの再構築が必要）
- ページごとのレイアウト再編は未完了
- アカウントマネージャーはビューレベルのみ（追加・編集・削除やインスタンス紐付けは未実装）
- Microsoft ログインには独自の Client ID、CurseForge には独自の API Key が必要（上流の制限）
- 設定の「機能を隠す」は Dock 項目を隠しません（既定でオフ）

## コミュニティ

- Telegram グループ: https://t.me/Huijui123
- Telegram チャンネル: https://t.me/HuiJuiSU
- QQ グループ（ベータ版フィードバック）: https://qm.qq.com/q/iEtfx0tE9W
- GitHub Issues: [報告する](../../issues)

## 言語

- [简体中文](README.md)
- [English](README.en.md)
- [日本語](README.ja.md)
- [繁體中文](README.zh-TW.md)
- [Русский](README.ru.md)

## クレジットとライセンス

- 上流：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)（[LICENCE](LICENCE) 参照）
- 依存：[Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- アイコンフォント：`Segoe Fluent Icons` / `Segoe MDL2 Assets`（Windows システムフォント）
- 本フォーク：[HuiJui-forge](https://github.com/HuiJui-forge)

上流のライセンスに従います（[LICENCE](LICENCE)）。PCL の著作権は原作者に帰属します。
