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

interface ElectronSaveDialogResult {
  success: boolean;
  filePath?: string;
  error?: string;
  canceled?: boolean;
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

interface ElectronSelectFolderResult {
  success: boolean;
  folderPath?: string;
  canceled?: boolean;
  error?: string;
}

interface ElectronInstallUpdateResult {
  success: boolean;
  error?: string;
}

interface ElectronDownloadUpdateResult {
  success: boolean;
  error?: string;
}

interface ElectronConfirmInstallUpdateResult {
  confirmed: boolean;
}

interface ElectronNativeAvailabilityResult {
  available: boolean;
  error?: string;
}

interface ElectronNativeConversionPayload {
  formatId: string;
  options: Record<string, unknown>;
  inputBytes: Uint8Array;
  threadCount?: number;
}

interface ElectronNativeConversionResult {
  success: boolean;
  result?: {
    outputBytes: Uint8Array;
    inputSize: number;
    outputSize: number;
    threadCount?: number;
  };
  error?: string;
  errorCode?: string;
  inputSize?: number;
  outputSize?: number;
}

interface ElectronNativeVersionInfoResult {
  success: boolean;
  versionInfo?: Record<string, unknown>;
  error?: string;
}

interface ElectronNativeThreadInfoResult {
  success: boolean;
  threadInfo?: {
    enabled: boolean;
    defaultThreads: number;
    maxThreads: number;
  };
  error?: string;
}

interface ElectronArchitectureInfo {
  architecture: string;
  nativeArchitecture: string;
  runningUnderArm64Translation: boolean;
}

interface ElectronAPI {
  getPathForFile?: (file: File) => string | undefined;
  exportSettings?: (settings: object) => Promise<ElectronWriteResult>;
  saveJsonDialog?: (defaultFileName: string) => Promise<ElectronSaveDialogResult>;
  saveZipDialog?: (defaultFileName: string) => Promise<ElectronSaveDialogResult>;
  saveFileDialog: (defaultFileName: string) => Promise<ElectronSaveDialogResult>;
  writeFile: (filePath: string, data: Uint8Array) => Promise<ElectronWriteResult>;
  writeFileInDirectory?: (directoryPath: string, relativePath: string, data: Uint8Array) => Promise<ElectronWriteResult>;
  deleteFile: (filePath: string) => Promise<ElectronWriteResult>;
  checkPathType: (path: string) => Promise<ElectronCheckPathResult>;
  readDirectory: (path: string) => Promise<ElectronReadDirectoryResult>;
  selectFolder: () => Promise<ElectronSelectFolderResult>;
  onUpdateDownloadStart?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  onUpdateDownloadProgress?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  onUpdateDownloadComplete?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  onUpdateDownloadError?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  onUpdateDownloadDeferred?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  onUpdateInstallDeferred?: (handler: (payload: Record<string, unknown>) => void) => () => void;
  downloadUpdateNow?: () => Promise<ElectronDownloadUpdateResult>;
  confirmInstallUpdate?: (payload: { version?: string }) => Promise<ElectronConfirmInstallUpdateResult>;
  installUpdateNow?: () => Promise<ElectronInstallUpdateResult>;
  restartApp?: () => Promise<void>;
  getUpdateChannel?: () => Promise<string | undefined>;
  getArchitecture?: () => Promise<string | undefined>;
  getArchitectureInfo?: () => Promise<ElectronArchitectureInfo | undefined>;
  isNativeConversionAvailable?: () => Promise<ElectronNativeAvailabilityResult>;
  getNativeVersionInfo?: () => Promise<ElectronNativeVersionInfoResult>;
  getNativeThreadInfo?: () => Promise<ElectronNativeThreadInfoResult>;
  convertNative?: (payload: ElectronNativeConversionPayload) => Promise<ElectronNativeConversionResult>;
  getPngxBridgeUrl?: () => Promise<string | undefined>;
  checkForUpdates?: () => Promise<{ success: boolean; error?: string }>;
}

declare global {
  interface Window {
    electronAPI?: ElectronAPI;
  }
}
