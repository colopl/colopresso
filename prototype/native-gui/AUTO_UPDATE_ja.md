# 自動アップデートの設計メモ

SwiftUI / WinUI 3 版へ置き換えるときの、自動アップデートの方式と、既存の Electron 版からの移行方法の案です。まだ実装していません。

## 守ること

いまの Electron 版 (`app/electron/main.ts`) と同じ動きを保ちます。

- 起動時と 6 時間ごとに確認する。ダウンロードの前と再起動の前に利用者へ確認する
- arm64 の PC で x64 版が動いているときは、arm64 版へ切り替える
- チャネル: `latest`、`canary`、Windows の社内版 (`colopl_internal`、`colopl_internal_canary`)
- `COLOPRESSO_DISABLE_UPDATER=1` で止められる

## 方式の案

| | macOS | Windows |
|---|---|---|
| 更新の仕組み | Sparkle 2 | NetSparkle 3 (画面は WinUI で自作) |
| 配布物 | 署名・公証済みの zip | NSIS のインストーラー (`.exe`) |
| 更新情報 | `appcast.xml` | `appcast.xml` |
| 改ざんの検査 | Ed25519 署名 + Developer ID | Ed25519 署名 (社内版は Authenticode も) |

- どちらも appcast と Ed25519 署名を使うので、鍵と更新情報の作り方を 1 つにまとめられる
- Windows の公開版にはコード署名がなく、いまは SHA-512 の一致しか確かめていない。Ed25519 署名を加えると、配布元の確認までできる
- Velopack は見送る。Electron 版は更新時にインストーラーを `--updated --force-run` 付きで起動するため、この引数を受け取り、Electron 版を消して入れ替えるインストーラーが必要になる

## 既存の利用者の移行

Electron 版は `latest-mac.yml` / `latest.yml` / `colopl-internal.yml` を見に来ます。移行が終わるまで、appcast と並べてこれらも公開し、ネイティブ版の配布物を指します。

### macOS

- Squirrel.Mac は、バンドル ID が同じで、署名が動作中のアプリの要件を満たすものだけを受け入れる
- バンドル ID は `jp.colopl.colopresso`、署名はいまと同じ Developer ID にする
- zip の名前は `colopresso_macos_gui_{x64,arm64}.zip` のままにする

### Windows

- インストール先 (`%LOCALAPPDATA%\Programs\colopresso`)、アンインストール情報、ショートカットを引き継ぎ、Electron のファイルを消す
- 社内版は `publisherName` を検査するので、同じ証明書で署名する
- 社内版は製品名もインストール先も別なので、公開版とは別に確かめる

### 対応 OS の下限

試作の下限は macOS 15 と Windows 10 2004 (19041) です。下限より古い OS にネイティブ版を配ると起動できなくなるので、更新情報に `minimumSystemVersion` を書きます。electron-updater は `os.release()` と比べるため、macOS は Darwin の番号で書きます。

- `latest-mac.yml`: `24.0.0` (macOS 15.0)
- `latest.yml`、`colopl-internal.yml`: `10.0.19041`

`utils/create_macos_update_metadata.mjs` と `utils/create_windows_update_metadata.mjs` はまだこの項目を出力しません。

### 設定とプロファイル

Electron 版の設定は Chromium の `localStorage` にあり、ネイティブ版からは直接読めません。

- 移行より前の Electron 版のリリースで、設定とプロファイルを `userData` の JSON に書き出しておく
- ネイティブ版は、初回の起動でその JSON を読み込む
- 書き出しを含む版を経由しなかった利用者の設定は引き継げない

## 確かめること

1. Sparkle で、ローカルの appcast を使って旧版から新版へ更新できる
2. 署名済みの Electron 版から、`latest-mac.yml` を通してネイティブ版へ入れ替わる
3. Windows の Electron 版 (公開版と社内版) から、`latest.yml` / `colopl-internal.yml` を通して入れ替わる。古いファイルとショートカットが残らない
4. 下限より古い OS には更新が出ない
5. 設定とプロファイルが引き継がれる

2 と 3 は本番の証明書が必要なので、canary のリリースで確かめます。
