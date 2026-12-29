# 変更履歴

定型的な依存関係の更新は各リリースの「Dependencies」にまとめ、互換性やセキュリティに関わるものだけを
明記しています。

変更はビルドタイプごとに分類しています: Library (libcolopresso と公開 API)、CLI、GUI (Electron。
13.0.0 までは Chrome 拡張を含む)、JS/WASM (Node.js / Emscripten ビルド)、Python、Build / CI、
Documentation、General。各項目には 追加 / 変更 / 修正 / 削除 のいずれかを付けています。
セキュリティ修正は各リリースの先頭にまとめ、**[SECURITY]** を付けています。

## [15.0.4] - 2026-12-28

### GUI
- **修正:** 「フォルダ処理後に元の PNG ファイルを削除」を有効にして、フォルダ内の PNG を PNG として最適化
  すると、`image.PNG` のように拡張子が大文字のファイルで、元のファイルと変換結果の両方が削除される不具合を
  修正しました。`image.png` と同じく、元のファイルを変換結果で置き換えます。この不具合は 11.0.0 からあり、
  出力形式が PNG の時だけ起きます (#383)。

## [15.0.3] - 2026-12-28

### Security
- **[SECURITY]** **修正:** GUI: Electron を 45.5.0 から 45.8.2 に更新し、Chromium が 156.0.8078.109 から
  156.0.8078.159 になりました。Google は対応する Chrome の Extended Stable 更新 (156.0.8078.114, .129,
  .149, .157, .159) に合わせて 203 件のセキュリティ修正 (重大度 critical 21 件、high 167 件、medium 9 件、
  low 6 件) を挙げています。同梱の Node.js は 24.22.3 から 24.24.0 になります。24.24.0 はセキュリティ
  リリースで、TLS, HTTP/2, crypto の問題 (CVE-2026-143941, CVE-2026-143942, CVE-2026-143943,
  CVE-2026-143948 ほか、重大度は最大で high) が修正されています。あわせて Electron 45.6.1, 45.7.0, 45.8.0
  で ANGLE, Chromium, Dawn, dxc, ICU, leveldb, PDFium, Skia, V8, WebRTC 由来の修正のバックポートを
  取り込みます (#382)。
- **[SECURITY]** **修正:** Build / CI: pnpm を 12.23.0 から 12.31.0 に更新しました。主な修正として、pnpm
  12.26.0 ではライフサイクルスクリプトを `/bin/sh` で実行し、`sh` という名前の bin を含む依存がシェルを
  置き換えられないようにしました。pnpm 12.28.0 では、悪意のあるレジストリの応答など、細工された JSON による
  スタックオーバーフロー (RUSTSEC-2026-0650) を修正しました。pnpm 12.31.0 では、レジストリが一部の版の
  公開日時を返さない時も、日時の分かるすべての版に `minimumReleaseAge` を適用します (#382)。
- **[SECURITY]** **修正:** Build / CI: 脆弱性のある推移的なビルドツールの依存を修正版に更新しました:
  cross-spawn 7.1.2 (GHSA-ghv9-86vm-4v8m、重大度 critical、ほか high 2 件。Windows でのコマンドと引数の
  インジェクション)、tar 7.5.24 (GHSA-ph3c-p786-j4rp)、semver 5.7.3 / 6.3.2 / 7.8.6
  (GHSA-rfgr-cjwv-66j6)。electron-builder 26 とその依存が受け付ける範囲の外でしか直っていない勧告は
  残ります: tar のほかの勧告は tar 8 でだけ、minimatch の勧告 (GHSA-g3hv-75wg-m249,
  GHSA-c859-jr93-m5j4) は minimatch 11 でだけ修正されています (#382)。
- **[SECURITY]** **変更:** GUI: electron-updater が `~7.7.3` を要求するため、範囲の解析での正規表現による
  サービス拒否の勧告 (GHSA-rfgr-cjwv-66j6、重大度 medium) がある semver 7.7.4 が残ります。
  electron-updater のコードはバージョンの比較だけを行い、範囲は解析していないように見えますが、ソースを
  読んだだけで未検証です (#382)。
- **[SECURITY]** **修正:** Build / CI: cbindgen が `pngx_bridge` の C ヘッダの生成に使う serde_json を
  1.0.154 から 1.0.157 に更新しました (RUSTSEC-2026-0649, RUSTSEC-2026-0650, RUSTSEC-2026-0659)。
  ライブラリにはリンクされません (#382)。
- **[SECURITY]** **修正:** Build / CI: CI の Valgrind ジョブと Dev Container で使う Valgrind を 3.28.0 から
  3.28.1 に更新しました。細工されたライブラリや PE のパスによるコマンドインジェクションが修正されています
  (#382)。

### GUI
- **修正:** PNG の詳細設定で、減色タイプを Reduced RGBA32 から 256 色パレットに戻すと最大色数が 2 の
  ままになり、画像が 2 色に減色される不具合を修正しました。Reduced RGBA32 を選ぶ前の値 (なければ 256) に
  戻ります。すでに 2 色で保存された設定とプロファイルは変更しないため、意図しない場合は 256 に戻して
  ください (#379)。
- **修正:** PNG の詳細設定で Limited RGBA4444 を選ぶか「ディザを自動推定」を有効にすると、ディザレベルが
  0% になり、元に戻しても 0% のままになる不具合を修正しました。切り替える前のレベルに戻ります。自動推定で
  保存した設定には元のレベルが残っていないため、60% に戻ります。すでに 0% で保存された設定とプロファイルは
  変更しないため、意図しない場合は設定し直してください (#379)。
- **修正:** PNG のディザレベルを 1% にすると 100% として適用される不具合を修正しました。この不具合で
  100% として保存された設定は 100% のままです (#379)。
- **修正:** ディザレベルを旧形式 (0.0〜1.0) で保存した PNG のプロファイルが、詳細設定で 0% や 1% と表示され、
  適用すると 100% に変わることがある不具合を修正しました。元のレベルのまま表示・適用されます
  (#379)。
- **変更:** AVIF の速度の既定値を 5 から、ライブラリ・CLI・Python と同じ 6 に変更しました。エンコードが
  速くなり、出力は以前と変わります。適用済みの AVIF の設定と保存済みのプロファイルの速度は変わりません
  (#379)。
- **追加:** 設定の写しを、ユーザーデータフォルダの `exported-settings.json` に保存するようにしました。
  設定、選択中の形式、テーマ、言語、形式ごとの詳細設定とプロファイルが入ります。Chromium の保存領域は
  ほかのアプリから読めないため、Electron を使わない将来のバージョンが設定を引き継げるようにするものです。
  ファイルは、設定の変更とリセットのたびに更新されます (#380)。

### Build / CI
- **変更:** `pngx_bridge` がキャッシュする Rayon のスレッドプールに対する Valgrind の抑制規則を、`Arc` の定義場所が
  変わった Rust 1.101 の標準ライブラリにも一致するようにしました (#382)。
- **削除:** pnpm の 1 日の `minimumReleaseAge` からの `electron@45.5.0` の除外を、待機期間が明けたため
  外しました (#382)。

### Documentation
- **追加:** README に、GUI の設定の写しである `exported-settings.json` とその場所の説明を加えました。
- **修正:** README でライブラリを C99 ベースと書いていたのを、15.0.0 からの実際に合わせて C11 に直しました。
  Python 版の README で、67072 が表す libwebp のバージョンの例を 1.4.0 から 1.6.0 に直しました。

### Dependencies
- Electron 45.8.2, pnpm 12.31.0, Rust 1.101.0, wasm-pack 0.15.2, emsdk 7.0.5, Valgrind 3.28.1, Alpine
  3.25, clang-format 23.1.8, Vite 8.4.6, `@vitejs/plugin-react` 6.4.0, TypeScript 7.1.2, Prettier
  3.10.3, playwright-core 1.66.1, `@reduxjs/toolkit` 2.17.0, react-redux 9.3.3, `Cargo.lock` の Rust
  crate (libdeflater 1.27.1, wasm-bindgen 0.2.131, cc 1.16.0 ほか)。

## [15.0.2] - 2026-11-25

### Security
- **[SECURITY]** **修正:** GUI: Electron を 45.3.3 から 45.5.0 に更新し、Chromium が 156.0.8078.100 から
  156.0.8078.109 になりました。Google は対応する Chrome の Extended Stable 更新 (156.0.8078.108/.109) に
  79 件のセキュリティ修正 (重大度 critical 3 件 (CVE-2026-118331, CVE-2026-118344, CVE-2026-118348)、
  high 70 件、medium 5 件、low 1 件) を挙げています。あわせて Electron 45.4.1 で ANGLE, Chromium, Dawn,
  FFmpeg, PDFium, V8 由来の修正のバックポートを取り込みます (#367)。
- **[SECURITY]** **修正:** Build / CI: pnpm を 12.21.0 から 12.23.0 に更新しました。pnpm 12.22.0 では、
  レジストリを変更した時に lockfile を `minimumReleaseAge` と `trustPolicy` で検査し直すようになりました
  (以前は変更前のレジストリでの結果を使い回していました)。pnpm 12.23.0 では、設定ファイルから `otp` を
  読まなくなり、レジストリの認証情報を HTTPS (またはループバックへの HTTP) でだけ送り、`blockExoticSubdeps`
  を lockfile にも適用し、同梱の picomatch に修正 (GHSA-fc5q-39xc-vjpf) を当てています (#367)。

### Build / CI
- **変更:** pnpm の 1 日の `minimumReleaseAge` の除外を `electron@45.3.3` から `electron@45.5.0` に
  置き換え、Chromium のセキュリティ更新を待機期間が明ける前に取り込みます。この除外は次回の依存関係の
  ロールアップで外します (#367)。

### Documentation
- **変更:** `rollup-dependencies` スキルは、公開から 1 日の待機期間内のセキュリティ修正版を、公開された
  パッケージの差分を今の版と比べてレビューし、GUI の E2E が通った場合にだけ取り込むようにしました。
  CI が通ったあとは PR のレビューに対応し、レビュー bot の誤検知には根拠を添えて返信して resolve し、
  正しい指摘は直して push します (#367)。

### Dependencies
- Electron 45.5.0, pnpm 12.23.0, emsdk 7.0.1, `@reduxjs/toolkit` 2.15.0, `Cargo.lock` の Rust crate
  (cc 1.11.3, clap 4.6.9, hashbrown 0.17.2 ほか)。

## [15.0.1] - 2026-11-17

### Security
- **[SECURITY]** **修正:** GUI: Electron を 45.2.3 から 45.3.3 (Chromium 156.0.8078.100) に更新しました。
  同梱の Node.js が 24.22.2 から 24.22.3 になります。24.22.3 はセキュリティリリースで、HTTP/2 と TLS の
  問題 (CVE-2026-123863, CVE-2026-123872 ほか、重大度 high) が修正されています。あわせて Chromium, V8,
  ANGLE, Dawn, Skia 由来のセキュリティ修正のバックポートを取り込み、失効した eMudhra の RSA 中間証明書が
  発行した証明書を信頼しなくなりました (#361)。
- **[SECURITY]** **修正:** Build / CI: pnpm を 12.18.0 から 12.21.0 に更新しました。pnpm 12.19.0 では、
  オフラインモードでストアに tarball がない時のエラーにレジストリの認証情報を表示しなくなり、pnpm 12.20.0
  では同梱の node-gyp から undici 6 (CVE-2026-84947) が取り除かれました (#361)。
- **[SECURITY]** **変更:** GUI: アプリのウィンドウはアプリ自身のページにとどまるようにしました。ほかの
  ページへの遷移と新しいウィンドウは開かず、メインプロセスはアプリのページからの要求にだけ応答します (#362)。
- **[SECURITY]** **変更:** GUI: 変換したファイルは出力の隣に新しいファイルを作って書き込み、完了してから
  移動するようにしました。書き込み先は新しいパスか通常のファイルに限り、出力先に既にシンボリックリンクがある
  場合は、たどらずに書き込みを拒否します (#362)。

### Library
- **変更:** 画素数が 268,435,456 (16384 x 16384) を超える画像を、幅や高さが 65536 を超える画像と同じく
  `CPRES_ERROR_INVALID_PNG` で拒否するようにしました。WebP もこれほど大きな画像はエンコードできません (#362)。
- **変更:** PNGX は減色や最適化の前に PNG シグネチャと IHDR の寸法を同じ上限で確かめ、それ以外の入力には
  `CPRES_ERROR_INVALID_PNG` を返すようにしました。可逆最適化は、その大きさの画像に必要な量を超えて画像データを
  展開しなくなりました (#362)。
- **変更:** PNGX は、PNG の上限である 2^31 - 1 を超える長さを宣言したチャンクを含む入力も拒否するように
  しました (#362)。
- **変更:** `cpres_read_file_to_memory()` は `COLOPRESSO_PNG_MAX_MEMORY_INPUT_SIZE` (512 MB) を超えるファイルを
  読み込む前に拒否するようにしました。メモリ API はもともとこの大きさの入力を拒否しています (#362)。
- **変更:** `cpres_encode_*_file()` は出力の隣に新しいファイルを作って書き込み、完了してから出力先へ移動する
  ようにしました。書き込みに失敗しても既存の出力は変わらず、出力先のシンボリックリンクはたどらずに置き換えます
  (#362)。
- **追加:** ファイルを 1 回の操作で別のファイルの上へ移動する `colopresso_replace_file()` を
  `colopresso/portable.h` に追加しました (#362)。
- **修正:** `pngx_protected_colors_count` が 256 を超える場合は、ヘッダの記載どおり先頭の 256 色を使うように
  しました。これまでは palette256 の減色が行われていませんでした (#362)。
- **修正:** Reduced RGBA32 モードと `pngx_bridge` の WASM 版の減色で、バッファのサイズの桁あふれを確かめる
  ようにしました (#362)。
- **修正:** 各エンコーダの最後のエラーと、palette256 の多段 API (WASM 分離モードが使用) のコンテキストを
  スレッドごとに持つようにしました。これまでは別のスレッドのエンコードが上書きしていました (#362)。
- **修正:** `pngx_threads` で選んだスレッド数は呼び出したスレッドにだけ適用されるようにしました。同時に動く
  エンコードが、互いのスレッド数で可逆最適化を実行することがなくなります。サイズの異なるスレッドプールは
  最大 4 つまで保持します (#362)。

### GUI
- **修正:** インポートした設定プロファイルと保存済みのプロファイルを形式ごとの設定項目と照合するように
  しました。型の合わない値は設定画面に表示せず形式の既定値に戻し、保護色は各成分が 0〜255 の整数のものだけを
  受け付けます (#362)。
- **削除:** preload API の使われていない `openExternal` を削除しました (#362)。

### Build / CI
- **変更:** Windows のビルドで `Synchronization.lib` もリンクするようにしました。Rust 1.100 の標準ライブラリが
  `WaitOnAddress` と `WakeByAddress*` を直接呼ぶため、これがないと `pngx_bridge` のリンクに失敗していました (#361)。
- **変更:** LinuxAndWasm の CI ジョブと Dev Container が使う Linux のツールチェーンイメージ (`Dockerfile`) に、
  LLVM 22 ではなく LLVM 23 (clang, clang-tidy, lld, サニタイザのランタイム) を入れるようにしました (#361)。
- **追加:** `electron@45.3.3` を pnpm の `minimumReleaseAge` (公開から 1 日の待機期間) の対象外にし、
  待機期間が明ける前にセキュリティ修正を取り込みました。次回の依存関係のロールアップでこの除外を外します
  (#361)。

### Dependencies
- Electron 45.3.3, pnpm 12.21.0, Rust 1.100.0, LLVM 23 (Linux の CI イメージ), Vite 8.3.8,
  `@vitejs/plugin-react` 6.3.0, Prettier 3.10.1, playwright-core 1.65.1, `Cargo.lock` の Rust crate
  (cc 1.11.2, syn 3.0.10 ほか)。

## [15.0.0] - 2026-11-09

### Security
- **[SECURITY]** **修正:** GUI: Electron を 44.7.2 から 45.2.3 (Chromium 156.0.8078.80) に更新しました。
  不正利用された eMudhra の中間証明書を拒否する対策 (GHSA-jr5w-w6x2-84p9, CVE-2026-115570, 重大度 high) が
  含まれます。以前の版では、通信を傍受できる攻撃者が、更新サーバーなどの TLS サーバーになりすましてアプリと
  通信できるおそれがありました。あわせて Chromium, V8, ANGLE, Dawn, FFmpeg, PDFium, Skia 由来のセキュリティ
  修正のバックポートを取り込みました (#350)。
- **[SECURITY]** **修正:** Library: zlib を 1.3.2 から 1.4 に更新しました。inflate, deflate, gzip 関数群,
  minizip のメモリ安全性の問題 (CVE-2026-85091 ほか) が修正されています (#350)。
- **[SECURITY]** **修正:** Library: AVIF エンコーダが使う libaom を、libavif v1.4.2 が取得する v3.14.1 から
  v3.15.3 に変えました。libaom v3.15.x では、マルチスレッドエンコード時のヒープの二重解放など、ファジングや
  監査で見つかったメモリ安全性の問題が修正されています。CMake で libavif より先に libaom を宣言しています。
  この上書きは libavif の submodule が古いタグを固定している間だけ有効で、libavif のリリースが追いつけば
  自動的に無効になります (#350)。
- **[SECURITY]** **修正:** Library: ネイティブビルドが rayon 経由でリンクする crossbeam-epoch を 0.9.18 から
  0.9.21 に更新しました (RUSTSEC-2026-0204) (#350)。
- **[SECURITY]** **修正:** GUI: electron-updater を 6.8.9 から 6.8.12 に更新しました。キャッシュした更新
  ファイルの名前が空の場合やパスを含む場合に拒否するようになり、差分ダウンロードがリダイレクトされた時に
  認証ヘッダを別オリジンへ送らなくなりました (#350)。
- **[SECURITY]** **修正:** Build / CI: pnpm 12.18.0 には pnpm 12.15.0 と 12.16.0 のセキュリティ修正 (zstd の展開,
  署名処理のタイミングによる情報漏洩, 要求と異なるパッケージ名のレジストリメタデータ) が含まれます (#350)。
- **[SECURITY]** **修正:** Build / CI: ビルドツールが推移的に依存する脆弱なパッケージ (undici, fast-uri) を
  修正版に更新しました。electron-builder が使う minimatch の脆弱性 (GHSA-g3hv-75wg-m249) は minimatch 11
  でしか修正されておらず、electron-builder がまだ 11 を受け付けないため残っています。14.2.2 で記載した
  sprintf-js の脆弱性情報は取り下げられました (#350)。
- **[SECURITY]** **修正:** Build / CI: 固定している `dtolnay/rust-toolchain` アクションを、入力値をシェルの
  コマンドへ直接展開しない版に更新しました (#350)。

### Library
- **変更:** 論理 CPU 数を超える `pngx_threads` は論理 CPU 数までに抑えるようにしました (#353)。
- **修正:** 有限でない `webp_quality`, `webp_target_psnr`, `avif_quality` は、エンコーダに渡さず
  `CPRES_ERROR_INVALID_PARAMETER` を返すようにしました (#353)。
- **修正:** 保護色をちょうど 256 色指定し、高彩度アンカーが有効なときに PNGX palette256 の減色が失敗して
  いたのを直しました (#353)。
- **修正:** Reduced RGBA32 モードの色の順位付けで、整列に一貫した比較を使うようにしました (#353)。
- **修正:** `cpres_encode_*_file()` は、出力ファイルを閉じられなかったとき (ディスクの空き不足など) に
  `CPRES_ERROR_IO` を返し、書きかけのファイルを削除するようにしました。以前は成功を返していました (#353)。
- **追加:** `colopresso/portable.h` に `colopresso_remove_regular_file()` を追加しました。通常のファイル
  (デバイス, FIFO, シンボリックリンク以外) のときだけ削除します。ファイル API と CLI が、書きかけの出力ファイルの
  削除に使います (#353)。

### CLI
- **修正:** 数値のオプションで `nan`, `inf`, 先頭の空白, 先頭の `+` を受け付けないようにしました。
  `--quality <min>-<max>` は末尾の余分な文字を受け付けず、 `--protect-color` は 16 進数の文字だけを
  受け付けます (色の中の符号や空白を受け付けていました)。書き込みに失敗したときは、書きかけの出力ファイルを
  削除します (#353)。

### GUI
- **変更:** GUI を Electron 44 から Electron 45 (Chromium 156, Node.js 24.22) に移行しました (#350)。

### JS/WASM
- **変更:** Emscripten を使うビルド (Node.js / WebAssembly) の Emscripten を 6.0.12 から 7.0.0 に
  更新しました。libc++, libunwind, compiler-rt は LLVM 23.1.3 のものになります (#350)。

### Python
- **修正:** 有限でない浮動小数点数と C の `int` の範囲を超える整数は、そのまま渡したり切り詰めたりせず
  `ValueError` / `OverflowError` にしました。設定は辞書と保護色のリストの複製から読み取ります (#353)。

### Build / CI
- **変更:** zlib 1.4 で MSVC 向け静的ライブラリの名前が `zs.lib` から `libzs.lib` に変わったため、Windows の
  ビルドで新しい名前をリンクするようにしました (#350)。
- **修正:** Electron のパッケージングで、electron-builder にプロジェクトのディレクトリを明示して渡すように
  しました。Windows の CI ランナーでは electron-builder がビルドディレクトリで起動され、
  「Cannot find package.json」で失敗していました (#350)。
- **削除:** 不要になった、pnpm の `minimumReleaseAge` に対する `electron@44.7.2` の除外を削除しました (#350)。
- **追加:** CI の Windows (x64, arm64) と macOS (Apple Silicon) で、パッケージした Electron アプリを
  GUI から操作する E2E のスモークテストを実行するようにしました。WebP, AVIF, PNGX のフォルダ変換、1 ファイルの
  ドロップ、複数ファイルの ZIP 保存を行います。スクリーンショットとログはアーティファクトに残ります。macOS
  Intel のジョブでは、その Runner でテスト中にアプリが応答しなくなることが続いたため、アプリのビルドと
  ネイティブアドオンのテストだけを行います。
  `pnpm run e2e:electron` で手元からも実行でき、devDependency に `playwright-core` を追加しています (#352)。
- **変更:** CI を macOS 26 (`macos-26`, `macos-26-intel`) と Ubuntu 26.04 (`ubuntu-26.04`, `ubuntu-26.04-arm`)
  で、リリースの Linux ジョブを Ubuntu 26.04 で実行するようにしました。リリースの macOS ジョブは macOS 15 の
  ままです。バイナリにデプロイメントターゲットを指定していないため、新しい macOS でビルドすると、その macOS
  以降でしか動かなくなるためです。CI のジョブ名では、macOS を Intel / Apple Silicon、Windows を x64 / arm64、
  Linux を amd64 / arm64 と表記します (#352)。
- **変更:** Renovate が、ワークフローの matrix で指定した Runner のラベルも更新するようにしました。リリース
  ビルドの macOS Runner は対象外です (#352)。
- **変更:** Pull Request の変更が Electron アプリと共通 UI (`app/`)、JS の依存、ドキュメントだけのときは、
  ライブラリ・CLI・WebAssembly・Python wheel のジョブを省くようにしました。Electron のジョブと E2E は実行します。
  push と手動実行では、これまでどおりすべてのジョブを実行します (#352)。
- **変更:** CI とリリースの Electron のジョブで、Electron と electron-builder が GitHub から取得するもの (Electron
  本体と NSIS や DMG 作成用のツール) をキャッシュするようにしました。キーは OS、アーキテクチャ、Electron と
  electron-builder の版です。GitHub が 504 Gateway Time-out を返すたびにビルドが失敗することがなくなります。
  キャッシュはビルドの直後、テストより前に保存します。Rust のブリッジをビルドするジョブでは Cargo の
  レジストリもキャッシュします。Electron のあるアーキテクチャが失敗しても、もう一方は取り消されません (#352)。
- **変更:** CI とリリースのジョブで、ビルドのたびに aomedia.googlesource.com から libaom を clone しないように
  しました。使う版の libaom を Actions のキャッシュから `.cache/libaom/<tag>` に復元し、キャッシュがないときだけ
  clone します。CMake は、そこに同じ版があればそれを使ってビルドします。libaom の版を決める処理は
  `cmake/libaom.cmake` に移し、`cmake -P cmake/libaom.cmake` でタグを表示できます (#352)。
- **変更:** Linux の CI ジョブで、各モード (ネイティブ, ASan, UBSan, Node.js / WebAssembly の統合ビルド) を
  順に実行するのをやめ、アーキテクチャごとに別々のジョブ (`LinuxAndWasm (amd64, asan)` など) として並列に
  実行するようにしました (#352)。
- **変更:** `Dockerfile` に、コンパイラと SDK (GCC, LLVM 22, Rust, Emscripten, ccache) を入れる `toolchain`
  ステージを追加し、`builder` と `devcontainer` はその上に作るようにしました。このステージが読むのは
  `rust-toolchain.toml` と `third_party/emsdk` submodule のスクリプトだけなので、CI はその層を Actions の
  キャッシュに保存し、ツールチェーンが変わったときだけ作り直します。Linux の CLI ジョブの Alpine イメージも
  同じようにキャッシュします。Emscripten SDK のインストール先は `/project/third_party/emsdk` から
  `/opt/emsdk` に変わりました。`EMSDK_VERSION=0` (既定値) では、Git のメタデータを読まずに、submodule が
  固定しているリリースを入れます (#352)。
- **変更:** CI のコンテナ内のビルドで、C と C++ を ccache 経由でコンパイルするようにしました。ccache の
  ディレクトリはアーキテクチャとモードごとに Actions のキャッシュに保存し、キーには submodule のコミットと
  Dockerfile を使います。イメージの層と ccache を保存するのは push と手動実行のときだけで、Pull Request では
  main のものを使います (#352)。
- **変更:** main への push と手動実行は、後の実行で取り消されないようにしました。取り消すのは Pull Request の
  古い実行だけです。CI ワークフローの `GITHUB_TOKEN` を読み取り専用 (`contents: read`) にしました。リリースの
  ワークフローは `contents: write` のままで、secrets を使うコード署名には影響しません (#352)。
- **変更:** CI とリリースのジョブで、Electron の zip とその `SHASUMS256.txt`、および Windows と macOS で
  cibuildwheel が使う `virtualenv.pyz` を、ジョブのトークンを使って GitHub の API から取得し、electron-builder と
  cibuildwheel が最初に探す場所に置くようにしました。これまで electron-builder は zip がキャッシュにあっても
  `SHASUMS256.txt` をビルドのたびに github.com から匿名で取得し、cibuildwheel は `virtualenv.pyz` を毎回取得して
  いたため、GitHub が匿名のリクエストに 504 Gateway Time-out を返す間は失敗していました。electron-builder が
  取得するツール (NSIS や DMG 作成用のツールなど) は今も匿名で取得しますが、キャッシュがないときだけです (#352)。
- **変更:** C のソースを C99 ではなく C11 (GNU 拡張なし) でコンパイルするようにしました。 MSVC では
  `/std:c11` を使うため、 Visual Studio 2019 16.8 以降が必要です (#353)。
- **変更:** C のソースを新しいコーディング規約 (4 スペースインデント, 100 桁, 関数先頭で決まった順序の宣言,
  ファイル上部のマクロ。 AGENTS.md を参照) に揃えました。新しい Style ジョブが `utils/check_style.py` と
  clang-format 23 で検査します (#353)。

### Documentation
- **追加:** 依存関係のロールアップ更新 (棚卸し, セキュリティ確認, 更新, 各プラットフォームでのビルド,
  CHANGELOG と PR の準備) を行う Claude Code 用スキル `.claude/skills/rollup-dependencies`
  (`/rollup-dependencies`) を追加しました (#350)。
- **追加:** パッケージした Electron アプリの操作と GUI の不具合の調査を行う Claude Code 用スキル
  `.claude/skills/colopresso-electron-e2e` (`/colopresso-electron-e2e`) を追加しました (#352)。
- **追加:** サポートするバージョンと、脆弱性を非公開で報告する方法を `SECURITY_ja.md` (英語版は `SECURITY.md`) に
  まとめました (#353)。

### Dependencies
- Electron 45.2.3, electron-updater 6.8.12, electron-builder 26.18.1, Vite 8.3.6, pnpm 12.18.0,
  emsdk 7.0.0, Rust 1.99.1, zlib 1.4, libaom 3.15.3, wasm-pack 0.15.1, wasm-bindgen 0.2.130,
  React 19.3.1, react-redux 9.3.1, `@reduxjs/toolkit` 2.14.0, `@vitejs/plugin-react` 6.2.1, tslib
  2.9.1, Valgrind 3.28.0 (CI), pnpm/action-setup 6.1.1, pypa/gh-action-pypi-publish 1.14.3。

## [14.2.2] - 2026-10-15

### Security
- **[SECURITY]** **修正:** GUI: Electron 44.7.2 に含まれる Chromium (152.0.7977.149), V8, ANGLE, Skia, Dawn,
  WebRTC, PDFium, fontconfig 由来のセキュリティ修正を取り込みました (#337)。
- **[SECURITY]** **修正:** GUI: electron-updater が更新メタデータの解析に使い、アプリに同梱される js-yaml を
  4.2.0 から 4.3.2 に更新し、CPU を過剰に消費する脆弱性 (GHSA-52cp-r559-cp3m, GHSA-5p4m-2wfm-xmqj,
  GHSA-2883-xcg3-v3hh) を修正しました (#337)。
- **[SECURITY]** **修正:** Build / CI: ビルドツールが推移的に依存する脆弱なパッケージ (tar, undici,
  @xmldom/xmldom, fast-uri, http-cache-semantics, brace-expansion, source-map-js) を修正版に更新しました。
  sprintf-js は修正版がまだ公開されていないため、脆弱性が残っています (#337)。

### Build / CI
- **変更:** CI とリリースの Python wheel ジョブで、cibuildwheel の実行と Windows / macOS 向け wheel の
  動作確認を Python 3.15 (従来は 3.14) で行うようにしました。配布する wheel は引き続き `cp310-abi3` です (#337)。
- **変更:** 上記のセキュリティ修正を待機期間内に取り込むため、`pnpm-workspace.yaml` で `electron@44.7.2` を
  pnpm の `minimumReleaseAge` (1 日) の対象外にしました。除外はこのバージョンに限ります。待機期間を過ぎれば
  このエントリは削除できます (#337)。

### Dependencies
- Electron 44.7.2, Vite 8.3.4, pnpm 12.13.0, emsdk 6.0.12, Rust 1.99.0, `@vitejs/plugin-react` 6.1.2,
  `@reduxjs/toolkit` 2.13.0, `@types/node` 24.19.2, Prettier 3.9.10, actions/setup-node 7.1.0。

## [14.2.1] - 2026-09-29

### Security
- **[SECURITY]** **修正:** Library: libpng を 1.6.58 から 1.6.59 に更新しました。CVE-2026-46675 (重大度 medium。
  zTXt, iTXt, iCCP の展開が途中で終わった後の `png_read_end` で、zlib の入力として解放済みのメモリを使う) と、
  メモリ確保の失敗後に `png_struct` のメンバーを二重に解放する問題が修正されています (#316)。
- **[SECURITY]** **修正:** GUI: Electron 44.4.5 に含まれる Chromium, V8, ANGLE, Dawn, PDFium, Skia 由来の
  セキュリティ修正のバックポートを取り込みました (#289, #309, #311)。

### Dependencies
- Electron 44.4.5, Vite 8.3.1, pnpm 12.6.0, emsdk 6.0.10, libpng 1.6.59, wasm-bindgen 0.2.129,
  React 19.3.0, `@types/node` 24.19.0, Prettier 3.9.9, Ubuntu 26.04 (カバレッジジョブのランナー)。

## [14.2.0] - 2026-09-10

### Library
- **修正:** PNGX (Palette256): ポストプロセス平滑化が有効な間、視覚重要度マップのオプションが効いていませんでした。
  平滑化のために生成した重要度マップを無条件に量子化器へ渡していたためです。視覚重要度マップが有効な
  時だけ libimagequant へ渡すようにし、回帰テストを追加しました (#298)。
- **修正:** Emscripten 向けログ処理の `#if` 条件に実行時変数が含まれていたため、ビルドフラグのみを
  判定する形に修正しました (#298)。

### CLI
- **追加:** GUI でしか指定できなかった PNGX の品質トグルをコマンドラインから指定できるようになりました。
  `--[no-]saliency-map`, `--[no-]chroma-anchor`, `--[no-]adaptive-dither`, `--[no-]gradient-boost`,
  `--[no-]chroma-weight`, `--[no-]smooth` です。デフォルトはライブラリと同じで、ヘルプ表示の既定値は
  公開ヘッダのマクロから導出されます (#298)。
- **変更:** CLI がライブラリ内部ヘッダを参照しないようにし、真偽値トグルをテーブル駆動にしました (#298)。
- **変更:** `--type limited` では、視覚重要度マップ・高彩度アンカー・適応ディザリング・グラデーションブースト・
  彩度重み付け・平滑化を常に強制的に無効にします。Limited RGBA4444 はこれらを一切使用しないためです。`--no-*`
  形式は受け付け、有効化オプション (`--saliency-map`, `--chroma-anchor`, `--adaptive-dither`,
  `--gradient-boost`, `--chroma-weight`, `--smooth`) は、後続の `--no-*` で打ち消されない限りエラーにします。

### GUI
- **変更:** PNG 詳細設定で `Limited RGBA4444` を選んだ場合、利用不能な `視覚重要度マップ`, `高彩度アンカー`,
  `適応ディザリング`, `グラデーションブースト`, `彩度重み付け`, `ポストプロセス平滑化`, `平滑化重要度しきい値` の
  入力を無効化 (グレーアウト) し、これらが 256 色パレットと Reduced RGBA32 でのみ有効であることを注記として
  表示するようにしました。

### Python
- **変更:** README に記載漏れだった Palette256 のプロファイル / 自動チューニング項目、保護色、
  Reduced RGBA32 の項目を追記し、誤っていた分類を修正しました (#298)。

### Build / CI
- **修正:** CMake の差分ビルドで `Cargo.lock` だけが変わった場合に `pngx_bridge` が再ビルドされず、
  古い Rust クレートがリンクされたままになる問題を修正しました。ロックファイルをステージ対象の依存に
  追加しています (#298)。
- **変更:** パッケージマネージャを pnpm 12.3.4 に固定しました (`packageManager`)。Dockerfile も
  固定バージョンを導入し、ロックファイルに pnpm 自身の依存ブロックが記録されます (#298)。
- **変更:** Renovate: 組み込みの `rust-toolchain` マネージャと重複していたカスタム regex マネージャを
  削除しました (#298)。
- **変更:** Renovate: npm の更新は公開から 1 日待ってから提案するようにしました (`minimumReleaseAge`)。pnpm の
  既定のサプライチェーン検査に合わせ、生成されたロックファイルが `pnpm install --frozen-lockfile` を通るようにするためです。

### Documentation
- **追加:** `CHANGELOG.md` と `CHANGELOG_ja.md` を追加しました。`AGENTS.md` で、記載が必要な変更は
  両ファイルの Unreleased 節へ追記するよう定めています。
- **変更:** `AGENTS.md` にリポジトリ構成の全体、フォーマット規約、デフォルト値の定義場所を記載しました (#298)。

### Dependencies
- Rust 1.98.1, oxipng 10.2.1, wasm-bindgen 0.2.128, emsdk 6.0.9, Electron 44.3.0,
  `@vitejs/plugin-react` 6.1.1, `@types/react-dom` 19.2.7, pnpm/action-setup 6.1.0。

## [14.1.2] - 2026-08-31

### GUI
- **追加:** x64 ビルドが ARM64 変換環境 (macOS の Rosetta 2、Windows on ARM の x64 エミュレーション)
  で動作していることを検出し、ネイティブアーキテクチャを示す警告を表示します。同一バージョンの
  ネイティブビルドを更新として扱い、自動的に切り替えられるようにしました (#288)。
- **修正:** PNGX のリグレッション: `<select>` 要素やインポートしたプロファイルから文字列として保存された
  設定値がそのまま渡され、数値や真偽値の PNGX 設定が無視されることがありました。スキーマに基づく型変換で
  すべてのバックエンドに同じ設定が渡るようにしました (#288)。
- **修正:** ネイティブアドオン: 文字列で渡された数値の解釈、キャスト前の整数範囲チェック、スレッド数の
  検証を追加しました (#288)。

### Build / CI
- **追加:** Windows 向け更新メタデータ生成スクリプト (`utils/create_windows_update_metadata.mjs`) と
  テストを追加し、macOS と同様にアーキテクチャ別の `latest.yml` を公開します (#288)。
- **追加:** Node-API アドオンのテスト (`colopresso_native.test.mjs`) と、それを実行する CI ステップを
  追加しました (#288)。

### Dependencies
- Electron 44, Vite 8.2.2, pnpm 11.24.0, emsdk 6.0.8, Rust 1.98.0, `@vitejs/plugin-react` 6.1.0。

## [14.1.0] - 2026-08-14

### Build / CI
- **変更:** Valgrind を git submodule から外し、CI イメージではリリース tarball からビルドするようにしました。
  新バージョンは Renovate のカスタム datasource で追跡します (#266)。
- **変更:** 公開処理を壊した `pypa/gh-action-pypi-publish` の更新を一度取り消し、その後 1.14.2 を
  再適用しました (#275)。

### Dependencies
- Electron 43.4.0, Rust 1.97.1, oxipng 10.2.0, wasm-bindgen 0.2.127, emsdk 6.0.5, Unity 2.7.0,
  Vite 8.2.1, Rollup 5, pnpm 11.13.0, actions/setup-node v7 (#264, #265, #275)。

## [14.0.1] - 2026-07-14

### GUI
- **修正:** macOS arm64 の自動更新が誤った成果物を選択していました。リリース時にアーキテクチャ別の
  `latest-mac.yml` を書き出す `utils/create_macos_update_metadata.mjs` (テスト付き) を追加しました (#252)。

## [14.0.0] - 2026-07-14

### GUI
- **追加:** WebP / AVIF / PNG の変換が、WebAssembly ではなく libcolopresso から生成した Node-API
  ネイティブアドオン (`colopresso_native.node`) で行われるようになりました (#240)。
- **追加:** 変換スレッド数 (既定は利用可能スレッドの半分) と、WebP のマルチスレッドエンコード無効化の
  設定を追加しました (#240)。
- **変更:** パッケージはアーキテクチャごとにビルドします (`COLOPRESSO_ELECTRON_ARCH`)。x86_64 では CLI と
  Python Wheel に加えて Electron ビルドでも AVX2 が必須になりました。Linux 向け Electron パッケージは
  未対応です (#240)。

### JS/WASM
- **削除:** 分離型の nightly `wasm-bindgen` ビルドモードを削除しました。WebAssembly は Node.js ビルドと
  Electron のレガシーフォールバックとして残ります (#249)。

### Build / CI
- **追加:** ネイティブ Electron ビルド用の CMake モジュール `cmake/electron_app.cmake` と
  `cmake/electron_native_addon.cmake` を追加しました (#240)。
- **削除:** Rust nightly ツールチェーン定義と MemorySanitizer のビルドオプションを削除しました (#249)。

### Dependencies
- emsdk 6, cibuildwheel 4, electron-builder 26.15.3, Electron 42.4.1, wasm-bindgen 0.2.126,
  cbindgen 0.29.4, actions/checkout v7, Alpine 3.24 (#241)。

## [13.0.6] - 2026-06-11

### Dependencies
- Electron 42.4.0, electron-updater 6.8.9, electron-builder 26.15.2。

## [13.0.5] - 2026-06-08

### Build / CI
- **変更:** Renovate の Pull Request から起動するワークフローは、保護された environment による手動承認を
  待ってから実行されるようになりました。

### Dependencies
- Rust 1.96.0, cbindgen 0.29.3, Electron 42.3.3, Vite 8.0.16。

## [13.0.4] - 2026-05-28

### JS/WASM
- **修正:** nightly WebAssembly ビルドで `__heap_base` をエクスポートするようにしました (#216)。

### Build / CI
- **修正:** macOS の Electron パッケージングで arm64 と x64 の dmg / zip を electron-builder の個別呼び出しで
  生成するようにし、`pnpm-workspace.yaml` で `electron-winstaller` のビルドスクリプトを禁止しました (#216)。

### Dependencies
- libavif 1.4.2, Electron 42.3.0。

## [13.0.2] - 2026-05-21

### Dependencies
- Electron 42, wasm-pack 0.15.0, react-redux 9.3.0, `@reduxjs/toolkit` 2.12.0, Vite 8.0.13,
  Valgrind 3.27.1, emsdk 5.0.7, React 19.2.6。

## [13.0.1] - 2026-04-27

### JS/WASM
- **変更:** ビルドドキュメントに Emscripten ビルドマトリクスを記載しました。Node.js は統合型の安定版
  `wasm32-unknown-emscripten` `pngx_bridge` (Rayon 無効, `panic=abort`) を使い、Electron は
  `wasm-bindgen-rayon` によるスレッド対応の分離型 nightly `pngx_bridge.js` / `pngx_bridge_bg.wasm` を
  使う構成です。

### Dependencies
- Rust 1.95.0, oxipng 10.1.1, Electron 41.3.0, Valgrind 3.27.0, pnpm/action-setup v6, Vite 8.0.10。

## [13.0.0] - 2026-04-20

### GUI
- **削除:** Chrome 拡張 (`app/chrome`) と共有コード側の対応を削除し、GUI は Electron のみになりました (#165)。

### Build / CI
- **変更:** ツールチェーンを LLVM / clang 22 に移行し、Electron ビルドの修正と Rust nightly の更新を
  行いました (#165)。
- **追加:** Renovate の設定ファイルをリポジトリに追加しました (#165)。

### General
- **変更:** ライセンスを GPL-3.0 から GPL-3.0-or-later に変更しました (#165)。

### Dependencies
- Electron 41.2.1, libpng 1.6.58, TypeScript 6.0.3, rayon 1.12.0, emsdk 5.0.6, Vite 8.0.8。

## [12.3.3] - 2026-04-09

### Dependencies
- Vite 8.0.5 (セキュリティ) から 8.0.7, Electron 41.2.0, React 19.2.5, libpng 1.6.57,
  Debian trixie-20260406 ベースイメージ。

## [12.3.1] - 2026-04-06

### Dependencies
- emsdk 5.0.5, `@types/node` 24.12.2, `@types/chrome` 0.1.39。

## [12.3.0] - 2026-04-03

### GUI
- **変更:** 再起動が必要な設定変更で、ウィンドウの再読み込みではなくアプリケーション本体を再起動
  (`app.relaunch()`) するようになりました。保留中の更新確認は `localStorage` を介して再起動後も
  引き継がれます。UI の文言を「再読み込み」から「再起動」に変更しました (#143)。

### Dependencies
- Electron 41.1.1、lodash 4.18.1 と `@xmldom/xmldom` 0.8.12 (セキュリティ)。

## [12.2.4] - 2026-03-30

### Build / CI
- **修正:** テストのタイムアウトとカバレッジターゲットを修正しました。

### Dependencies
- Electron 41.1.0, libpng 1.6.56, Vite 8.0.3, actions/deploy-pages v5, actions/configure-pages v6。

## [12.2.3] - 2026-03-24

### GUI
- **変更:** Electron の preload スクリプトを専用の Vite 構成 (`vite.preload.config.ts`) でバンドルするようにしました。

### Build / CI
- **変更:** Valgrind テストのタイムアウトを延長しました。
- **変更:** zlib 1.3.2 に合わせて CMake オプションを更新しました (`ZLIB_BUILD_TESTING`, `ZLIB_INSTALL`,
  Windows での静的ライブラリ名の変更)。

### Dependencies
- Vite 8, TypeScript 6, `@vitejs/plugin-react` 6, Electron 41.0.3, libavif 1.4.1, zlib 1.3.2, emsdk 5.0.4,
  pnpm/action-setup v5。tar, rollup, ajv, minimatch, picomatch のセキュリティ更新。

## [12.2.2] - 2026-02-12

### Dependencies
- Electron 40.4.0, libpng 1.6.55, `@vitejs/plugin-react` 5.1.4。

## [12.2.1] - 2026-02-05

### Build / CI
- **変更:** wasm-bindgen ビルド向けに Rust nightly 1.95 を使用、LLVM apt リポジトリの信頼設定、
  `wasm-bindgen-cli` インストール時の rustup default 明示 (#81)。

### Dependencies
- emsdk 5, Electron 40.1.0, electron-builder 26.7.0, React 関連の更新。

## [12.2.0] - 2026-01-21

### Library
- **変更:** PNGX: `pngx_threads = 0` がスレッド数の自動決定を意味するようになりました。
- **変更:** Palette256 のアルファブリードを既定で無効にしました
  (`COLOPRESSO_PNGX_DEFAULT_PALETTE256_ALPHA_BLEED_ENABLE` が `false`)。GUI と Python の既定値も
  追従しています (#71)。

### GUI
- **修正:** PNGX エンコード経路のメモリリークを修正しました (#66)。
- **修正:** 変換のキャンセルが実行中の処理の完了を待たなくなりました (#66)。
- **修正:** カスタムプロトコルハンドラが `pathToFileURL` で URL を構築し、アプリケーションディレクトリ外の
  パスを拒否するようになりました (パストラバーサルは 403 を返します) (#66)。

### Python
- **追加:** Python バインディング (`python/`) を追加しました。CPython の stable ABI を用い、
  Windows / macOS / Linux (x64 / arm64) 向け Wheel として公開されます。`pip install colopresso` で
  WebP, AVIF, PNGX のエンコードが利用でき、C の設定構造体に対応する `Config` データクラスを提供します (#66)。

### Build / CI
- **変更:** Valgrind を別ジョブに分離しました。

### Documentation
- **変更:** README にネイティブ x86_64 ビルド (CLI, Python Wheel) の AVX2 必須要件を記載しました。

### Dependencies
- CI で Python 3.14 と cibuildwheel 3 を使用、React 型定義の更新。

## [12.1.1] - 2026-01-16

### Dependencies
- Electron 40, libpng 1.6.54, emsdk 4.0.23, Prettier 3.8.0, electron-updater 6.7.3, Vite 7.3.1。

## [12.1.0] - 2025-12-26

### Library
- **追加:** 公開 API: `cpres_get_compiler_version_string`, `cpres_get_rust_version_string`,
  `cpres_is_threads_enabled`, `cpres_get_default_thread_count`, `cpres_get_max_thread_count`。
- **変更:** SIMD による全体的な性能向上と、移植性のあるミューテックスの修正 (#52)。

### GUI
- **追加:** PNG (Palette256) のマルチスレッドオプション、変換のキャンセルボタン (Esc)、ファイルごとの
  変換時間 (ミリ秒) 表示、再起動が必要な設定の警告を含む「環境設定」セクション、設定リセット時の
  更新確認。変換時間の表示とキャンセルは Chrome 拡張でも利用できます (#52)。
- **変更:** GUI を共通の React コンポーネント、フック、変換ワーカーを中心に再構成しました。`pngx_bridge` の
  WebAssembly モジュールは専用ブリッジ経由で読み込みます (#52)。
- **修正:** Windows GUI の起動を修正しました。

### Build / CI
- **修正:** リリースワークフローのホットフィックス。

### Documentation
- **変更:** README を機能概要、フォーマットガイド、アプリケーション別の説明で全面的に書き直しました (#52)。

## [12.0.0] - 2025-12-22

### Library
- **追加:** PNGX Palette256 のチューニングオプション: ディザ下限付きのグラデーションプロファイル自動調整、
  アルファブリード (最大距離、不透明しきい値、ソフト上限)、プロファイルしきい値 (不透明率、
  グラデーション平均、彩度平均)、自動チューニングの上限 (速度上限、品質下限 / 目標)。いずれも
  `cpres_config_t` から指定できます (#36)。
- **追加:** ファイル I/O API なしでビルドするための `COLOPRESSO_WITH_FILE_OPS` CMake オプション。`datetime` と
  移植性ヘッダを `library/include/colopresso/` 配下に移動しました (#47)。
- **変更:** PNGX Palette256 と Limited RGBA4444 の画質を改善しました。エンコーダ内部 API を
  リファクタリングし、`pngx_limited4444.c` を `pngx_limited.c` に改名しました (#36, #42, #50)。

### CLI
- **追加:** Palette256 向けオプション `--gradient-profile`, `--alpha-bleed*`, `--gradient-*`, `--tune-*` (#36)。

### GUI
- **追加:** 詳細設定パネルに Palette256 のチューニングオプションを追加しました (#36)。
- **変更:** 自動更新の流れを「クリックでダウンロード、再起動でインストール」に変更しました (#42, #49)。

### Build / CI
- **変更:** Valgrind がメモリエラーを検出していても CI が通ってしまう問題 (#44) を受け、Valgrind は `main`
  ブランチでのみ実行するようにしました (#47)。MemorySanitizer の抑制ファイルを削除し、Valgrind の
  抑制ファイルに集約しています。

### Documentation
- **追加:** Valgrind 実行オプション (`COLOPRESSO_VALGRIND_*`) を README に記載しました (#47)。
- **変更:** ダウンロードページを改善しました (#49)。

### Dependencies
- electron-builder 26.4.0, emsdk 4.0.22, Vite 7.3.0, Electron 39.2.7, GitHub artifact actions。

## [11.0.1] - 2025-12-12

### GUI
- **修正:** 自動更新のダウンロード / 展開の進捗表示とインストールの流れを修正しました (#35)。
- **修正:** PNGX 変換後に元の PNG ファイルが削除されない問題を修正しました (#35)。
- **変更:** アプリケーション名を「colopresso」に統一しました (旧「Colopresso」) (#35)。

### Build / CI
- **修正:** Windows GUI のリリースワークフローを修正し、未使用の成果物を削除、macOS の zip ビルドを
  無効化しました (#35)。

### Documentation
- **修正:** ダウンロードページのレイアウトと既定言語を修正しました (#35)。

### Dependencies
- electron-builder 26.3.6。

## [11.0.0] - 2025-12-10

### Library
- **修正:** oxipng と libimagequant の表示バージョンが誤っていた問題を修正し、`build.rs` でビルド時に
  取得するようにしました (#29, #30)。
- **変更:** `pngx_bridge` から `konst` クレートを削除しました。

### GUI
- **追加:** `electron-updater` による自動更新。更新確認は 6 時間ごとに行われます (#23, #28)。
- **修正:** 出力形式が PNG の時に「元ファイルを削除」が機能しない問題を修正しました (#27, #28)。

### Build / CI
- **変更:** devcontainer から claude-code 拡張を削除しました。

### Documentation
- **追加:** GitHub Pages のダウンロードページ (`pages/index.html`) (#28)。

### Dependencies
- Vite 7.2.7, `@reduxjs/toolkit` 2.11.1, `@vitejs/plugin-react` 5.1.2, `@types/node` 24.10.2。

## [10.0.2] - 2025-12-08

### Security
- **[SECURITY]** **修正:** CVE-2025-66293 の修正のため libpng を 1.6.53 に更新しました。

### Dependencies
- oxipng 10, Electron 39.2.6, electron-builder 26.3.5。

## [10.0.1] - 2025-12-05

### Build / CI
- **変更:** Intel macOS のジョブで `macos-15-intel` ランナーと最新の NASM を使うようにしました。

### Documentation
- **追加:** README にプロジェクトアイコンとスクリーンショットを追加しました。

### Dependencies
- Electron 39.2.5, electron-builder 26.3.4, libpng 1.6.52, emsdk 4.0.21, React 19.2.1, Vite 7.2.6,
  Prettier 3.7.4, Alpine 3.23。

## [10.0.0] - 2025-11-26

初回公開リリース。

### Library
- `libcolopresso`: PNG を WebP (ロッシー / ロスレス)、AVIF (ロッシー / ロスレス)、最適化 PNG に変換する
  C99 ライブラリ。PNG モードはロスレス最適化 (メタデータ削除)、保護色対応の 256 色パレット減色、
  Reduced RGBA32 (自動 / 手動の目標色数、RGB / アルファのグリッドビット深度 1-8、重要度を考慮した
  ディザリング)、誤差拡散ディザと自動ディザ推定を備えた Limited RGBA4444。
- `pngx_bridge`: oxipng と libimagequant を呼び出す Rust ブリッジ。

### CLI
- OS のマルチスレッドと CPU 拡張命令を活用する Windows / Linux / macOS 向けコマンドラインコンバータ。

### GUI
- Electron デスクトップアプリ: ドロップまたは選択したフォルダ内の PNG をすべて変換、元ファイルの
  削除オプション、プロファイル対応。
- Chrome 拡張: ブラウザから直接ダウンロード、複数ファイルの ZIP アーカイブ出力 (任意)。

### JS/WASM
- Node.js 向け WebAssembly 版 CLI (`colopresso.js` / `colopresso.wasm`)。

### General
- フォーマットごとのパラメータを保存・エクスポート・インポートできるプロファイル機能。
