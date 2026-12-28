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

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#include <colopresso.h>

#include "colopresso_gui_core.h"

#define PNGX_QUALITY_SPREAD 15

static inline uint8_t min_quality(uint8_t quality)
{
    return quality > PNGX_QUALITY_SPREAD ? (uint8_t)(quality - PNGX_QUALITY_SPREAD) : 0;
}

COLOPRESSO_GUI_CORE_API extern int32_t cgui_convert(uint8_t format, uint8_t quality, bool lossless,
                                                    uint8_t pngx_mode, const uint8_t *input,
                                                    size_t input_size, uint8_t **output,
                                                    size_t *output_size)
{
    cpres_config_t config;
    uint32_t threads;

    if (!input || !output || !output_size || quality > 100) {
        return (int32_t)CPRES_ERROR_INVALID_PARAMETER;
    }

    *output = NULL;
    *output_size = 0;

    threads = cgui_thread_count();
    cpres_config_init_defaults(&config);
    config.webp_quality = (float)quality;
    config.webp_lossless = lossless;
    config.webp_thread_level = threads > 1 ? 1 : 0;
    config.avif_quality = (float)quality;
    config.avif_lossless = lossless;
    config.avif_threads = (int)threads;
    config.pngx_lossy_enable = !lossless;
    config.pngx_lossy_type = (int)pngx_mode;
    config.pngx_lossy_quality_min = (int)min_quality(quality);
    config.pngx_lossy_quality_max = (int)quality;
    config.pngx_threads = (int)threads;

    switch (format) {
    case CGUI_FORMAT_WEBP:
        return (int32_t)cpres_encode_webp_memory(input, input_size, output, output_size, &config);
    case CGUI_FORMAT_AVIF:
        return (int32_t)cpres_encode_avif_memory(input, input_size, output, output_size, &config);
    case CGUI_FORMAT_PNG:
        return (int32_t)cpres_encode_pngx_memory(input, input_size, output, output_size, &config);
    default:
        return (int32_t)CPRES_ERROR_INVALID_FORMAT;
    }
}

COLOPRESSO_GUI_CORE_API extern void cgui_free(uint8_t *data)
{
    cpres_free(data);
}

COLOPRESSO_GUI_CORE_API extern const char *cgui_error_string(int32_t error)
{
    return cpres_error_string((cpres_error_t)error);
}

COLOPRESSO_GUI_CORE_API extern uint32_t cgui_thread_count(void)
{
    uint32_t threads;

    threads = cpres_is_threads_enabled() ? cpres_get_default_thread_count() : 1;

    return threads == 0 ? 1 : threads;
}
