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

#ifndef COLOPRESSO_GUI_CORE_H
#define COLOPRESSO_GUI_CORE_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32) && defined(COLOPRESSO_GUI_CORE_BUILD)
#define COLOPRESSO_GUI_CORE_API __declspec(dllexport)
#elif defined(_WIN32)
#define COLOPRESSO_GUI_CORE_API __declspec(dllimport)
#else
#define COLOPRESSO_GUI_CORE_API __attribute__((visibility("default")))
#endif

#define CGUI_FORMAT_WEBP 0
#define CGUI_FORMAT_AVIF 1
#define CGUI_FORMAT_PNG  2

#ifdef __cplusplus
extern "C" {
#endif

/* One setting by the id used in shared/settings.json. Toggles use 0 and 1. */
typedef struct {
    const char *id;
    double value;
} cgui_option_t;

/*
 * Converts one PNG held in memory. Settings that are not listed keep the library default.
 * protected_colors holds protected_color_count RGBA quadruplets (up to 256). Returns 0 on success,
 * otherwise a cpres_error_t value. Release *output with cgui_free().
 */
COLOPRESSO_GUI_CORE_API extern int32_t
cgui_convert(uint8_t format, const cgui_option_t *options, size_t option_count,
             const uint8_t *protected_colors, size_t protected_color_count, const uint8_t *input,
             size_t input_size, uint8_t **output, size_t *output_size);
/* Reads the library default of a setting. Returns false when the format has no such setting. */
COLOPRESSO_GUI_CORE_API extern bool cgui_option_default(uint8_t format, const char *id,
                                                        double *value);
/* Writes a file size such as "17.9 KiB", in the same form as the Electron app. */
COLOPRESSO_GUI_CORE_API extern void cgui_format_size(uint64_t bytes, char *text, size_t text_size);
/* Writes the change from input_size to output_size, such as "-73%". input_size must not be 0. */
COLOPRESSO_GUI_CORE_API extern void cgui_format_change(uint64_t input_size, uint64_t output_size,
                                                       char *text, size_t text_size);
COLOPRESSO_GUI_CORE_API extern void cgui_free(uint8_t *data);
COLOPRESSO_GUI_CORE_API extern const char *cgui_error_string(int32_t error);
COLOPRESSO_GUI_CORE_API extern uint32_t cgui_thread_count(void);

#ifdef __cplusplus
}
#endif

#endif /* COLOPRESSO_GUI_CORE_H */
