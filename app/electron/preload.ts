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

import { contextBridge, ipcRenderer, webUtils } from 'electron';

const api: ElectronAPI = {
  getPathForFile: (file) => {
    try {
      return webUtils.getPathForFile(file);
    } catch (error) {
      console.warn('getPathForFile failed', error);
      return undefined;
    }
  },
  readDirectory: (folderPath) => ipcRenderer.invoke('read-directory', folderPath),
  writeFile: (filePath, data) => ipcRenderer.invoke('write-file', filePath, data),
  writeFileInDirectory: (directoryPath, relativePath, data) => ipcRenderer.invoke('write-in-directory', directoryPath, relativePath, data),
  deleteFile: (filePath) => ipcRenderer.invoke('delete-file', filePath),
  checkPathType: (filePath) => ipcRenderer.invoke('check-path-type', filePath),
  selectFolder: () => ipcRenderer.invoke('select-folder'),
  saveFileDialog: (defaultFileName) => ipcRenderer.invoke('save-file-dialog', defaultFileName),
  saveZipDialog: (defaultFileName) => ipcRenderer.invoke('save-zip-dialog', defaultFileName),
  exportSettings: (settings) => ipcRenderer.invoke('export-settings', settings),
  saveJsonDialog: (defaultFileName) => ipcRenderer.invoke('save-json-dialog', defaultFileName),
  onUpdateDownloadStart: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-download-start', listener);
    return () => ipcRenderer.removeListener('update-download-start', listener);
  },
  onUpdateDownloadProgress: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-download-progress', listener);
    return () => ipcRenderer.removeListener('update-download-progress', listener);
  },
  onUpdateDownloadComplete: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-download-complete', listener);
    return () => ipcRenderer.removeListener('update-download-complete', listener);
  },
  onUpdateDownloadError: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-download-error', listener);
    return () => ipcRenderer.removeListener('update-download-error', listener);
  },
  onUpdateDownloadDeferred: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-download-deferred', listener);
    return () => ipcRenderer.removeListener('update-download-deferred', listener);
  },
  onUpdateInstallDeferred: (handler) => {
    const listener = (_event: unknown, payload: unknown) => handler(payload as unknown as Record<string, unknown>);
    ipcRenderer.on('update-install-deferred', listener);
    return () => ipcRenderer.removeListener('update-install-deferred', listener);
  },
  downloadUpdateNow: () => ipcRenderer.invoke('download-update-now'),
  confirmInstallUpdate: (payload) => ipcRenderer.invoke('confirm-install-update', payload),
  installUpdateNow: () => ipcRenderer.invoke('install-update-now'),
  restartApp: () => ipcRenderer.invoke('restart-app'),
  getUpdateChannel: () => ipcRenderer.invoke('get-update-channel'),
  getArchitecture: () => ipcRenderer.invoke('get-architecture'),
  getArchitectureInfo: () => ipcRenderer.invoke('get-architecture-info'),
  isNativeConversionAvailable: () => ipcRenderer.invoke('is-native-conversion-available'),
  getNativeVersionInfo: () => ipcRenderer.invoke('get-native-version-info'),
  getNativeThreadInfo: () => ipcRenderer.invoke('get-native-thread-info'),
  convertNative: (payload) => ipcRenderer.invoke('convert-native', payload),
  getPngxBridgeUrl: () => ipcRenderer.invoke('get-pngx-bridge-url'),
  checkForUpdates: () => ipcRenderer.invoke('check-for-updates'),
};

contextBridge.exposeInMainWorld('electronAPI', api);
