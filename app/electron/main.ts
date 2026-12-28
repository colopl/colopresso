/*
 * SPDX-License-Identifier: GPL-3.0-or-later
 *
 * This file is part of colopresso
 *
 * Copyright (C) 2025-2026 COLOPL, Inc.
 *
 * Author: Go Kudo <g-kudo@colopl.co.jp>
 * Developed with AI (LLM) code assistance. See `NOTICE` for details.
 */

import { app, BrowserWindow, dialog, ipcMain, net, protocol, session } from 'electron';
import type { FileFilter, IpcMainInvokeEvent, MessageBoxOptions, MessageBoxReturnValue, WebContents } from 'electron';
import { autoUpdater, UpdateDownloadedEvent, UpdateInfo } from 'electron-updater';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { promises as fs } from 'node:fs';
import { createRequire } from 'node:module';
import { randomBytes } from 'node:crypto';
import packageJson from '../../package.json';
import { bundles as languageBundles, translateForLanguage as translateForLanguageCore } from '../shared/i18n/core';
import { LanguageCode, TranslationParams } from '../shared/types';

const CUSTOM_SCHEME = 'colopresso';
const PNG_EXTENSION = '.png';
const EXPORTED_SETTINGS_FILE = 'exported-settings.json';
const UPDATE_CHECK_INTERVAL_MS = 6 * 60 * 60 * 1000;
const shouldSkipAutoUpdate = process.env.COLOPRESSO_DISABLE_UPDATER === '1';
type UpdateFlavor = 'public' | 'internal';
let mainWindow: BrowserWindow | null = null;
let autoUpdateInitialized = false;
let updateCheckTimer: ReturnType<typeof setInterval> | null = null;
let quittingForUpdate = false;
let pendingUpdateEvent: UpdateDownloadedEvent | null = null;
let pendingAvailableUpdateInfo: UpdateInfo | null = null;
const nativeRequire = createRequire(__filename);
let nativeAddonLoadAttempted = false;
let nativeAddon: ColopressoNativeAddon | null = null;
let nativeAddonLoadError: string | null = null;

app.commandLine.appendSwitch('enable-features', 'SharedArrayBuffer');

protocol.registerSchemesAsPrivileged([
  {
    scheme: CUSTOM_SCHEME,
    privileges: {
      standard: true,
      secure: true,
      supportFetchAPI: true,
      corsEnabled: true,
      stream: true,
      allowServiceWorkers: true,
    },
  },
]);

// The app's pages are served from colopresso://app/. URL.origin is "null" for non-special schemes,
// so the scheme and host are compared instead.
function isAppUrl(url: string): boolean {
  try {
    const parsed = new URL(url);
    return parsed.protocol === `${CUSTOM_SCHEME}:` && parsed.host === 'app';
  } catch {
    return false;
  }
}

// The preload script exposes file system access, so no web contents may leave the app's pages or
// open other windows.
function restrictWebContents(contents: WebContents): void {
  contents.on('will-navigate', (event) => {
    if (!isAppUrl(event.url)) {
      event.preventDefault();
    }
  });
  contents.on('will-redirect', (event) => {
    if (!isAppUrl(event.url)) {
      event.preventDefault();
    }
  });
  contents.setWindowOpenHandler(() => ({ action: 'deny' }));
}

function isTrustedIpcSender(event: IpcMainInvokeEvent): boolean {
  const frame = event.senderFrame;
  return frame !== null && frame === event.sender.mainFrame && isAppUrl(frame.url);
}

function handleTrustedIpc<Args extends unknown[], Result>(channel: string, listener: (event: IpcMainInvokeEvent, ...args: Args) => Result): void {
  ipcMain.handle(channel, (event: IpcMainInvokeEvent, ...args: unknown[]) => {
    if (!isTrustedIpcSender(event)) {
      throw new Error(`Rejected ${channel} from an untrusted sender`);
    }
    return listener(event, ...(args as Args));
  });
}

// Writes only to a new path or over a regular file, never through a symbolic link or into a device,
// so a link placed next to an input file cannot redirect the output elsewhere. The data goes to a
// new file created exclusively next to the target and is then renamed over it; rename replaces a
// directory entry without following it, so swapping the target for a link after the check does
// not redirect the write either.
async function writeRegularFile(filePath: string, data: Uint8Array): Promise<void> {
  let existing: Awaited<ReturnType<typeof fs.lstat>> | null = null;

  try {
    existing = await fs.lstat(filePath);
  } catch (error) {
    if ((error as NodeJS.ErrnoException).code !== 'ENOENT') {
      throw error;
    }
  }

  if (existing && !existing.isFile()) {
    throw new Error(`Refusing to write to ${filePath}: not a regular file`);
  }

  const tempPath = path.join(path.dirname(filePath), `.${path.basename(filePath)}.${randomBytes(6).toString('hex')}.tmp`);

  try {
    await fs.writeFile(tempPath, data, { flag: 'wx' });
    await fs.rename(tempPath, filePath);
  } catch (error) {
    await fs.unlink(tempPath).catch(() => undefined);
    throw error;
  }
}

function sendUpdateIpc(channel: string, payload?: unknown): void {
  if (!mainWindow || mainWindow.isDestroyed()) {
    return;
  }
  mainWindow.webContents.send(channel, payload);
}

interface ElectronDirectoryEntry {
  name: string;
  path: string;
  data: Uint8Array;
}

interface ElectronReadDirectoryResult {
  success: boolean;
  files?: ElectronDirectoryEntry[];
  error?: string;
}

interface ElectronWriteResult {
  success: boolean;
  error?: string;
}

interface ElectronCheckPathResult {
  success: boolean;
  isDirectory: boolean;
  isFile: boolean;
  error?: string;
}

interface ElectronSelectFolderResult {
  success: boolean;
  folderPath?: string;
  canceled?: boolean;
  error?: string;
}

interface ElectronSaveDialogResult {
  success: boolean;
  filePath?: string;
  canceled?: boolean;
  error?: string;
}

interface ElectronConfirmInstallUpdateResult {
  confirmed: boolean;
}

interface NativeConversionPayload {
  formatId?: unknown;
  options?: unknown;
  inputBytes?: unknown;
  threadCount?: unknown;
}

interface NativeConversionResult {
  outputBytes: Uint8Array;
  inputSize: number;
  outputSize: number;
  threadCount?: number;
}

interface NativeConversionIpcResult {
  success: boolean;
  result?: NativeConversionResult;
  error?: string;
  errorCode?: string;
  inputSize?: number;
  outputSize?: number;
}

interface NativeThreadInfo {
  enabled: boolean;
  defaultThreads: number;
  maxThreads: number;
}

interface NativeVersionInfo {
  version?: number;
  libwebpVersion?: number;
  libpngVersion?: number;
  libavifVersion?: number;
  pngxOxipngVersion?: number;
  pngxLibimagequantVersion?: number;
  compilerVersionString?: string;
  rustVersionString?: string;
  buildtime?: number;
}

interface ColopressoNativeAddon {
  getVersionInfo(): NativeVersionInfo;
  getThreadInfo(): NativeThreadInfo;
  convert(formatId: string, options: Record<string, unknown>, inputBytes: Uint8Array, threadCount?: number): Promise<NativeConversionResult>;
}

interface ResolvedUpdateConfig {
  channel: string;
  allowPrerelease: boolean;
  owner: string;
  repo: string;
  flavor: UpdateFlavor;
  releaseType: 'release' | 'prerelease';
}

function normalizeUpdateChannelName(baseChannel: string): string {
  const trimmed = (baseChannel || '').trim();
  const normalized = (trimmed.length > 0 ? trimmed : 'latest')
    .toLowerCase()
    .replace(/_/g, '-')
    .replace(/[^0-9a-z-]/g, '');

  return normalized.length > 0 ? normalized : 'latest';
}

function resolveEffectiveUpdateChannel(config: ResolvedUpdateConfig): string {
  return normalizeUpdateChannelName(config.channel);
}

// An x64 build running under Rosetta 2 (macOS) or x64 emulation (Windows on ARM)
// still reports process.arch === 'x64' although the machine itself is arm64.
function getNativeArchitecture(): string {
  if (process.arch === 'x64' && (process.platform === 'darwin' || process.platform === 'win32') && app.runningUnderARM64Translation) {
    return 'arm64';
  }
  return process.arch;
}

function isRunningUnderArm64Translation(): boolean {
  return getNativeArchitecture() !== process.arch;
}

// electron-updater only reports an update when the published version is newer. When the
// x64 build runs under ARM64 translation, the arm64 build of the very same version is the
// update we want, so the same version is treated as available as well.
function enableSameVersionUpdateForNativeArchitecture(): void {
  const internals = autoUpdater as unknown as { isUpdateAvailable?: (info: UpdateInfo) => Promise<boolean> | boolean };
  const original = internals.isUpdateAvailable;
  if (typeof original !== 'function') {
    console.warn('[auto-update] electron-updater no longer exposes isUpdateAvailable; same-version architecture recovery is disabled');
    return;
  }

  internals.isUpdateAvailable = async (info: UpdateInfo): Promise<boolean> => {
    if (await original.call(autoUpdater, info)) {
      return true;
    }
    return typeof info.version === 'string' && info.version === app.getVersion();
  };
}

// Narrow the published files to the one built for the machine's native architecture.
// electron-updater also filters by architecture on macOS (via sysctl/uname probes), but
// selecting here keeps the choice explicit and independent of those probes.
function selectUpdateFileForNativeArch(info: UpdateInfo): void {
  const extension = process.platform === 'win32' ? 'exe' : process.platform === 'darwin' ? 'zip' : null;
  if (extension === null) {
    return;
  }

  const files = info.files;
  if (!Array.isArray(files) || files.length <= 1) {
    return;
  }

  const arch = getNativeArchitecture();
  const preferredNeedle = `_${arch}.${extension}`;
  const fallbackNeedle = `${arch}.${extension}`;

  const matching = files.filter((file) => {
    if (!file || typeof file.url !== 'string') {
      return false;
    }
    return file.url.includes(preferredNeedle) || file.url.includes(fallbackNeedle);
  });

  if (matching.length === 1) {
    const selected = matching[0];
    const mutableInfo = info as unknown as { files?: typeof files; path?: string; sha512?: string };
    mutableInfo.files = [selected];
    if (typeof selected.url === 'string') {
      mutableInfo.path = selected.url;
    }
    if (typeof selected.sha512 === 'string') {
      mutableInfo.sha512 = selected.sha512;
    }
    return;
  }

  console.warn('[auto-update] unable to uniquely select update file for arch', {
    arch,
    fileUrls: files.map((file) => (file && typeof file.url === 'string' ? file.url : '(invalid)')),
  });
}

function sanitizeRelativePath(input: string): string {
  if (typeof input !== 'string' || input.trim().length === 0) {
    throw new Error('Invalid relative path');
  }
  const parts = input
    .replace(/\\/g, '/')
    .split('/')
    .map((segment) => segment.trim())
    .filter((segment) => segment.length > 0);

  if (parts.length === 0) {
    throw new Error('Invalid relative path');
  }

  const sanitized: string[] = [];
  for (const part of parts) {
    if (part === '.' || part.length === 0) {
      continue;
    }
    if (part === '..') {
      throw new Error('Path traversal is not allowed');
    }
    sanitized.push(part);
  }

  if (sanitized.length === 0) {
    throw new Error('Invalid relative path');
  }

  return path.join(...sanitized);
}

function getLanguage(): LanguageCode {
  const locale = (app.getLocale() || '').toLowerCase();
  if (locale.startsWith('ja')) {
    return 'ja-jp';
  }
  return 'en-us';
}

function translate(key: string, params?: TranslationParams): string {
  const language = getLanguage();
  return translateForLanguageCore(languageBundles, language, key, params);
}

function extractErrorMessage(error: unknown): string {
  if (error instanceof Error) {
    return error.message;
  }
  return 'Unknown error';
}

function resolveNativeAddonPath(): string {
  const addonPath = path.join(__dirname, 'native', 'colopresso_native.node');
  if (addonPath.includes('app.asar')) {
    return addonPath.replace('app.asar', 'app.asar.unpacked');
  }
  return addonPath;
}

function loadNativeAddon(): ColopressoNativeAddon | null {
  if (nativeAddonLoadAttempted) {
    return nativeAddon;
  }

  nativeAddonLoadAttempted = true;
  try {
    const addonPath = resolveNativeAddonPath();
    const loaded = nativeRequire(addonPath) as Partial<ColopressoNativeAddon>;
    if (typeof loaded.getVersionInfo !== 'function' || typeof loaded.getThreadInfo !== 'function' || typeof loaded.convert !== 'function') {
      throw new Error('Native addon does not expose the expected API');
    }
    nativeAddon = loaded as ColopressoNativeAddon;
    nativeAddonLoadError = null;
  } catch (error) {
    nativeAddon = null;
    nativeAddonLoadError = extractErrorMessage(error);
  }

  return nativeAddon;
}

function normalizeIpcBytes(value: unknown): Uint8Array | null {
  if (value instanceof Uint8Array) {
    return value;
  }
  if (value instanceof ArrayBuffer) {
    return new Uint8Array(value);
  }
  if (ArrayBuffer.isView(value)) {
    return new Uint8Array(value.buffer, value.byteOffset, value.byteLength);
  }
  return null;
}

function extractNativeErrorCode(error: unknown): string | undefined {
  const typed = error as { code?: unknown } | null;
  return typeof typed?.code === 'string' ? typed.code : undefined;
}

function extractNativeErrorNumber(error: unknown, key: 'inputSize' | 'outputSize'): number | undefined {
  const typed = error as Record<string, unknown> | null;
  const value = typed?.[key];
  return typeof value === 'number' && Number.isFinite(value) ? value : undefined;
}

async function handleNativeConvert(_event: IpcMainInvokeEvent, payload: NativeConversionPayload): Promise<NativeConversionIpcResult> {
  const addon = loadNativeAddon();
  if (!addon) {
    return { success: false, error: nativeAddonLoadError ?? 'Native addon is unavailable' };
  }

  const typed = payload ?? {};
  const formatId = typeof typed.formatId === 'string' ? typed.formatId : '';
  const inputBytes = normalizeIpcBytes(typed.inputBytes);
  const options = typed.options && typeof typed.options === 'object' && !Array.isArray(typed.options) ? (typed.options as Record<string, unknown>) : {};
  const threadCount = typeof typed.threadCount === 'number' && Number.isFinite(typed.threadCount) ? typed.threadCount : undefined;

  if (!formatId || !inputBytes) {
    return { success: false, error: 'Invalid native conversion request', errorCode: 'invalid_argument' };
  }

  try {
    const result = await addon.convert(formatId, options, inputBytes, threadCount);
    return {
      success: true,
      result: {
        outputBytes: new Uint8Array(result.outputBytes),
        inputSize: result.inputSize,
        outputSize: result.outputSize,
        threadCount: result.threadCount,
      },
    };
  } catch (error) {
    return {
      success: false,
      error: extractErrorMessage(error),
      errorCode: extractNativeErrorCode(error),
      inputSize: extractNativeErrorNumber(error, 'inputSize') ?? inputBytes.length,
      outputSize: extractNativeErrorNumber(error, 'outputSize'),
    };
  }
}

function resolveUpdateConfig(): ResolvedUpdateConfig {
  const pub = (packageJson as { build?: { publish?: Array<{ owner?: string; repo?: string; channel?: string; flavor?: UpdateFlavor; releaseType?: 'release' | 'prerelease' }> } }).build?.publish ?? [];
  const primary = pub[0] ?? {};
  const channel = (primary.channel || 'latest').trim() || 'latest';
  const owner = typeof primary.owner === 'string' && primary.owner.trim().length > 0 ? primary.owner : 'colopl';
  const repo = typeof primary.repo === 'string' && primary.repo.trim().length > 0 ? primary.repo : 'colopresso';
  const flavor: UpdateFlavor = primary.flavor ?? 'internal';
  const releaseType: 'release' | 'prerelease' =
    primary.releaseType === 'prerelease' ? 'prerelease' : primary.releaseType === 'release' ? 'release' : normalizeUpdateChannelName(channel) === 'latest' ? 'release' : 'prerelease';

  return {
    channel: normalizeUpdateChannelName(channel),
    allowPrerelease: releaseType === 'prerelease',
    owner,
    repo,
    flavor,
    releaseType,
  };
}

function getUpdateChannel(): string {
  const config = resolveUpdateConfig();
  return resolveEffectiveUpdateChannel(config);
}

function getDialogParent(): BrowserWindow | null {
  return mainWindow;
}

function showMessageBoxWithOptionalParent(options: MessageBoxOptions): Promise<MessageBoxReturnValue> {
  const parent = getDialogParent();
  if (parent) {
    return dialog.showMessageBox(parent, options);
  }
  return dialog.showMessageBox(options);
}

async function promptForUpdateDownload(info: UpdateInfo, config: ResolvedUpdateConfig): Promise<boolean> {
  const tag = typeof info.releaseName === 'string' && info.releaseName.trim().length > 0 ? info.releaseName : `v${info.version}`;
  const releaseUrl = `https://github.com/${config.owner}/${config.repo}/releases/tag/${encodeURIComponent(tag)}`;
  const wrongArchitecture = isRunningUnderArm64Translation();
  const nativeArchitecture = getNativeArchitecture();
  const platform = `${process.platform} ${process.arch}`;
  const dialogKey = wrongArchitecture ? 'updater.dialog.wrongArchitecture' : 'updater.dialog.updateAvailable';
  const detailLines = [
    translate('updater.dialog.updateAvailable.detail.currentVersion', { version: app.getVersion() }),
    translate('updater.dialog.updateAvailable.detail.availableVersion', { version: info.version }),
    translate('updater.dialog.updateAvailable.detail.channel', { channel: config.channel }),
    wrongArchitecture ? translate('updater.dialog.wrongArchitecture.detail.platform', { platform, nativeArchitecture }) : translate('updater.dialog.updateAvailable.detail.platform', { platform }),
  ];

  const { response } = await showMessageBoxWithOptionalParent({
    type: wrongArchitecture ? 'warning' : 'info',
    buttons: [translate('updater.dialog.updateAvailable.buttons.download'), translate('updater.dialog.updateAvailable.buttons.later')],
    defaultId: 0,
    cancelId: 1,
    title: translate(`${dialogKey}.title`),
    message: translate(`${dialogKey}.message`, { version: info.version, architecture: process.arch, nativeArchitecture }),
    detail: detailLines.join('\n'),
  });

  return response === 0;
}

async function promptForInstall(event: UpdateDownloadedEvent): Promise<void> {
  if (mainWindow) {
    mainWindow.setProgressBar(-1);
  }

  const { response } = await showMessageBoxWithOptionalParent({
    type: 'question',
    buttons: [translate('updater.dialog.readyToInstall.buttons.restartNow'), translate('updater.dialog.readyToInstall.buttons.later')],
    defaultId: 0,
    cancelId: 1,
    title: translate('updater.dialog.readyToInstall.title'),
    message: translate('updater.dialog.readyToInstall.message', { version: event.version }),
    detail: translate('updater.dialog.readyToInstall.detail'),
  });

  if (response === 0) {
    quittingForUpdate = true;
    autoUpdater.quitAndInstall(false, true);
    return;
  }

  sendUpdateIpc('update-install-deferred', { version: event.version });
}

function setupAutoUpdate(): void {
  if (autoUpdateInitialized || shouldSkipAutoUpdate || !app.isPackaged || process.platform === 'linux') {
    return;
  }

  autoUpdateInitialized = true;
  const config = resolveUpdateConfig();
  const effectiveChannel = resolveEffectiveUpdateChannel(config);

  console.info('[auto-update] resolved config', {
    channel: config.channel,
    effectiveChannel,
    allowPrerelease: config.allowPrerelease,
    releaseType: config.releaseType,
    owner: config.owner,
    repo: config.repo,
  });

  autoUpdater.autoDownload = false;
  autoUpdater.autoInstallOnAppQuit = false;
  autoUpdater.allowPrerelease = config.allowPrerelease;
  autoUpdater.channel = effectiveChannel;
  autoUpdater.allowDowngrade = false;
  autoUpdater.logger = console;

  if (isRunningUnderArm64Translation()) {
    console.warn('[auto-update] running under ARM64 translation; the native architecture build will be offered even for the current version', {
      architecture: process.arch,
      nativeArchitecture: getNativeArchitecture(),
    });
    enableSameVersionUpdateForNativeArchitecture();
  }

  autoUpdater.on('download-progress', (progress) => {
    if (!mainWindow) {
      return;
    }
    const normalized = Number.isFinite(progress.percent) ? Math.max(0, Math.min(1, progress.percent / 100)) : -1;
    mainWindow.setProgressBar(normalized);
    sendUpdateIpc('update-download-progress', {
      percent: progress.percent,
      transferred: progress.transferred,
      total: progress.total,
      bytesPerSecond: progress.bytesPerSecond,
    });
  });

  autoUpdater.on('update-available', async (info) => {
    try {
      pendingAvailableUpdateInfo = info;
      selectUpdateFileForNativeArch(info);
      const shouldDownload = await promptForUpdateDownload(info, { ...config, channel: effectiveChannel });
      if (!shouldDownload) {
        if (mainWindow) {
          mainWindow.setProgressBar(-1);
        }
        sendUpdateIpc('update-download-deferred', { version: info.version, releaseName: info.releaseName });
        return;
      }
      pendingAvailableUpdateInfo = null;
      sendUpdateIpc('update-download-start', { version: info.version, releaseName: info.releaseName });
      await autoUpdater.downloadUpdate();
    } catch (error) {
      if (mainWindow) {
        mainWindow.setProgressBar(-1);
      }
      await showMessageBoxWithOptionalParent({
        type: 'error',
        title: translate('updater.dialog.downloadFailed.title'),
        message: translate('updater.dialog.downloadFailed.message'),
        detail: extractErrorMessage(error),
      });
    }
  });

  autoUpdater.on('update-not-available', () => {
    if (mainWindow) {
      mainWindow.setProgressBar(-1);
    }
    pendingAvailableUpdateInfo = null;
  });

  autoUpdater.on('update-downloaded', (event) => {
    pendingUpdateEvent = event;
    sendUpdateIpc('update-download-complete', { version: event.version });
    void promptForInstall(event);
  });

  autoUpdater.on('error', (error) => {
    if (mainWindow) {
      mainWindow.setProgressBar(-1);
    }
    console.error('auto-update error', error);
    sendUpdateIpc('update-download-error', { message: extractErrorMessage(error) });
  });

  const performUpdateCheck = (): void => {
    void autoUpdater.checkForUpdates().catch((error) => {
      console.error('auto-update check failed', error);
    });
  };

  performUpdateCheck();

  updateCheckTimer = setInterval(performUpdateCheck, UPDATE_CHECK_INTERVAL_MS);
}

function createWindow(): void {
  const windowOptions = {
    width: 540,
    minWidth: 540,
    height: 1000,
    minHeight: 1000,
    autoHideMenuBar: true,
    webPreferences: {
      nodeIntegration: false,
      contextIsolation: true,
      preload: path.join(__dirname, 'preload.js'),
      webSecurity: true,
    },
  } as const;

  mainWindow = new BrowserWindow(windowOptions);

  mainWindow.webContents.on('did-finish-load', () => {
    if (!mainWindow) {
      return;
    }
    void mainWindow.webContents
      .executeJavaScript(
        `({
          crossOriginIsolated: globalThis.crossOriginIsolated === true,
          sharedArrayBuffer: typeof globalThis.SharedArrayBuffer !== 'undefined',
          origin: globalThis.location?.origin,
        })`,
        true
      )
      .catch((error) => {
        console.warn('[renderer] unable to query cross-origin isolation status', error);
      });
  });

  const indexUrl = new URL('index.html', `${CUSTOM_SCHEME}://app${pathToFileURL(__dirname).pathname}/`);
  void mainWindow.loadURL(indexUrl.href);

  mainWindow.on('closed', () => {
    mainWindow = null;
  });
}

async function collectPngFiles(folderPath: string, basePath?: string): Promise<ElectronDirectoryEntry[]> {
  const rootPath = basePath ?? folderPath;
  const entries = await fs.readdir(folderPath, { withFileTypes: true });
  const files: ElectronDirectoryEntry[] = [];

  for (const entry of entries) {
    const fullPath = path.join(folderPath, entry.name);

    if (entry.isDirectory()) {
      const nested = await collectPngFiles(fullPath, rootPath);
      if (nested.length > 0) {
        files.push(...nested);
      }
      continue;
    }

    if (!entry.isFile()) {
      continue;
    }

    if (!entry.name.toLowerCase().endsWith(PNG_EXTENSION)) {
      continue;
    }

    const data = await fs.readFile(fullPath);
    const relativeName = path.relative(rootPath, fullPath) || entry.name;

    files.push({
      name: relativeName,
      path: fullPath,
      data: new Uint8Array(data.buffer, data.byteOffset, data.byteLength),
    });
  }

  return files;
}

async function handleReadDirectory(_event: IpcMainInvokeEvent, folderPath: string): Promise<ElectronReadDirectoryResult> {
  try {
    const files = await collectPngFiles(folderPath);
    return { success: true, files };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleWriteFile(_event: IpcMainInvokeEvent, filePath: string, data: Uint8Array): Promise<ElectronWriteResult> {
  try {
    const buffer = Buffer.isBuffer(data) ? data : Buffer.from(data.buffer, data.byteOffset, data.byteLength);
    await writeRegularFile(filePath, buffer);
    return { success: true };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleWriteFileInDirectory(_event: IpcMainInvokeEvent, directoryPath: string, relativePath: string, data: Uint8Array): Promise<ElectronWriteResult> {
  try {
    if (typeof directoryPath !== 'string' || directoryPath.trim().length === 0) {
      throw new Error('Invalid directory path');
    }
    const basePath = path.resolve(directoryPath);
    const safeRelative = sanitizeRelativePath(relativePath);
    const targetPath = path.join(basePath, safeRelative);
    await fs.mkdir(path.dirname(targetPath), { recursive: true });
    const buffer = Buffer.isBuffer(data) ? data : Buffer.from(data.buffer, data.byteOffset, data.byteLength);
    await writeRegularFile(targetPath, buffer);
    return { success: true };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleDeleteFile(_event: IpcMainInvokeEvent, filePath: string): Promise<ElectronWriteResult> {
  try {
    await fs.unlink(filePath);
    return { success: true };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleCheckPathType(_event: IpcMainInvokeEvent, filePath: string): Promise<ElectronCheckPathResult> {
  try {
    const stats = await fs.stat(filePath);
    return {
      success: true,
      isDirectory: stats.isDirectory(),
      isFile: stats.isFile(),
    };
  } catch (error) {
    return { success: false, isDirectory: false, isFile: false, error: extractErrorMessage(error) };
  }
}

async function handleSelectFolder(): Promise<ElectronSelectFolderResult> {
  if (!mainWindow) {
    return { success: false, error: 'Main window is not available' };
  }

  try {
    const result = await dialog.showOpenDialog(mainWindow, {
      properties: ['openDirectory'],
    });

    if (result.canceled) {
      return { success: false, canceled: true };
    }

    const folderPath = result.filePaths[0];

    if (!folderPath) {
      return { success: false, error: 'No folder selected' };
    }

    return { success: true, folderPath };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

function buildSaveDialogFilters(extension: string): FileFilter[] {
  switch (extension) {
    case 'avif':
      return [
        { name: 'AVIF Images', extensions: ['avif'] },
        { name: 'All Files', extensions: ['*'] },
      ];
    case 'webp':
      return [
        { name: 'WebP Images', extensions: ['webp'] },
        { name: 'All Files', extensions: ['*'] },
      ];
    default:
      return [
        { name: 'Image', extensions: [extension && extension.length > 0 ? extension : '*'] },
        { name: 'All Files', extensions: ['*'] },
      ];
  }
}

async function handleSaveFileDialog(_event: IpcMainInvokeEvent, defaultFileName: string): Promise<ElectronSaveDialogResult> {
  if (!mainWindow) {
    return { success: false, error: 'Main window is not available' };
  }

  try {
    const ext = path.extname(defaultFileName).toLowerCase().replace(/^\./, '');
    const result = await dialog.showSaveDialog(mainWindow, {
      defaultPath: defaultFileName,
      filters: buildSaveDialogFilters(ext),
    });

    if (result.canceled) {
      return { success: false, canceled: true };
    }

    return { success: true, filePath: result.filePath ?? undefined };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleSaveZipDialog(_event: IpcMainInvokeEvent, defaultFileName: string): Promise<ElectronSaveDialogResult> {
  if (!mainWindow) {
    return { success: false, error: 'Main window is not available' };
  }

  try {
    const result = await dialog.showSaveDialog(mainWindow, {
      defaultPath: defaultFileName,
      filters: [
        { name: 'ZIP Archives', extensions: ['zip'] },
        { name: 'All Files', extensions: ['*'] },
      ],
    });

    if (result.canceled) {
      return { success: false, canceled: true };
    }

    return { success: true, filePath: result.filePath ?? undefined };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleSaveJsonDialog(_event: IpcMainInvokeEvent, defaultFileName: string): Promise<ElectronSaveDialogResult> {
  if (!mainWindow) {
    return { success: false, error: 'Main window is not available' };
  }

  try {
    const result = await dialog.showSaveDialog(mainWindow, {
      defaultPath: defaultFileName,
      filters: [
        { name: 'JSON Files', extensions: ['json'] },
        { name: 'All Files', extensions: ['*'] },
      ],
    });

    if (result.canceled) {
      return { success: false, canceled: true };
    }

    return { success: true, filePath: result.filePath ?? undefined };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

async function handleExportSettings(_event: IpcMainInvokeEvent, settings: unknown): Promise<ElectronWriteResult> {
  try {
    if (typeof settings !== 'object' || settings === null || Array.isArray(settings)) {
      throw new TypeError('The settings must be an object');
    }

    const json = JSON.stringify({ ...settings, appVersion: app.getVersion() }, null, 2);
    await writeRegularFile(path.join(app.getPath('userData'), EXPORTED_SETTINGS_FILE), Buffer.from(`${json}\n`, 'utf8'));
    return { success: true };
  } catch (error) {
    return { success: false, error: extractErrorMessage(error) };
  }
}

function registerIpcHandlers(): void {
  handleTrustedIpc('read-directory', handleReadDirectory);
  handleTrustedIpc('write-file', handleWriteFile);
  handleTrustedIpc('write-in-directory', handleWriteFileInDirectory);
  handleTrustedIpc('delete-file', handleDeleteFile);
  handleTrustedIpc('check-path-type', handleCheckPathType);
  handleTrustedIpc('select-folder', () => handleSelectFolder());
  handleTrustedIpc('save-file-dialog', handleSaveFileDialog);
  handleTrustedIpc('save-zip-dialog', handleSaveZipDialog);
  handleTrustedIpc('save-json-dialog', handleSaveJsonDialog);
  handleTrustedIpc('export-settings', handleExportSettings);
  handleTrustedIpc('get-update-channel', () => getUpdateChannel());
  handleTrustedIpc('get-architecture', () => process.arch);
  handleTrustedIpc('get-architecture-info', () => ({
    architecture: process.arch,
    nativeArchitecture: getNativeArchitecture(),
    runningUnderArm64Translation: isRunningUnderArm64Translation(),
  }));
  handleTrustedIpc('is-native-conversion-available', () => {
    const addon = loadNativeAddon();
    return { available: Boolean(addon), error: addon ? undefined : nativeAddonLoadError };
  });
  handleTrustedIpc('get-native-version-info', () => {
    const addon = loadNativeAddon();
    return addon ? { success: true, versionInfo: addon.getVersionInfo() } : { success: false, error: nativeAddonLoadError ?? 'Native addon is unavailable' };
  });
  handleTrustedIpc('get-native-thread-info', () => {
    const addon = loadNativeAddon();
    return addon ? { success: true, threadInfo: addon.getThreadInfo() } : { success: false, error: nativeAddonLoadError ?? 'Native addon is unavailable' };
  });
  handleTrustedIpc('convert-native', handleNativeConvert);
  handleTrustedIpc('check-for-updates', async () => {
    if (!autoUpdateInitialized || !app.isPackaged || process.platform === 'linux') {
      return { success: false, error: 'Auto update is not available' };
    }

    try {
      await autoUpdater.checkForUpdates();
      return { success: true };
    } catch (error) {
      console.error('check-for-updates failed', error);
      return { success: false, error: extractErrorMessage(error) };
    }
  });
  handleTrustedIpc('get-pngx-bridge-url', () => {
    const baseUrl = new URL(`${CUSTOM_SCHEME}://app${pathToFileURL(__dirname).pathname}/`);
    return baseUrl.href;
  });
  handleTrustedIpc('install-update-now', () => {
    if (!pendingUpdateEvent) {
      return { success: false, error: 'No update is ready to install' };
    }

    quittingForUpdate = true;
    autoUpdater.quitAndInstall(false, true);
    return { success: true };
  });

  handleTrustedIpc('restart-app', () => {
    try {
      app.relaunch();
      app.exit(0);
    } catch (error) {
      console.error('app.relaunch() failed', error);
    }
  });

  handleTrustedIpc('confirm-install-update', async (_event: IpcMainInvokeEvent, payload: unknown): Promise<ElectronConfirmInstallUpdateResult> => {
    const typed = (payload ?? {}) as { version?: unknown };
    const version = typeof typed.version === 'string' ? typed.version : '';

    const { response } = await showMessageBoxWithOptionalParent({
      type: 'question',
      buttons: [translate('updater.dialog.readyToInstallCta.buttons.cancel'), translate('updater.dialog.readyToInstallCta.buttons.restart')],
      defaultId: 1,
      cancelId: 0,
      title: translate('updater.dialog.readyToInstall.title'),
      message: translate('updater.dialog.readyToInstall.message', { version }),
      detail: translate('updater.dialog.readyToInstall.detail'),
    });

    return { confirmed: response === 1 };
  });

  handleTrustedIpc('download-update-now', async () => {
    if (!autoUpdateInitialized || !app.isPackaged || process.platform === 'linux') {
      return { success: false, error: 'Auto update is not available' };
    }

    if (!pendingAvailableUpdateInfo) {
      return { success: false, error: 'No update is available to download' };
    }

    try {
      selectUpdateFileForNativeArch(pendingAvailableUpdateInfo);
      sendUpdateIpc('update-download-start', { version: pendingAvailableUpdateInfo.version, releaseName: pendingAvailableUpdateInfo.releaseName });
      const result = await autoUpdater.downloadUpdate();

      pendingAvailableUpdateInfo = null;

      return { success: true, result };
    } catch (error) {
      if (mainWindow) {
        mainWindow.setProgressBar(-1);
      }

      sendUpdateIpc('update-download-error', { message: extractErrorMessage(error) });

      return { success: false, error: extractErrorMessage(error) };
    }
  });
}

function setupCrossOriginIsolation(): void {
  const appBaseDir = path.resolve(__dirname);

  protocol.handle(CUSTOM_SCHEME, async (request) => {
    const url = new URL(request.url);
    let filePath = decodeURIComponent(url.pathname);
    if (process.platform === 'win32' && filePath.startsWith('/')) {
      filePath = filePath.slice(1);
    }

    const resolvedPath = path.resolve(filePath);
    const normalizedBase = appBaseDir.replace(/\\/g, '/');
    const normalizedResolved = resolvedPath.replace(/\\/g, '/');

    const asarUnpackedBase = normalizedBase.replace('app.asar', 'app.asar.unpacked');
    const isWithinAppDir =
      normalizedResolved.startsWith(normalizedBase + '/') || normalizedResolved === normalizedBase || normalizedResolved.startsWith(asarUnpackedBase + '/') || normalizedResolved === asarUnpackedBase;

    if (!isWithinAppDir) {
      return new Response('Forbidden: Path traversal detected', {
        status: 403,
        statusText: 'Forbidden',
      });
    }

    filePath = resolvedPath;

    const unpackedPatterns = ['/pngx_bridge.js', '/pngx_bridge_bg.wasm'];
    const shouldUseUnpacked = unpackedPatterns.some((pattern) => filePath.includes(pattern));

    if (shouldUseUnpacked && filePath.includes('app.asar')) {
      filePath = filePath.replace('app.asar', 'app.asar.unpacked');
    }

    const fileUrl = pathToFileURL(filePath).href;
    const response = await net.fetch(fileUrl);
    const body = await response.arrayBuffer();
    const headers = new Headers(response.headers);

    headers.set('Cross-Origin-Opener-Policy', 'same-origin');
    headers.set('Cross-Origin-Embedder-Policy', 'require-corp');

    return new Response(body, {
      status: response.status,
      statusText: response.statusText,
      headers,
    });
  });

  session.defaultSession.webRequest.onHeadersReceived((details, callback) => {
    const headers = { ...details.responseHeaders };
    const hasHeader = (name: string): boolean => {
      const needle = name.toLowerCase();
      return Object.keys(headers).some((key) => key.toLowerCase() === needle);
    };

    if (!hasHeader('Cross-Origin-Opener-Policy')) {
      headers['Cross-Origin-Opener-Policy'] = ['same-origin'];
    }

    if (!hasHeader('Cross-Origin-Embedder-Policy')) {
      headers['Cross-Origin-Embedder-Policy'] = ['require-corp'];
    }

    callback({ responseHeaders: headers });
  });
}

app.on('web-contents-created', (_event, contents) => {
  restrictWebContents(contents);
});

app.whenReady().then(() => {
  setupCrossOriginIsolation();
  createWindow();
  registerIpcHandlers();
  setupAutoUpdate();
});

app.on('window-all-closed', () => {
  if (updateCheckTimer !== null) {
    clearInterval(updateCheckTimer);
    updateCheckTimer = null;
  }
  if (process.platform !== 'darwin' || quittingForUpdate) {
    app.quit();
  }
});

app.on('activate', () => {
  if (BrowserWindow.getAllWindows().length === 0) {
    createWindow();
  }
});
