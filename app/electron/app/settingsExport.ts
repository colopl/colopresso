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

import { getFormats } from '../../shared/formats';
import { sanitizeProfileConfig } from '../../shared/core/advancedSettingsModal';
import { configKey, loadSelectedFormatId } from '../../shared/core/configStore';
import Storage, { addStorageChangeListener } from '../../shared/core/storage';
import { THEME_STORAGE_KEY } from '../../shared/core/theme';
import { LANGUAGE_STORAGE_KEY } from '../../shared/i18n';
import { FormatDefinition, FormatOptions, SETTINGS_SCHEMA_VERSION } from '../../shared/types';

export const ELECTRON_SETTINGS_STORAGE_KEY = 'settings';

/** Profiles and settings use the `config` of the profile files that the advanced settings export. */
export interface ExportedFormat {
  config?: FormatOptions;
  profiles: Record<string, FormatOptions>;
}

export interface ExportedSettings {
  version: number;
  theme?: unknown;
  language?: unknown;
  selectedFormat: string | null;
  settings: unknown;
  formats: Record<string, ExportedFormat>;
}

function isStoredOptions(stored: unknown): stored is FormatOptions & { _schemaVersion?: unknown } {
  return typeof stored === 'object' && stored !== null && !Array.isArray(stored);
}

function exportOptions(format: FormatDefinition, options: FormatOptions): FormatOptions {
  const normalized = format.normalizeOptions ? format.normalizeOptions(options) : options;
  const fieldIds = format.optionsSchema.flatMap((section) => section.fields.map((field) => field.id));

  return Object.fromEntries(fieldIds.filter((id) => normalized[id] !== undefined).map((id) => [id, normalized[id]]));
}

// Like loadFormatConfig, which uses the defaults unless the schema version matches.
function exportConfig(format: FormatDefinition, stored: unknown): FormatOptions | undefined {
  if (!isStoredOptions(stored) || stored._schemaVersion !== SETTINGS_SCHEMA_VERSION) {
    return undefined;
  }

  return exportOptions(format, stored);
}

// The advanced settings also list profiles without a schema version, and check the type of each value.
function exportProfile(format: FormatDefinition, stored: unknown): FormatOptions | undefined {
  if (!isStoredOptions(stored) || (stored._schemaVersion !== undefined && stored._schemaVersion !== SETTINGS_SCHEMA_VERSION)) {
    return undefined;
  }

  return exportOptions(format, sanitizeProfileConfig(format, stored));
}

async function exportFormat(format: FormatDefinition): Promise<ExportedFormat> {
  const storedProfiles = (await Storage.getJSON<Record<string, unknown>>(`profiles_${format.id}`, {})) ?? {};
  // An early version stored a single profile here, which the app no longer reads.
  const entries = '_formatId' in storedProfiles ? [] : Object.entries(storedProfiles);
  const profiles = entries.map(([name, stored]) => [name, exportProfile(format, stored)] as const).filter((entry): entry is readonly [string, FormatOptions] => entry[1] !== undefined);

  return { config: exportConfig(format, await Storage.getItem(configKey(format.id))), profiles: Object.fromEntries(profiles) };
}

export async function collectSettings(): Promise<ExportedSettings> {
  const formats = await Promise.all(getFormats().map(async (format) => [format.id, await exportFormat(format)] as const));

  return {
    version: SETTINGS_SCHEMA_VERSION,
    theme: await Storage.getItem(THEME_STORAGE_KEY),
    language: await Storage.getItem(LANGUAGE_STORAGE_KEY),
    selectedFormat: await loadSelectedFormatId(),
    settings: await Storage.getJSON(ELECTRON_SETTINGS_STORAGE_KEY, {}),
    formats: Object.fromEntries(formats),
  };
}

/**
 * Keeps a copy of all settings in a file, because other apps cannot read the storage of Chromium.
 * Writes run one after another, and changes during a write are covered by one more write.
 */
export function startSettingsExport(write = window.electronAPI?.exportSettings): () => void {
  if (!write) {
    return () => undefined;
  }

  let running = false;
  let changed = false;

  const run = async (): Promise<void> => {
    changed = true;
    if (running) {
      return;
    }

    running = true;
    try {
      while (changed) {
        changed = false;
        const result = await write(await collectSettings());
        if (!result.success) {
          console.warn('Settings export failed', result.error);
        }
      }
    } catch (error) {
      console.warn('Settings export failed', error);
    } finally {
      running = false;
    }
  };

  void run();
  return addStorageChangeListener(() => void run());
}
