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

/*
 * Converts one PNG held in memory. pngx_mode takes a cpres_pngx_lossy_type_t value and is ignored
 * for the other formats. Returns 0 on success, otherwise a cpres_error_t value. Release *output
 * with cgui_free().
 */
COLOPRESSO_GUI_CORE_API extern int32_t cgui_convert(uint8_t format, uint8_t quality, bool lossless,
                                                    uint8_t pngx_mode, const uint8_t *input,
                                                    size_t input_size, uint8_t **output,
                                                    size_t *output_size);
COLOPRESSO_GUI_CORE_API extern void cgui_free(uint8_t *data);
COLOPRESSO_GUI_CORE_API extern const char *cgui_error_string(int32_t error);
COLOPRESSO_GUI_CORE_API extern uint32_t cgui_thread_count(void);

#ifdef __cplusplus
}
#endif

#endif /* COLOPRESSO_GUI_CORE_H */
