# 自動アップデートの設計メモ

SwiftUI / WinUI 3 版へ置き換えるときの、自動アップデートの方式と、既存の Electron 版からの移行方法です。アプリ側の確認、更新内容の表示、ダウンロードと、更新情報を作るスクリプトは試作に入っています。リリースのワークフローには更新情報を作る処理も入っていますが、本番の鍵を登録するまでは動きません。Windows のインストーラーは CI で作り、Electron 版からの入れ替えまで確かめています。署名と公証、リリースのワークフローでのネイティブ版のビルドはまだです。

## 守ること

いまの Electron 版 (`app/electron/main.ts`) と同じ動きを保ちます。

- 起動時と 6 時間ごとに確認する。ダウンロードの前と再起動の前に利用者へ確認する
- arm64 の PC で x64 版が動いているときは、arm64 版へ切り替える
- チャネル: `latest`、`canary`、Windows の社内版 (`colopl_internal`、`colopl_internal_canary`)
- `COLOPRESSO_DISABLE_UPDATER=1` で止められる

## 方式

| | macOS | Windows |
|---|---|---|
| 更新の仕組み | Sparkle 2 | NetSparkle 3 (画面は WinUI で自作) |
| 配布物 | 署名・公証済みの zip | NSIS のインストーラー (`.exe`) |
| 更新情報 | `appcast-macos-{x64,arm64}.xml` | `appcast-windows-{x64,arm64}.xml` |
| 更新内容の表示 | Sparkle の標準画面 | WinUI の自作画面 |
| 改ざんの検査 | Ed25519 署名 + Developer ID | Ed25519 署名 (社内版は Authenticode も) |

- どちらも appcast と Ed25519 署名を使うので、鍵と更新情報の作り方を 1 つにまとめられる
- Windows の公開版にはコード署名がなく、いまは SHA-512 の一致しか確かめていない。Ed25519 署名を加えると、配布元の確認までできる
- Velopack は見送る。Electron 版は更新時にインストーラーを `--updated --force-run` 付きで起動するため、この引数を受け取り、Electron 版を消して入れ替えるインストーラーが必要になる
- Windows のインストーラーは、いまと同じ electron-builder で作る。できあがったアプリのフォルダを `--prepackaged` で渡すと、Electron なしで中身だけを入れ替えたインストーラーになる (`windows/installer.yml`)。appId と製品名が同じなので、インストール先、アンインストール情報、ショートカットを引き継ぎ、入れ替えの処理も Electron 版と同じものが動く。NetSparkle も同じ引数で起動する

### 更新情報 (appcast)

`utils/create_appcast.mjs` が、OS とアーキテクチャの組み合わせごとに 1 ファイルずつ作ります。

- アプリは `https://github.com/colopl/colopresso/releases/latest/download/` から、PC に合うアーキテクチャのものを読む。x64 版が arm64 の PC で動いているときも arm64 用を読む
- `latest` にはプレリリースが含まれないので、canary と社内版には別の置き場所が必要になる (未定)
- 署名の検査に使う公開鍵は、ビルド時に `UPDATE_PUBLIC_KEY` で渡す。渡さないビルドはアップデートを確認しない
- 秘密鍵は `UPDATE_PRIVATE_KEY` で渡す。値は Sparkle の `generate_keys -x` が書き出すものと同じ形式で、リポジトリには置かない
- 署名で守るのは配布物だけで、更新情報そのものは HTTPS に頼る

### 更新内容の表示

アップデートの画面には、GitHub Release の本文をそのまま表示します。

- 本文は appcast の `<description sparkle:format="markdown">` に埋め込む。スクリプトは、GitHub が画面上で省略している PR と比較のリンクを `#123` の形に直し、コメントを取り除く
- Windows の画面が対応する書式は、見出し、箇条書き、太字、コード、リンクだけ。リンクは `http` と `https` だけを開く
- 本文は埋め込んだ時点のもの。公開後に Release の本文を直したら、更新情報を作り直して添付し直す
- 自動で作る本文は英語の PR 一覧になる。利用者向けの説明を見せたいときは、更新情報を作る前に Release の本文を書き換える

リリースのワークフロー (`release.yaml` の `Create update feeds (native apps)`) は、Release を作ったあとに次の順で実行します。

1. `gh release view <タグ> --json body --jq .body` で本文を取り出す
2. `utils/create_release_appcasts.mjs` で、4 つの配布物の appcast をまとめて作る
3. できた appcast を、ほかの配布物と一緒に Release に添付する

必要な設定は次の 2 つです。鍵が登録されていなければ、何も作らずに次へ進みます。2 つが対になっていない時は失敗します。

- シークレット `UPDATE_PRIVATE_KEY`: 秘密鍵
- 変数 `UPDATE_PUBLIC_KEY`: 公開鍵。ネイティブ版のビルドにも同じ値を渡す

手元からも同じスクリプトで作れます。ランナーから Release を操作できない時や、公開後に本文を直した時に使います。

### 確認の仕方

`e2e/prepare_update.mjs` が、使い捨ての鍵、更新情報、配布物を 1 つのフォルダに作ります。この鍵でビルドしたアプリを、`COLOPRESSO_E2E_FEED` に更新情報の URL を入れて起動します。アプリをビルドしたあとに、同じフォルダと本物の配布物を渡してもう一度実行すると、鍵を変えずに更新情報だけを作り直します。フォルダを配るには `e2e/serve_update.mjs` を使います。Python の `http.server` は、macOS 15 以降でローカルネットワークの確認を画面に出すので使いません。E2E の次のシナリオは、この方法で動きます。

- `update-notes`: 更新内容の表示。Windows はダウンロードと署名の検査まで
- `install-update`: 入れ替えと再起動まで。macOS はアプリのコピーを、Windows はインストールしたアプリを更新する
- `migration` (Windows だけ): 公開中の Electron 版を入れ、更新の時と同じ引数でネイティブ版のインストーラーを実行する。設定の引き継ぎ、残ったファイル、ショートカットも確かめる

GitHub の arm64 ランナーでは、`migration` と `install-update` に 20 分ほどかかります。electron-builder のインストーラーは、起動中のアプリを PowerShell で探します。この問い合わせに、このランナーでは 1 回 75〜100 秒かかるためです (x64 は 1 秒以内)。いまの Electron 版のインストーラーも同じ処理です。実際の arm64 の PC での時間は測っていません。

## 既存の利用者の移行

Electron 版は `latest-mac.yml` / `latest.yml` / `colopl-internal.yml` を見に来ます。移行が終わるまで、appcast と並べてこれらも公開し、ネイティブ版の配布物を指します。

### macOS

- Squirrel.Mac は、バンドル ID が同じで、署名が動作中のアプリの要件を満たすものだけを受け入れる
- バンドル ID は `jp.colopl.colopresso`、署名はいまと同じ Developer ID にする
- zip の名前は `colopresso_macos_gui_{x64,arm64}.zip` のままにする

### Windows

- インストール先 (`%LOCALAPPDATA%\Programs\colopresso`)、アンインストール情報、ショートカットを引き継ぎ、Electron のファイルを消す (公開版は E2E の `migration` で確認)
- 実行ファイルの名前は、製品名と同じ `colopresso.exe` にする
- 社内版は `publisherName` を検査するので、同じ証明書で署名する
- 社内版は製品名もインストール先も別なので、公開版とは別に確かめる。実行ファイルの名前も社内版の製品名に合わせる

### 対応 OS の下限

試作の下限は macOS 15 と Windows 10 2004 (19041) です。下限より古い OS にネイティブ版を配ると起動できなくなるので、更新情報に `minimumSystemVersion` を書きます。electron-updater は `os.release()` と比べるため、macOS は Darwin の番号で書きます。

- `latest-mac.yml`: `24.0.0` (macOS 15.0)
- `latest.yml`、`colopl-internal.yml`: `10.0.19041`

`utils/create_macos_update_metadata.mjs` と `utils/create_windows_update_metadata.mjs` に `--minimum-system-version` を渡すと出力します。Electron 版を配っている間は渡しません。

### 設定とプロファイル

Electron 版の設定は Chromium の `localStorage` にあり、ネイティブ版からは直接読めません。

- 移行より前の Electron 版のリリースで、設定とプロファイルを `userData` の JSON に書き出しておく
- ネイティブ版は、初回の起動でその JSON を読み込む
- 書き出しを含む版を経由しなかった利用者の設定は引き継げない

## 確かめること

1. Sparkle と NetSparkle で、ローカルの appcast を使って旧版から新版へ更新できる (E2E の `install-update`。未署名のアプリで、入れ替えと再起動まで)
2. 署名済みの Electron 版から、`latest-mac.yml` を通してネイティブ版へ入れ替わる
3. Windows の Electron 版 (公開版と社内版) から、`latest.yml` / `colopl-internal.yml` を通して入れ替わる。古いファイルとショートカットが残らない (公開版は、インストーラーの部分だけを E2E の `migration` で確認。Electron 版のダウンロードと起動は未確認)
4. 下限より古い OS には更新が出ない
5. 設定とプロファイルが引き継がれる (Windows の公開版は E2E の `migration` で確認)

2 と、3 の社内版は本番の証明書が必要なので、canary のリリースで確かめます。
