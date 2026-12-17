[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。リンク先のドキュメントは韓国語で書かれています。

# Steamless-hwa

Steamless は atom0s が開発した SteamStub DRM のアンパックツールです。このリポジトリ (`Steamless-hwa`) は **화영왕 (Hwa-young-wang)** がメンテナンスしているフォーク版です。

Steamless は、コンパイル済みの実行ファイル (PE32/PE64) から SteamStub DRM をアンパックし、リバースエンジニアリング (Reverse Engineering) と MOD 制作を円滑に進められるようにします。

---

## 🚀 主な機能

- **SteamStub DRM の除去**: SteamStub 1.x、2.x、3.x の各バージョンに対応し、x86 と x64 の両アーキテクチャを対象とします。
- **GUI と CLI の両方に対応**:
  - 使いやすい WPF ベースのグラフィカルインターフェース (`Steamless`)
  - 自動化スクリプトに最適化されたコマンドラインインターフェース (`Steamless.CLI`)
- **拡張可能なプラグインアーキテクチャ**: Steamless API を活用して、カスタムのアンパックモジュールや新しいアンパックのバリアントを簡単に追加できます。

---

## 🛠️ プロジェクト構成

- **Steamless**: WPF ベースのメインのデスクトッププログラムです。
- **Steamless.CLI**: コマンドライン (CLI) ベースのアンパックツールです。
- **Steamless.API**: カスタムプラグイン開発のためのコア API ライブラリです。
- **Steamless.Unpacker.Variant***: 標準で搭載されている SteamStub アンパックアルゴリズムの実装群です。
- **Steamless.Tests**: コア API (AES 復号、パターンスキャン、PE 解析、SteamStub 暗号化、オプションモデル) を検証するための単体テストプロジェクトです。
- **ExamplePlugin**: Steamless API を活用したプラグインのサンプルプロジェクトです。

---

## 💻 必要環境

- **.NET Framework 4.8** 以上
- Windows OS (GUI の実行用)

---

## ⚙️ ビルドと配布の方法

### クイックビルドスクリプト (推奨)
PowerShell で `build.ps1` を使うと、Visual Studio の `MSBuild.exe` を自動検出し、並列ビルド・テスト・配布バンドルのステージングを一度に実行します:

```powershell
.\build.ps1 -Configuration Release -Test                 # 増分ビルド + build\Release\ へのステージング + 単体テスト
.\build.ps1 -Configuration Release -Clean -Test          # bin/obj/build を掃除してからクリーンビルド + 単体テスト
.\build.ps1 -Configuration Release -Clean -Test -Package # クリーンビルド + テスト + リリース用 ZIP アーカイブの作成
```

- 実行可能な成果物のパス: `build\Release\` (`Steamless.exe`、`Steamless.CLI.exe`、`Plugins\*.dll`)
- リリース用圧縮アーカイブ: `build\Steamless-hwa-v<version>.zip`

### Visual Studio での手動ビルド
1. **Visual Studio 2022** 以降のバージョンで `Steamless.sln` ソリューションファイルを開きます。
2. ビルド構成を `Release` に設定し、ソリューションをビルドします。

---

## 📜 使い方

### GUI (Steamless)
1. `Steamless.exe` を実行します。
2. SteamStub DRM が適用された対象の実行ファイルを参照して開くか、ドラッグ＆ドロップします。
3. アンパックのオプション (セクションヘッダーの保持、インポートバインディングなど) を設定します。
4. **Unpack File** ボタンをクリックします。アンパックされた実行ファイルは、元のファイルと同じ場所に `.unpacked` が付いた名前で保存されます。

### CLI (Steamless.CLI)
コマンドプロンプト (CMD) またはターミナルから実行します:
```cmd
Steamless.CLI.exe [オプション] <実行ファイルのパス>
Steamless.CLI.exe --file <実行ファイルのパス> [オプション]
```

主なオプション:
- `--quiet`: デバッグログの出力を無効化
- `--keepbind`: アンパックしたファイルに `.bind` セクションを保持
- `--keepstub`: アンパックしたファイルに DOS スタブを保持
- `--dumppayload`: スタブのペイロードをディスクにダンプ
- `--dumpdrmp`: `SteamDRMP.dll` をディスクにダンプ
- `--realign`: アンパックしたファイルのセクションを再アラインメント
- `--recalcchecksum`: アンパックしたファイルの PE チェックサムを再計算
- `--exp`: 実験的機能を使用
- `--file <path>`: 入力ファイルのパスを明示的に指定
- `-v`, `--version`: Steamless CLI のバージョンを出力
- `-h`, `--help`: ヘルプを出力

---

## 📋 変更履歴

改善と修正の詳しい内容は [CHANGELOG.md](CHANGELOG.md) を参照してください。

---

## 🤝 クレジットと謝辞

- **atom0s**: Steamless の最初の開発者です。
- SteamStub DRM のバリアントを解析し、回避方法を確立したすべてのリバースエンジニアリング研究者と貢献者の皆さんに感謝します。
