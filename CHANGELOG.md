# Changelog

Routine dependency bumps are summarized per release under "Dependencies"; only the versions
that matter for compatibility or security are called out.

Changes are grouped by build type: Library (libcolopresso and its public API), CLI, GUI
(Electron; the Chrome extension until 13.0.0), JS/WASM (Node.js and Emscripten builds), Python,
Build / CI, Documentation and General. Each entry is tagged Added, Changed, Fixed or Removed.
Security fixes are listed first in each release and marked **[SECURITY]**.

## [15.0.4] - 2026-12-28

### GUI
- **Fixed:** Optimizing the PNG files of a folder with "Delete original PNG files after folder processing"
  deleted both the original and the result if the extension was in capital letters, such as `image.PNG`.
  The result now takes the place of the original, as for `image.png`. The bug has existed since 11.0.0 and
  concerns only the output format PNG (#383).

## [15.0.3] - 2026-12-28

### Security
- **[SECURITY]** **Fixed:** GUI: Electron is updated from 45.5.0 to 45.8.2, which moves Chromium from
  156.0.8078.109 to 156.0.8078.159. Google lists the matching Chrome Extended Stable updates
  (156.0.8078.114, .129, .149, .157 and .159) with 203 security fixes: 21 rated critical, 167 high,
  9 medium and 6 low. The bundled Node.js goes from 24.22.3 to 24.24.0, a security release that fixes
  TLS, HTTP/2 and crypto issues (CVE-2026-143941, CVE-2026-143942, CVE-2026-143943, CVE-2026-143948
  and others, up to high). Electron 45.6.1, 45.7.0 and 45.8.0 also bring backported upstream fixes from
  ANGLE, Chromium, Dawn, dxc, ICU, leveldb, PDFium, Skia, V8 and WebRTC (#382).
- **[SECURITY]** **Fixed:** Build / CI: pnpm is updated from 12.23.0 to 12.31.0. Among other fixes, pnpm
  12.26.0 runs lifecycle scripts with `/bin/sh`, so a dependency that ships a bin named `sh` cannot
  replace the shell; pnpm 12.28.0 fixes a stack overflow on crafted JSON such as a malicious registry
  response (RUSTSEC-2026-0650); and pnpm 12.31.0 applies `minimumReleaseAge` to every version the
  registry dates, even when it leaves out the time of other versions (#382).
- **[SECURITY]** **Fixed:** Build / CI: vulnerable transitive build-tool dependencies are updated to
  patched releases: cross-spawn 7.1.2 (GHSA-ghv9-86vm-4v8m, critical, and two rated high: command and
  argument injection on Windows), tar 7.5.24 (GHSA-ph3c-p786-j4rp) and semver 5.7.3, 6.3.2 and 7.8.6
  (GHSA-rfgr-cjwv-66j6). Some advisories remain because the fixes are outside the ranges
  electron-builder 26 and its dependencies accept: the other tar advisories are fixed only in tar 8,
  and those of minimatch (GHSA-g3hv-75wg-m249, GHSA-c859-jr93-m5j4) only in minimatch 11 (#382).
- **[SECURITY]** **Changed:** GUI: electron-updater still brings semver 7.7.4, which has an advisory for
  a regular expression denial of service in range parsing (GHSA-rfgr-cjwv-66j6, medium), because it
  requires `~7.7.3`. Its code compares versions and does not appear to parse ranges; this was read from
  the source and not tested (#382).
- **[SECURITY]** **Fixed:** Build / CI: serde_json, which cbindgen uses to generate the C header of
  `pngx_bridge`, is updated from 1.0.154 to 1.0.157 (RUSTSEC-2026-0649, RUSTSEC-2026-0650,
  RUSTSEC-2026-0659). It is not linked into the library (#382).
- **[SECURITY]** **Fixed:** Build / CI: Valgrind, used by the Valgrind CI job and the Dev Container, is
  updated from 3.28.0 to 3.28.1, which fixes command injection through crafted library and PE paths
  (#382).

### GUI
- **Fixed:** In the advanced settings of PNG, switching the reduction type from Reduced RGBA32 back to
  Palette (256 colors) left the maximum number of colors at 2, so images were reduced to 2 colors. The
  value set before Reduced RGBA32 was selected is restored now, or 256 when there is none. Settings and
  profiles already saved with 2 colors are not changed; set them back to 256 if that was not intended
  (#379).
- **Fixed:** In the advanced settings of PNG, selecting Limited RGBA4444 or enabling "Auto estimate
  dithering" set the dither level to 0%, and it stayed at 0% after switching back. The level set before is
  restored now. Settings saved with automatic dithering do not contain that level, so they switch back to
  60%. Settings and profiles already saved with 0% are not changed; set the level again if that was not
  intended (#379).
- **Fixed:** A PNG dither level of 1% was applied as 100%. Settings that were saved as 100% this way stay
  at 100% (#379).
- **Fixed:** PNG profiles that store the dither level in the older 0.0-1.0 form were shown as 0% or 1% in
  the advanced settings, and applying them could change the level to 100%. They are shown and applied
  with their original level now (#379).
- **Changed:** The default AVIF speed is 6 instead of 5, the same as in the library, the CLI and Python.
  Encoding is faster, and the output differs from before. AVIF settings that were already applied, and
  saved profiles, keep their speed (#379).
- **Added:** The app keeps a copy of its settings in `exported-settings.json` in its user data folder:
  the settings, the selected format, the theme, the language, and the advanced settings and profiles of
  each format. The storage of Chromium cannot be read by other apps, so this lets a later version that is
  not based on Electron take the settings over. The file follows every change and a reset (#380).

### Build / CI
- **Changed:** The Valgrind suppression for the cached Rayon thread pools of `pngx_bridge` also matches the
  Rust 1.101 standard library, which defines `Arc` at another path (#382).
- **Removed:** The exemption of `electron@45.5.0` from pnpm's one-day `minimumReleaseAge`; its waiting
  period is over (#382).

### Documentation
- **Added:** README describes the copy of the GUI settings, `exported-settings.json`, and where to find it.
- **Fixed:** README still called the library C99-based; its sources are C11 since 15.0.0. The example in
  the Python README gave 1.4.0 as the libwebp version of 67072, which is 1.6.0.

### Dependencies
- Electron 45.8.2, pnpm 12.31.0, Rust 1.101.0, wasm-pack 0.15.2, emsdk 7.0.5, Valgrind 3.28.1, Alpine
  3.25, clang-format 23.1.8, Vite 8.4.6, `@vitejs/plugin-react` 6.4.0, TypeScript 7.1.2, Prettier
  3.10.3, playwright-core 1.66.1, `@reduxjs/toolkit` 2.17.0, react-redux 9.3.3, Rust crates in
  `Cargo.lock` (libdeflater 1.27.1, wasm-bindgen 0.2.131, cc 1.16.0 and others).

## [15.0.2] - 2026-11-25

### Security
- **[SECURITY]** **Fixed:** GUI: Electron is updated from 45.3.3 to 45.5.0, which moves Chromium from
  156.0.8078.100 to 156.0.8078.109. Google lists the matching Chrome Extended Stable update
  (156.0.8078.108/.109) with 79 security fixes: 3 rated critical (CVE-2026-118331, CVE-2026-118344,
  CVE-2026-118348), 70 high, 5 medium and 1 low. Electron 45.4.1 also brings backported upstream
  fixes from ANGLE, Chromium, Dawn, FFmpeg, PDFium and V8 (#367).
- **[SECURITY]** **Fixed:** Build / CI: pnpm is updated from 12.21.0 to 12.23.0. pnpm 12.22.0 checks the
  lockfile against `minimumReleaseAge` and `trustPolicy` again when a registry changes; it reused the
  result for the previous registry before. pnpm 12.23.0 no longer reads `otp` from config files, sends
  registry credentials only over HTTPS (or HTTP to loopback), applies `blockExoticSubdeps` to the
  lockfile, and patches its bundled picomatch (GHSA-fc5q-39xc-vjpf) (#367).

### Build / CI
- **Changed:** The exemption from pnpm's one-day `minimumReleaseAge` moves from `electron@45.3.3` to
  `electron@45.5.0`, so the Chromium security update is taken before the waiting period ends. The
  next dependency rollup removes it (#367).

### Documentation
- **Changed:** The `rollup-dependencies` skill takes a security release that is still within the
  one-day waiting period only after reviewing the diff of the published package against the current
  version and passing the GUI E2E test. Once CI passes, it handles the review comments of its pull
  request: it answers false positives of review bots with the evidence and resolves them, and fixes
  and pushes valid findings (#367).

### Dependencies
- Electron 45.5.0, pnpm 12.23.0, emsdk 7.0.1, `@reduxjs/toolkit` 2.15.0, Rust crates in `Cargo.lock`
  (cc 1.11.3, clap 4.6.9, hashbrown 0.17.2 and others).

## [15.0.1] - 2026-11-17

### Security
- **[SECURITY]** **Fixed:** GUI: Electron is updated from 45.2.3 to 45.3.3 (Chromium 156.0.8078.100).
  It updates the bundled Node.js from 24.22.2 to 24.22.3, a security release that fixes HTTP/2 and TLS
  issues (CVE-2026-123863, CVE-2026-123872 and others, rated high), and brings backported upstream
  security fixes from Chromium, V8, ANGLE, Dawn and Skia. It also stops trusting certificates issued by
  eMudhra's revoked RSA intermediates (#361).
- **[SECURITY]** **Fixed:** Build / CI: pnpm is updated from 12.18.0 to 12.21.0. pnpm 12.19.0 no longer
  prints registry credentials in the error for a tarball missing from the store in offline mode, and
  pnpm 12.20.0 removes undici 6 (CVE-2026-84947) from the bundled node-gyp (#361).
- **[SECURITY]** **Changed:** GUI: The app window stays on the app's own pages: navigation to other
  pages and new windows are refused, and the main process answers only requests from the app's pages
  (#362).
- **[SECURITY]** **Changed:** GUI: Converted files are written to a new file next to the output and
  then moved into place, and only to new paths or over regular files: an existing symbolic link at the
  output path is refused instead of followed (#362).

### Library
- **Changed:** Images with more than 268,435,456 pixels (16384 x 16384) are rejected with
  `CPRES_ERROR_INVALID_PNG`, like images wider or taller than 65536 pixels. WebP cannot encode
  images that large either (#362).
- **Changed:** PNGX checks the PNG signature and the IHDR dimensions against the same limits before
  quantizing or optimizing and returns `CPRES_ERROR_INVALID_PNG` for other input. The lossless
  optimizer no longer inflates more image data than an image of that size needs (#362).
- **Changed:** PNGX also rejects input with a chunk that declares a length above 2^31 - 1, the PNG
  maximum (#362).
- **Changed:** `cpres_read_file_to_memory()` rejects files larger than
  `COLOPRESSO_PNG_MAX_MEMORY_INPUT_SIZE` (512 MB) before reading them; the memory APIs rejected such
  input already (#362).
- **Changed:** `cpres_encode_*_file()` write the output to a new file next to it and then move it into
  place, so a failed write leaves an existing output unchanged and a symbolic link at the output path
  is replaced instead of followed (#362).
- **Added:** `colopresso_replace_file()` in `colopresso/portable.h`, which moves a file over another in
  one step (#362).
- **Fixed:** A `pngx_protected_colors_count` above 256 uses the first 256 colors, as documented.
  Palette256 quantization was skipped in that case (#362).
- **Fixed:** The Reduced RGBA32 mode and the WASM quantizer of `pngx_bridge` check the sizes of their
  buffers for overflow (#362).
- **Fixed:** The last error of each encoder and the context of the multi-step palette256 API (used by
  the WASM separation mode) are kept per thread; encodes on other threads overwrote them (#362).
- **Fixed:** The thread count an encode chooses with `pngx_threads` applies to the calling thread
  only, so encodes running at the same time no longer run the lossless optimizer with each other's
  thread count. At most four thread pools of different sizes are kept (#362).

### GUI
- **Fixed:** Imported and stored settings profiles are checked against the settings of the format: a
  value of the wrong type falls back to the format's default instead of being shown in the settings
  dialog, and protected colors need integer channels from 0 to 255 (#362).
- **Removed:** The unused `openExternal` function of the preload API (#362).

### Build / CI
- **Changed:** Windows builds also link `Synchronization.lib`: the Rust 1.100 standard library calls
  `WaitOnAddress` and `WakeByAddress*` directly, so linking `pngx_bridge` failed without it (#361).
- **Changed:** The Linux toolchain image (`Dockerfile`), used by the LinuxAndWasm CI jobs and the Dev
  Container, installs LLVM 23 (clang, clang-tidy, lld and the sanitizer runtimes) instead of LLVM 22
  (#361).
- **Added:** `electron@45.3.3` is exempted from pnpm's one-day `minimumReleaseAge`, so its security
  fixes are taken before the waiting period ends. The next dependency rollup removes the exemption
  (#361).

### Dependencies
- Electron 45.3.3, pnpm 12.21.0, Rust 1.100.0, LLVM 23 (Linux CI image), Vite 8.3.8,
  `@vitejs/plugin-react` 6.3.0, Prettier 3.10.1, playwright-core 1.65.1, Rust crates in `Cargo.lock`
  (cc 1.11.2, syn 3.0.10 and others).

## [15.0.0] - 2026-11-09

### Security
- **[SECURITY]** **Fixed:** GUI: Electron is updated from 44.7.2 to 45.2.3 (Chromium 156.0.8078.80).
  It mitigates the compromised eMudhra intermediate certificates (GHSA-jr5w-w6x2-84p9,
  CVE-2026-115570, high): with earlier versions, an attacker able to intercept network traffic could
  impersonate a TLS server, such as the update server, to the app. It also brings backported upstream
  security fixes from Chromium, V8, ANGLE, Dawn, FFmpeg, PDFium and Skia (#350).
- **[SECURITY]** **Fixed:** Library: zlib is updated from 1.3.2 to 1.4, which fixes memory safety
  issues in inflate, deflate, the gzip functions and minizip (CVE-2026-85091 and others) (#350).
- **[SECURITY]** **Fixed:** Library: the AVIF encoder is built with libaom v3.15.3 instead of v3.14.1,
  which libavif v1.4.2 fetches. libaom v3.15.x fixes memory safety issues found by fuzzing and audits,
  including a heap double-free in multi-threaded encoding. CMake declares libaom before libavif only
  while the libavif submodule pins an older tag, so the override stops applying once a libavif release
  catches up (#350).
- **[SECURITY]** **Fixed:** Library: crossbeam-epoch, which the native builds link through rayon, is
  updated from 0.9.18 to 0.9.21 (RUSTSEC-2026-0204) (#350).
- **[SECURITY]** **Fixed:** GUI: electron-updater is updated from 6.8.9 to 6.8.12. It rejects cached
  update file names that are missing or contain a path, and no longer sends credential headers to
  another origin when a differential download is redirected (#350).
- **[SECURITY]** **Fixed:** Build / CI: pnpm 12.18.0 includes the security fixes of pnpm 12.15.0 and
  12.16.0 (zstd decompression, a timing leak in signing, and packages whose registry metadata names
  another package) (#350).
- **[SECURITY]** **Fixed:** Build / CI: vulnerable transitive build-tool dependencies (undici,
  fast-uri) are updated to patched releases. minimatch, used by electron-builder, still has an
  advisory (GHSA-g3hv-75wg-m249) that is fixed only in minimatch 11, which electron-builder does not
  accept yet. The sprintf-js advisory noted in 14.2.2 has been withdrawn (#350).
- **[SECURITY]** **Fixed:** Build / CI: the pinned `dtolnay/rust-toolchain` action no longer
  interpolates its inputs directly into shell commands (#350).

### Library
- **Changed:** `pngx_threads` values above the number of logical CPUs are clamped to it (#353).
- **Fixed:** Non-finite `webp_quality`, `webp_target_psnr` and `avif_quality` values return
  `CPRES_ERROR_INVALID_PARAMETER` instead of reaching the encoders (#353).
- **Fixed:** PNGX palette256 quantization no longer fails when exactly 256 protected colors are given
  and chroma anchors are enabled (#353).
- **Fixed:** The color ranking of the Reduced RGBA32 mode uses a consistent comparison for sorting
  (#353).
- **Fixed:** `cpres_encode_*_file()` return `CPRES_ERROR_IO` when the output file cannot be closed
  (for example, when the disk is full) and remove the partially written file; they reported success
  before (#353).
- **Added:** `colopresso_remove_regular_file()` in `colopresso/portable.h`: removes a path only when it
  is a regular file (not a device, a FIFO or a symbolic link). The file APIs and the CLI use it to
  remove a partially written output file (#353).

### CLI
- **Fixed:** Numeric options reject `nan`, `inf`, leading spaces and a leading `+`.
  `--quality <min>-<max>` no longer accepts trailing text, `--protect-color` accepts hexadecimal
  digits only (signs and spaces inside a color were accepted), and a failed write removes the
  partially written output file (#353).

### GUI
- **Changed:** The GUI runs on Electron 45 (Chromium 156, Node.js 24.22) instead of Electron 44
  (#350).

### JS/WASM
- **Changed:** The Emscripten (Node.js / WebAssembly) builds use Emscripten 7.0.0 (was 6.0.12), whose
  libc++, libunwind and compiler-rt come from LLVM 23.1.3 (#350).

### Python
- **Fixed:** Non-finite floats and integers outside the C `int` range raise `ValueError` /
  `OverflowError` instead of being passed on or truncated, and the configuration is read from a
  snapshot of the dictionary and of the protected color list (#353).

### Build / CI
- **Changed:** Windows builds link zlib 1.4's static library under its new MSVC name, `libzs.lib`
  (was `zs.lib`) (#350).
- **Fixed:** Electron packaging passes the project directory to electron-builder explicitly. On the
  Windows CI runner, electron-builder was started in the build directory and failed with "Cannot find
  package.json" (#350).
- **Removed:** The `electron@44.7.2` exemption from pnpm's `minimumReleaseAge`, which is no longer
  needed (#350).
- **Added:** CI runs a GUI end-to-end smoke test of the packaged Electron app on Windows (x64, arm64)
  and macOS (Apple Silicon): WebP, AVIF and PNGX conversions through the folder flow, a dropped file
  and a dropped batch saved as a ZIP. Screenshots and logs are uploaded as artifacts. The macOS Intel
  job only builds the app and tests the native addon, because the app repeatedly stopped responding
  during the test on that runner. `pnpm run e2e:electron` runs it locally, and `playwright-core` is a
  new devDependency (#352).
- **Changed:** CI runs on macOS 26 (`macos-26`, `macos-26-intel`) and Ubuntu 26.04 (`ubuntu-26.04`,
  `ubuntu-26.04-arm`), and release Linux jobs on Ubuntu 26.04. Release macOS jobs stay on macOS 15
  because the binaries have no deployment target and would otherwise require the newer macOS. CI job
  names label macOS as Intel / Apple Silicon, Windows as x64 / arm64 and Linux as amd64 / arm64 (#352).
- **Changed:** Renovate also updates runner labels set in workflow matrices, except the macOS runners
  of release builds (#352).
- **Changed:** Pull requests that only change the Electron app or shared UI (`app/`), JS dependencies or
  documents skip the library, CLI, WebAssembly and Python wheel jobs; the Electron jobs and their E2E
  still run. Pushes and manual runs always run every job (#352).
- **Changed:** The CI and release Electron jobs cache what Electron and electron-builder download from
  GitHub (Electron itself and tools such as NSIS and the DMG builder), keyed by OS, architecture,
  Electron and electron-builder versions, so builds no longer fail whenever GitHub answers with 504
  Gateway Time-out. The cache is saved right after the build, before tests run. Jobs that build the Rust
  bridge also cache the Cargo registry. A failed Electron architecture no longer cancels the other (#352).
- **Changed:** CI and release jobs no longer clone libaom from aomedia.googlesource.com on every build:
  they restore the checkout of the tag in use into `.cache/libaom/<tag>` from the Actions cache and
  clone it only on a cache miss. CMake builds from such a checkout when it is present. The libaom
  version logic moved to `cmake/libaom.cmake`, which `cmake -P cmake/libaom.cmake` runs to print the
  tag (#352).
- **Changed:** The Linux CI job runs its modes (native, ASan, UBSan and the integrated Node.js /
  WebAssembly build) as separate parallel jobs for each architecture, such as
  `LinuxAndWasm (amd64, asan)`, instead of one after another (#352).
- **Changed:** `Dockerfile` has a new `toolchain` stage with the compilers and SDKs (GCC, LLVM 22,
  Rust, Emscripten and ccache), which `builder` and `devcontainer` build on. It reads only
  `rust-toolchain.toml` and the scripts of the `third_party/emsdk` submodule, so CI keeps its layers in
  the Actions cache and rebuilds them only when the toolchain changes; the Alpine image of the Linux
  CLI job is cached the same way. The Emscripten SDK is installed in `/opt/emsdk` instead of
  `/project/third_party/emsdk`, and `EMSDK_VERSION=0` (the default) installs the release the submodule
  is pinned to without reading its Git metadata (#352).
- **Changed:** Container builds in CI compile C and C++ through ccache. Each architecture and mode
  keeps its ccache directory in the Actions cache, keyed by the submodule commits and the Dockerfile.
  Image layers and ccache directories are saved only by pushes and manual runs; pull requests reuse
  those of main (#352).
- **Changed:** A push to main or a manual run is no longer cancelled by a later one; only an outdated
  run of a pull request is cancelled. The CI workflow's `GITHUB_TOKEN` is read-only
  (`contents: read`). The release workflow keeps `contents: write`, and its code signing, which uses
  secrets, is unaffected (#352).
- **Changed:** CI and release jobs fetch the Electron zip, its `SHASUMS256.txt` and the
  `virtualenv.pyz` that cibuildwheel uses on Windows and macOS through the GitHub API with the job
  token, and put them where electron-builder and cibuildwheel look first. electron-builder downloaded
  `SHASUMS256.txt` from github.com anonymously on every build, even with the zip cached, and
  cibuildwheel downloaded `virtualenv.pyz` on every run, so both failed while GitHub answered anonymous
  requests with 504 Gateway Time-out. The tools electron-builder downloads (such as NSIS and the DMG
  builder) are still fetched anonymously, but only on a cache miss (#352).
- **Changed:** The C sources are compiled as C11 without GNU extensions (was C99). MSVC builds use
  `/std:c11`, which needs Visual Studio 2019 16.8 or later (#353).
- **Changed:** The C sources follow new coding conventions (4-space indentation, 100 columns,
  declarations at the top of each function in a fixed order, macros at the top of each file; see
  AGENTS.md). A new Style job checks them with `utils/check_style.py` and clang-format 23 (#353).

### Documentation
- **Added:** `.claude/skills/rollup-dependencies`, a Claude Code skill (`/rollup-dependencies`) for
  dependency rollups: inventory, security review, updates, builds on each platform, CHANGELOG and
  PR preparation (#350).
- **Added:** `.claude/skills/colopresso-electron-e2e`, a Claude Code skill (`/colopresso-electron-e2e`)
  for driving the packaged Electron app and debugging GUI issues (#352).
- **Added:** `SECURITY.md` (and `SECURITY_ja.md`) describes the supported versions and how to report a
  vulnerability privately (#353).

### Dependencies
- Electron 45.2.3, electron-updater 6.8.12, electron-builder 26.18.1, Vite 8.3.6, pnpm 12.18.0,
  emsdk 7.0.0, Rust 1.99.1, zlib 1.4, libaom 3.15.3, wasm-pack 0.15.1, wasm-bindgen 0.2.130,
  React 19.3.1, react-redux 9.3.1, `@reduxjs/toolkit` 2.14.0, `@vitejs/plugin-react` 6.2.1, tslib
  2.9.1, Valgrind 3.28.0 (CI), pnpm/action-setup 6.1.1, pypa/gh-action-pypi-publish 1.14.3.

## [14.2.2] - 2026-10-15

### Security
- **[SECURITY]** **Fixed:** GUI: Electron 44.7.2 brings backported upstream security fixes from Chromium
  (152.0.7977.149), V8, ANGLE, Skia, Dawn, WebRTC, PDFium and fontconfig (#337).
- **[SECURITY]** **Fixed:** GUI: js-yaml, which electron-updater bundles to parse update metadata, is
  updated from 4.2.0 to 4.3.2 to fix CPU exhaustion advisories (GHSA-52cp-r559-cp3m,
  GHSA-5p4m-2wfm-xmqj, GHSA-2883-xcg3-v3hh) (#337).
- **[SECURITY]** **Fixed:** Build / CI: vulnerable transitive build-tool dependencies (tar, undici,
  @xmldom/xmldom, fast-uri, http-cache-semantics, brace-expansion, source-map-js) are updated to
  patched releases. sprintf-js still has an open advisory without a fixed release (#337).

### Build / CI
- **Changed:** The CI and release Python wheel jobs run cibuildwheel and the Windows/macOS wheel
  smoke test on Python 3.15 (was 3.14). Published wheels remain `cp310-abi3` (#337).
- **Changed:** `pnpm-workspace.yaml` exempts `electron@44.7.2` from pnpm's one-day
  `minimumReleaseAge` so the security release above can be installed before the window passes. Only
  that exact version is exempted; the entry can be dropped once it ages out (#337).

### Dependencies
- Electron 44.7.2, Vite 8.3.4, pnpm 12.13.0, emsdk 6.0.12, Rust 1.99.0, `@vitejs/plugin-react` 6.1.2,
  `@reduxjs/toolkit` 2.13.0, `@types/node` 24.19.2, Prettier 3.9.10, actions/setup-node 7.1.0.

## [14.2.1] - 2026-09-29

### Security
- **[SECURITY]** **Fixed:** Library: libpng is updated from 1.6.58 to 1.6.59, which fixes
  CVE-2026-46675 (medium; use-after-free of zlib input in `png_read_end` after incomplete zTXt, iTXt
  or iCCP decompression) and a double free of `png_struct` members after an allocation failure
  (#316).
- **[SECURITY]** **Fixed:** GUI: Electron 44.4.5 brings backported upstream security fixes from
  Chromium, V8, ANGLE, Dawn, PDFium and Skia (#289, #309, #311).

### Dependencies
- Electron 44.4.5, Vite 8.3.1, pnpm 12.6.0, emsdk 6.0.10, libpng 1.6.59, wasm-bindgen 0.2.129,
  React 19.3.0, `@types/node` 24.19.0, Prettier 3.9.9, Ubuntu 26.04 (coverage job runner).

## [14.2.0] - 2026-09-10

### Library
- **Fixed:** PNGX (Palette256): the saliency-map option had no effect while post-process
  smoothing was enabled, because the importance map built for smoothing was always handed to the
  quantizer. The map now reaches libimagequant only when the saliency map is enabled, and a
  regression test guards the behavior (#298).
- **Fixed:** Emscripten log path: the `#if` guard mixed a runtime variable into a preprocessor
  condition; it now checks build flags only (#298).

### CLI
- **Added:** PNGX quality toggles that were GUI-only can now be set from the command line:
  `--[no-]saliency-map`, `--[no-]chroma-anchor`, `--[no-]adaptive-dither`,
  `--[no-]gradient-boost`, `--[no-]chroma-weight` and `--[no-]smooth`. Defaults follow the
  library defaults, and help text now derives defaults from the public header (#298).
- **Changed:** The CLI no longer includes internal library headers; boolean toggles are table
  driven (#298).
- **Changed:** With `--type limited`, the saliency map, chroma anchor, adaptive dither, gradient
  boost, chroma weight and smoothing options are always forced off because Limited RGBA4444 never
  uses them. Their `--no-*` forms are accepted; enabling any of them (`--saliency-map`,
  `--chroma-anchor`, `--adaptive-dither`, `--gradient-boost`, `--chroma-weight`, `--smooth`) is
  rejected with an error unless a later `--no-*` turns it off again.

### GUI
- **Changed:** Selecting Limited RGBA4444 in the advanced settings disables the saliency map,
  high chroma anchor, adaptive dithering, gradient boost, chroma weighting, post-process smoothing
  and smoothing cutoff controls and explains that they apply only to the 256-color palette and
  Reduced RGBA32 modes.

### Python
- **Changed:** README documents all Palette256 profile/tune parameters, protected colors and the
  Reduced RGBA32 parameters that were previously missing or misplaced (#298).

### Build / CI
- **Fixed:** Incremental CMake builds did not rebuild `pngx_bridge` when only `Cargo.lock`
  changed, so stale Rust crates could remain linked. The lock file is now part of the staging
  inputs (#298).
- **Changed:** pnpm 12.3.4 is the pinned package manager (`packageManager`); the Dockerfile
  installs the pinned version and the lock file records pnpm's own dependency block (#298).
- **Changed:** Renovate: removed the custom Rust toolchain regex manager that duplicated the
  built-in `rust-toolchain` manager (#298).
- **Changed:** Renovate: npm updates wait one day after publication (`minimumReleaseAge`), matching
  pnpm's default supply-chain policy so generated lockfiles pass `pnpm install --frozen-lockfile`.

### Documentation
- **Added:** `CHANGELOG.md` and `CHANGELOG_ja.md`; `AGENTS.md` requires notable changes to be
  recorded in their Unreleased sections.
- **Changed:** `AGENTS.md` describes the full repository layout, formatting rules and the
  location of default values (#298).

### Dependencies
- Rust 1.98.1, oxipng 10.2.1, wasm-bindgen 0.2.128, emsdk 6.0.9, Electron 44.3.0,
  `@vitejs/plugin-react` 6.1.1, `@types/react-dom` 19.2.7, pnpm/action-setup 6.1.0.

## [14.1.2] - 2026-08-31

### GUI
- **Added:** Detects an x64 build running under ARM64 translation (Rosetta 2 on macOS, x64
  emulation on Windows on ARM), shows a warning with the native architecture, and treats the
  same version's native build as an available update so the app can switch automatically (#288).
- **Fixed:** PNGX regression: option values persisted as strings (from `<select>` elements or
  imported profiles) were passed through unchanged, so numeric and boolean PNGX settings could
  be ignored. Schema-based coercion now normalizes every backend's input (#288).
- **Fixed:** Native addon: numeric options given as strings are parsed, integer ranges are
  checked before casting, and thread counts are validated (#288).

### Build / CI
- **Added:** Windows update metadata generator (`utils/create_windows_update_metadata.mjs`)
  with tests, so per-architecture `latest.yml` files are published like the macOS ones (#288).
- **Added:** Node-API addon test suite (`colopresso_native.test.mjs`) and a CI step that runs
  it (#288).

### Dependencies
- Electron 44, Vite 8.2.2, pnpm 11.24.0, emsdk 6.0.8, Rust 1.98.0, `@vitejs/plugin-react` 6.1.0.

## [14.1.0] - 2026-08-14

### Build / CI
- **Changed:** Valgrind is no longer a git submodule; the CI image builds it from the release
  tarball and Renovate tracks new versions through a custom datasource (#266).
- **Changed:** Reverted a `pypa/gh-action-pypi-publish` bump that broke publishing, then
  re-applied 1.14.2 (#275).

### Dependencies
- Electron 43.4.0, Rust 1.97.1, oxipng 10.2.0, wasm-bindgen 0.2.127, emsdk 6.0.5, Unity 2.7.0,
  Vite 8.2.1, Rollup 5, pnpm 11.13.0, actions/setup-node v7 (#264, #265, #275).

## [14.0.1] - 2026-07-14

### GUI
- **Fixed:** Auto-update on macOS arm64 picked the wrong artifact. A new
  `utils/create_macos_update_metadata.mjs` script (with tests) writes per-architecture
  `latest-mac.yml` files during release (#252).

## [14.0.0] - 2026-07-14

### GUI
- **Added:** WebP, AVIF and PNG are encoded through a native Node-API addon
  (`colopresso_native.node`) built from libcolopresso, instead of WebAssembly (#240).
- **Added:** Settings for the conversion thread count (default: half of the available threads)
  and for disabling multithreaded WebP encoding (#240).
- **Changed:** Packages are built per architecture (`COLOPRESSO_ELECTRON_ARCH`); AVX2 is now
  required on x86_64 for the Electron build as well as CLI and Python wheels. Linux Electron
  packaging is not supported (#240).

### JS/WASM
- **Removed:** The separated nightly `wasm-bindgen` build mode. WebAssembly remains for the
  Node.js build and as a legacy Electron fallback (#249).

### Build / CI
- **Added:** CMake modules `cmake/electron_app.cmake` and `cmake/electron_native_addon.cmake`
  for the native Electron build (#240).
- **Removed:** Rust nightly toolchain files and the MemorySanitizer build option (#249).

### Dependencies
- emsdk 6, cibuildwheel 4, electron-builder 26.15.3, Electron 42.4.1, wasm-bindgen 0.2.126,
  cbindgen 0.29.4, actions/checkout v7, Alpine 3.24 (#241).

## [13.0.6] - 2026-06-11

### Dependencies
- Electron 42.4.0, electron-updater 6.8.9, electron-builder 26.15.2.

## [13.0.5] - 2026-06-08

### Build / CI
- **Changed:** Workflows triggered by Renovate pull requests now wait for manual approval
  through a protected environment before running.

### Dependencies
- Rust 1.96.0, cbindgen 0.29.3, Electron 42.3.3, Vite 8.0.16.

## [13.0.4] - 2026-05-28

### JS/WASM
- **Fixed:** The nightly WebAssembly build exports `__heap_base` (#216).

### Build / CI
- **Fixed:** macOS Electron packaging emits dmg and zip for arm64 and x64 through separate
  electron-builder invocations; the `electron-winstaller` build script is disallowed in
  `pnpm-workspace.yaml` (#216).

### Dependencies
- libavif 1.4.2, Electron 42.3.0.

## [13.0.2] - 2026-05-21

### Dependencies
- Electron 42, wasm-pack 0.15.0, react-redux 9.3.0, `@reduxjs/toolkit` 2.12.0, Vite 8.0.13,
  Valgrind 3.27.1, emsdk 5.0.7, React 19.2.6.

## [13.0.1] - 2026-04-27

### JS/WASM
- **Changed:** Build documentation describes the Emscripten build matrix: Node.js uses the
  integrated stable `wasm32-unknown-emscripten` `pngx_bridge` (Rayon disabled, `panic=abort`),
  while Electron used the separated nightly `pngx_bridge.js` / `pngx_bridge_bg.wasm` assets with
  `wasm-bindgen-rayon` threading.

### Dependencies
- Rust 1.95.0, oxipng 10.1.1, Electron 41.3.0, Valgrind 3.27.0, pnpm/action-setup v6, Vite 8.0.10.

## [13.0.0] - 2026-04-20

### GUI
- **Removed:** Chrome extension (`app/chrome`) and its shared-code hooks; the GUI is Electron
  only (#165).

### Build / CI
- **Changed:** Toolchain moved to LLVM/clang 22; Electron build fixes and Rust nightly bump (#165).
- **Added:** Renovate configuration in the repository (#165).

### General
- **Changed:** License changed from GPL-3.0 to GPL-3.0-or-later (#165).

### Dependencies
- Electron 41.2.1, libpng 1.6.58, TypeScript 6.0.3, rayon 1.12.0, emsdk 5.0.6, Vite 8.0.8.

## [12.3.3] - 2026-04-09

### Dependencies
- Vite 8.0.5 (security) then 8.0.7, Electron 41.2.0, React 19.2.5, libpng 1.6.57,
  Debian trixie-20260406 base image.

## [12.3.1] - 2026-04-06

### Dependencies
- emsdk 5.0.5, `@types/node` 24.12.2, `@types/chrome` 0.1.39.

## [12.3.0] - 2026-04-03

### GUI
- **Changed:** Settings that require a restart now relaunch the application
  (`app.relaunch()`) instead of reloading the window, and the pending update check survives
  the restart through `localStorage`. UI wording changed from "reload" to "restart" (#143).

### Dependencies
- Electron 41.1.1, lodash 4.18.1 and `@xmldom/xmldom` 0.8.12 (security).

## [12.2.4] - 2026-03-30

### Build / CI
- **Fixed:** Test timeouts and the coverage target.

### Dependencies
- Electron 41.1.0, libpng 1.6.56, Vite 8.0.3, actions/deploy-pages v5, actions/configure-pages v6.

## [12.2.3] - 2026-03-24

### GUI
- **Changed:** The Electron preload script is bundled by a dedicated Vite config
  (`vite.preload.config.ts`).

### Build / CI
- **Changed:** Valgrind test timeouts raised.
- **Changed:** zlib 1.3.2 required updated CMake options (`ZLIB_BUILD_TESTING`, `ZLIB_INSTALL`,
  new static library name on Windows).

### Dependencies
- Vite 8, TypeScript 6, `@vitejs/plugin-react` 6, Electron 41.0.3, libavif 1.4.1, zlib 1.3.2,
  emsdk 5.0.4, pnpm/action-setup v5; security bumps for tar, rollup, ajv, minimatch, picomatch.

## [12.2.2] - 2026-02-12

### Dependencies
- Electron 40.4.0, libpng 1.6.55, `@vitejs/plugin-react` 5.1.4.

## [12.2.1] - 2026-02-05

### Build / CI
- **Changed:** Rust nightly 1.95 for the wasm-bindgen build, LLVM apt repository trust handling,
  explicit rustup default when installing `wasm-bindgen-cli` (#81).

### Dependencies
- emsdk 5, Electron 40.1.0, electron-builder 26.7.0, React monorepo update.

## [12.2.0] - 2026-01-21

### Library
- **Changed:** PNGX: `pngx_threads = 0` now means automatic thread count.
- **Changed:** Palette256 alpha bleed is disabled by default
  (`COLOPRESSO_PNGX_DEFAULT_PALETTE256_ALPHA_BLEED_ENABLE` is `false`); GUI and Python defaults
  follow (#71).

### GUI
- **Fixed:** Memory leak in the PNGX encoder path (#66).
- **Fixed:** Cancelling a conversion no longer waits for in-flight work to finish (#66).
- **Fixed:** The custom protocol handler builds URLs with `pathToFileURL` and rejects paths
  outside the application directory (path traversal returns 403) (#66).

### Python
- **Added:** Python bindings (`python/`), published as wheels for Windows, macOS and Linux
  (x64/arm64) using the CPython stable ABI. `pip install colopresso` exposes WebP, AVIF and PNGX
  encoding with a `Config` dataclass mirroring the C configuration (#66).

### Build / CI
- **Changed:** Valgrind runs in a separate job.

### Documentation
- **Changed:** README states the AVX2 requirement for native x86_64 builds (CLI, Python wheels).

### Dependencies
- Python 3.14 and cibuildwheel 3 in CI, React types updates.

## [12.1.1] - 2026-01-16

### Dependencies
- Electron 40, libpng 1.6.54, emsdk 4.0.23, Prettier 3.8.0, electron-updater 6.7.3, Vite 7.3.1.

## [12.1.0] - 2025-12-26

### Library
- **Added:** Public API: `cpres_get_compiler_version_string`, `cpres_get_rust_version_string`,
  `cpres_is_threads_enabled`, `cpres_get_default_thread_count`, `cpres_get_max_thread_count`.
- **Changed:** SIMD acceleration improves overall performance; portable mutex fix (#52).

### GUI
- **Added:** PNG (Palette256) multithreading option, conversion cancel button (Esc), per-file
  conversion time in milliseconds, "environment settings" section with restart-required
  warnings, and an update check when settings are reset. Conversion time and cancel are also
  available in the Chrome extension (#52).
- **Changed:** GUI restructured around shared React components, hooks and a conversion worker;
  the `pngx_bridge` WebAssembly module is loaded through a dedicated bridge (#52).
- **Fixed:** Windows GUI startup fixes.

### Build / CI
- **Fixed:** Release workflow hotfix.

### Documentation
- **Changed:** README rewritten with a feature overview, format guide and per-application
  sections (#52).

## [12.0.0] - 2025-12-22

### Library
- **Added:** PNGX Palette256 tuning options: gradient-profile auto tuning with dither floor,
  alpha bleed (max distance, opaque threshold, soft limit), profile thresholds (opaque ratio,
  gradient mean, saturation mean) and auto-tune limits (speed max, quality floor/target), all
  exposed in `cpres_config_t` (#36).
- **Added:** `COLOPRESSO_WITH_FILE_OPS` CMake option to build without file I/O APIs; `datetime`
  and portability headers moved under `library/include/colopresso/` (#47).
- **Changed:** PNGX Palette256 and Limited RGBA4444 quality improvements; internal encoder APIs
  refactored and `pngx_limited4444.c` renamed to `pngx_limited.c` (#36, #42, #50).

### CLI
- **Added:** Palette256 options `--gradient-profile`, `--alpha-bleed*`, `--gradient-*` and
  `--tune-*` (#36).

### GUI
- **Added:** Palette256 tuning options in the advanced settings panel (#36).
- **Changed:** Auto-update flow: click to download, then restart to install (#42, #49).

### Build / CI
- **Changed:** Valgrind runs only on `main` after CI passed despite memory errors (#44, #47);
  MemorySanitizer suppressions removed in favor of Valgrind suppressions.

### Documentation
- **Added:** Valgrind runner options (`COLOPRESSO_VALGRIND_*`) documented in README (#47).
- **Changed:** Download page improvements (#49).

### Dependencies
- electron-builder 26.4.0, emsdk 4.0.22, Vite 7.3.0, Electron 39.2.7, GitHub artifact actions.

## [11.0.1] - 2025-12-12

### GUI
- **Fixed:** Auto-update: download/extract progress reporting and install flow (#35).
- **Fixed:** Original PNG files were not removed after PNGX conversion (#35).
- **Changed:** Application name unified as "colopresso" (was "Colopresso") (#35).

### Build / CI
- **Fixed:** Release workflow for the Windows GUI; unused artifacts removed and macOS zip build
  disabled (#35).

### Documentation
- **Fixed:** Download page layout and default language (#35).

### Dependencies
- electron-builder 26.3.6.

## [11.0.0] - 2025-12-10

### Library
- **Fixed:** Reported oxipng and libimagequant versions were wrong; versions are now read at
  build time by `build.rs` (#29, #30).
- **Changed:** `konst` crate removed from `pngx_bridge`.

### GUI
- **Added:** Auto-update through `electron-updater`, with update checks every 6 hours (#23, #28).
- **Fixed:** "Delete original file" did not work when the output format was PNG (#27, #28).

### Build / CI
- **Changed:** claude-code extension removed from the devcontainer.

### Documentation
- **Added:** GitHub Pages download page (`pages/index.html`) (#28).

### Dependencies
- Vite 7.2.7, `@reduxjs/toolkit` 2.11.1, `@vitejs/plugin-react` 5.1.2, `@types/node` 24.10.2.

## [10.0.2] - 2025-12-08

### Security
- **[SECURITY]** **Fixed:** libpng updated to 1.6.53 to fix CVE-2025-66293.

### Dependencies
- oxipng 10, Electron 39.2.6, electron-builder 26.3.5.

## [10.0.1] - 2025-12-05

### Build / CI
- **Changed:** Intel macOS jobs use the `macos-15-intel` runner and the latest NASM.

### Documentation
- **Added:** Project icon and screenshots in README.

### Dependencies
- Electron 39.2.5, electron-builder 26.3.4, libpng 1.6.52, emsdk 4.0.21, React 19.2.1,
  Vite 7.2.6, Prettier 3.7.4, Alpine 3.23.

## [10.0.0] - 2025-11-26

Initial public release.

### Library
- `libcolopresso`: C99 library converting PNG to WebP (lossy/lossless), AVIF (lossy/lossless)
  and optimized PNG. PNG modes: lossless optimization (metadata removal), 256-color palette
  quantization with protected colors, Reduced RGBA32 (auto or manual color targets, RGB/alpha
  grid bit depth 1-8, importance-aware dithering) and Limited RGBA4444 with error-diffusion
  dithering and auto-dither heuristics.
- `pngx_bridge`: Rust bridge to oxipng and libimagequant.

### CLI
- Command-line converter for Windows, Linux and macOS using OS-level multithreading and CPU
  extensions.

### GUI
- Electron desktop app: converts every PNG in a dropped or selected folder, optional deletion
  of originals, profile support.
- Chrome extension: direct downloads from the browser, optional ZIP archive for multiple files.

### JS/WASM
- Node.js WebAssembly build of the CLI (`colopresso.js` / `colopresso.wasm`).

### General
- Profile system to save, export and import per-format parameters.
