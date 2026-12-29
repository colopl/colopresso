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
#define CGUI_FORMAT_PNGX 2

#ifdef __cplusplus
extern "C" {
#endif

/* One setting by the id used in shared/settings.json. Toggles use 0 and 1. */
typedef struct {
    const char *id;
    double value;
} cgui_option_t;

typedef struct cgui_zip cgui_zip_t;

/*
 * Converts one PNG held in memory. Settings that are not listed keep the library default.
 * protected_colors holds protected_color_count RGBA quadruplets (up to 256). thread_count is
 * limited to cgui_max_thread_count(), and 0 means cgui_thread_count(). Returns 0 on success,
 * otherwise a cpres_error_t value. Release *output with cgui_free().
 */
COLOPRESSO_GUI_CORE_API extern int32_t
cgui_convert(uint8_t format, const cgui_option_t *options, size_t option_count,
             const uint8_t *protected_colors, size_t protected_color_count, uint32_t thread_count,
             const uint8_t *input, size_t input_size, uint8_t **output, size_t *output_size);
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
/* The number of threads that a conversion uses unless the user chooses another one. */
COLOPRESSO_GUI_CORE_API extern uint32_t cgui_thread_count(void);
COLOPRESSO_GUI_CORE_API extern uint32_t cgui_max_thread_count(void);
/* The architecture of this library, "arm64" or "x64". */
COLOPRESSO_GUI_CORE_API extern const char *cgui_architecture(void);
/* The architecture of the computer, which differs while the system emulates an x64 app. */
COLOPRESSO_GUI_CORE_API extern const char *cgui_native_architecture(void);
/* Writes the versions of the libraries and the compilers, one per line. 1024 bytes suffice. */
COLOPRESSO_GUI_CORE_API extern void cgui_build_info(char *text, size_t text_size);

/*
 * Collects files in a ZIP archive in memory, without compression because images do not get smaller.
 * The names are UTF-8 and must differ. cgui_zip_add() and cgui_zip_finish() return false when the
 * memory or the 4 GiB of the format do not suffice. The data of cgui_zip_finish() belongs to the
 * archive, which takes no more files after it.
 */
COLOPRESSO_GUI_CORE_API extern cgui_zip_t *cgui_zip_create(void);
COLOPRESSO_GUI_CORE_API extern bool cgui_zip_add(cgui_zip_t *zip, const char *name,
                                                 const uint8_t *data, size_t size);
COLOPRESSO_GUI_CORE_API extern bool cgui_zip_finish(cgui_zip_t *zip, const uint8_t **data,
                                                    size_t *size);
COLOPRESSO_GUI_CORE_API extern void cgui_zip_destroy(cgui_zip_t *zip);

#ifdef __cplusplus
}
#endif

#endif /* COLOPRESSO_GUI_CORE_H */
