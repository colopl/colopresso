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

#include <math.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#if defined(_WIN32)
#include <windows.h>
#elif defined(__APPLE__)
#include <sys/sysctl.h>
#include <sys/types.h>
#endif

#include <colopresso.h>
#include <colopresso/datetime.h>

#include "colopresso_gui_core.h"

#define PROTECTED_COLORS_MAX            256
#define ARRAY_COUNT(array)              (sizeof(array) / sizeof((array)[0]))
#define CONFIG_OPTION(id, member, kind) {id, offsetof(option_state_t, config.member), kind}
#if defined(_M_ARM64) || defined(__aarch64__)
#define ARCHITECTURE "arm64"
#else
#define ARCHITECTURE "x64"
#endif

typedef enum {
    OPTION_BOOL,
    OPTION_INT,
    OPTION_FLOAT,
    OPTION_PERCENT, /* float from 0.0 to 1.0, exposed as 0 to 100 */
} option_kind_t;

typedef struct {
    cpres_config_t config;
    bool dither_auto;
} option_state_t;

typedef struct {
    const char *id;
    size_t offset;
    option_kind_t kind;
} option_def_t;

static const option_def_t WEBP_OPTIONS[] = {
    CONFIG_OPTION("quality", webp_quality, OPTION_FLOAT),
    CONFIG_OPTION("lossless", webp_lossless, OPTION_BOOL),
    CONFIG_OPTION("method", webp_method, OPTION_INT),
    CONFIG_OPTION("target_size", webp_target_size, OPTION_INT),
    CONFIG_OPTION("target_psnr", webp_target_psnr, OPTION_FLOAT),
    CONFIG_OPTION("filter_strength", webp_filter_strength, OPTION_INT),
    CONFIG_OPTION("filter_sharpness", webp_filter_sharpness, OPTION_INT),
    CONFIG_OPTION("filter_type", webp_filter_type, OPTION_INT),
    CONFIG_OPTION("autofilter", webp_autofilter, OPTION_BOOL),
    CONFIG_OPTION("alpha_compression", webp_alpha_compression, OPTION_BOOL),
    CONFIG_OPTION("alpha_filtering", webp_alpha_filtering, OPTION_INT),
    CONFIG_OPTION("alpha_quality", webp_alpha_quality, OPTION_INT),
    CONFIG_OPTION("segments", webp_segments, OPTION_INT),
    CONFIG_OPTION("sns_strength", webp_sns_strength, OPTION_INT),
    CONFIG_OPTION("pass", webp_pass, OPTION_INT),
    CONFIG_OPTION("preprocessing", webp_preprocessing, OPTION_INT),
    CONFIG_OPTION("partitions", webp_partitions, OPTION_INT),
    CONFIG_OPTION("partition_limit", webp_partition_limit, OPTION_INT),
    CONFIG_OPTION("near_lossless", webp_near_lossless, OPTION_INT),
    CONFIG_OPTION("emulate_jpeg_size", webp_emulate_jpeg_size, OPTION_BOOL),
    CONFIG_OPTION("low_memory", webp_low_memory, OPTION_BOOL),
    CONFIG_OPTION("exact", webp_exact, OPTION_BOOL),
    CONFIG_OPTION("use_delta_palette", webp_use_delta_palette, OPTION_BOOL),
    CONFIG_OPTION("use_sharp_yuv", webp_use_sharp_yuv, OPTION_BOOL),
};

static const option_def_t AVIF_OPTIONS[] = {
    CONFIG_OPTION("quality", avif_quality, OPTION_FLOAT),
    CONFIG_OPTION("alpha_quality", avif_alpha_quality, OPTION_INT),
    CONFIG_OPTION("lossless", avif_lossless, OPTION_BOOL),
    CONFIG_OPTION("speed", avif_speed, OPTION_INT),
};

static const option_def_t PNGX_OPTIONS[] = {
    CONFIG_OPTION("pngx_level", pngx_level, OPTION_INT),
    CONFIG_OPTION("pngx_strip_safe", pngx_strip_safe, OPTION_BOOL),
    CONFIG_OPTION("pngx_optimize_alpha", pngx_optimize_alpha, OPTION_BOOL),
    CONFIG_OPTION("pngx_lossy_enable", pngx_lossy_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_lossy_type", pngx_lossy_type, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_max_colors", pngx_lossy_max_colors, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_reduced_bits_rgb", pngx_lossy_reduced_bits_rgb, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_reduced_alpha_bits", pngx_lossy_reduced_alpha_bits, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_quality_min", pngx_lossy_quality_min, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_quality_max", pngx_lossy_quality_max, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_speed", pngx_lossy_speed, OPTION_INT),
    CONFIG_OPTION("pngx_lossy_dither_level", pngx_lossy_dither_level, OPTION_PERCENT),
    CONFIG_OPTION("pngx_saliency_map_enable", pngx_saliency_map_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_chroma_anchor_enable", pngx_chroma_anchor_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_adaptive_dither_enable", pngx_adaptive_dither_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_gradient_boost_enable", pngx_gradient_boost_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_chroma_weight_enable", pngx_chroma_weight_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_postprocess_smooth_enable", pngx_postprocess_smooth_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_postprocess_smooth_importance_cutoff",
                  pngx_postprocess_smooth_importance_cutoff, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_gradient_profile_enable",
                  pngx_palette256_gradient_profile_enable, OPTION_BOOL),
    CONFIG_OPTION("pngx_palette256_gradient_dither_floor", pngx_palette256_gradient_dither_floor,
                  OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_alpha_bleed_enable", pngx_palette256_alpha_bleed_enable,
                  OPTION_BOOL),
    CONFIG_OPTION("pngx_palette256_alpha_bleed_max_distance",
                  pngx_palette256_alpha_bleed_max_distance, OPTION_INT),
    CONFIG_OPTION("pngx_palette256_alpha_bleed_opaque_threshold",
                  pngx_palette256_alpha_bleed_opaque_threshold, OPTION_INT),
    CONFIG_OPTION("pngx_palette256_alpha_bleed_soft_limit", pngx_palette256_alpha_bleed_soft_limit,
                  OPTION_INT),
    CONFIG_OPTION("pngx_palette256_profile_opaque_ratio_threshold",
                  pngx_palette256_profile_opaque_ratio_threshold, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_profile_gradient_mean_max",
                  pngx_palette256_profile_gradient_mean_max, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_profile_saturation_mean_max",
                  pngx_palette256_profile_saturation_mean_max, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_tune_opaque_ratio_threshold",
                  pngx_palette256_tune_opaque_ratio_threshold, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_tune_gradient_mean_max", pngx_palette256_tune_gradient_mean_max,
                  OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_tune_saturation_mean_max",
                  pngx_palette256_tune_saturation_mean_max, OPTION_FLOAT),
    CONFIG_OPTION("pngx_palette256_tune_speed_max", pngx_palette256_tune_speed_max, OPTION_INT),
    CONFIG_OPTION("pngx_palette256_tune_quality_min_floor", pngx_palette256_tune_quality_min_floor,
                  OPTION_INT),
    CONFIG_OPTION("pngx_palette256_tune_quality_max_target",
                  pngx_palette256_tune_quality_max_target, OPTION_INT),
    {"pngx_lossy_dither_auto", offsetof(option_state_t, dither_auto), OPTION_BOOL},
};

static inline const option_def_t *find_option(uint8_t format, const char *id)
{
    const option_def_t *defs;
    size_t count, i;

    switch (format) {
    case CGUI_FORMAT_WEBP:
        defs = WEBP_OPTIONS;
        count = ARRAY_COUNT(WEBP_OPTIONS);
        break;
    case CGUI_FORMAT_AVIF:
        defs = AVIF_OPTIONS;
        count = ARRAY_COUNT(AVIF_OPTIONS);
        break;
    case CGUI_FORMAT_PNGX:
        defs = PNGX_OPTIONS;
        count = ARRAY_COUNT(PNGX_OPTIONS);
        break;
    default:
        return NULL;
    }

    for (i = 0; i < count; ++i) {
        if (strcmp(defs[i].id, id) == 0) {
            return &defs[i];
        }
    }

    return NULL;
}

static inline double load_option(const option_state_t *state, const option_def_t *def)
{
    const void *source;

    source = (const uint8_t *)state + def->offset;

    switch (def->kind) {
    case OPTION_BOOL:
        return *(const bool *)source ? 1.0 : 0.0;
    case OPTION_INT:
        return (double)*(const int *)source;
    case OPTION_PERCENT:
        return (double)*(const float *)source * 100.0;
    case OPTION_FLOAT:
    default:
        return (double)*(const float *)source;
    }
}

static inline bool store_option(option_state_t *state, const option_def_t *def, double value)
{
    void *target;

    /* Also rejects NaN. */
    if (!(value >= (double)INT32_MIN && value <= (double)INT32_MAX)) {
        return false;
    }

    target = (uint8_t *)state + def->offset;

    switch (def->kind) {
    case OPTION_BOOL:
        *(bool *)target = value != 0.0;
        break;
    case OPTION_INT:
        *(int *)target = (int)value;
        break;
    case OPTION_PERCENT:
        *(float *)target = (float)(value / 100.0);
        break;
    case OPTION_FLOAT:
    default:
        *(float *)target = (float)value;
        break;
    }

    return true;
}

static inline void init_state(option_state_t *state, uint32_t thread_count)
{
    uint32_t threads, max_threads;

    max_threads = cgui_max_thread_count();
    threads = thread_count == 0 ? cgui_thread_count() : thread_count;
    if (threads > max_threads) {
        threads = max_threads;
    }

    cpres_config_init_defaults(&state->config);
    state->config.webp_thread_level = threads > 1 ? 1 : 0;
    state->config.avif_threads = (int)threads;
    state->config.pngx_threads = (int)threads;
    state->dither_auto = false;
}

/* Settings whose meaning depends on the reduction type, as in the Electron addon. */
static inline void resolve_reduction_type(option_state_t *state)
{
    cpres_config_t *config;

    config = &state->config;

    if (config->pngx_lossy_type == CPRES_PNGX_LOSSY_TYPE_LIMITED_RGBA4444 && state->dither_auto) {
        config->pngx_lossy_dither_level = -1.0f;
    }

    if (config->pngx_lossy_type == CPRES_PNGX_LOSSY_TYPE_REDUCED_RGBA32 &&
        config->pngx_lossy_max_colors >= COLOPRESSO_PNGX_REDUCED_COLORS_MIN) {
        config->pngx_lossy_reduced_colors = config->pngx_lossy_max_colors;
    }
}

/* Whether the system emulates another architecture for this process. */
static inline bool is_emulated(void)
{
#if defined(_WIN32)
    USHORT process_machine, native_machine;

    /* An emulated x64 process is no WOW64 process, so only the machine of the computer tells. */
    return IsWow64Process2(GetCurrentProcess(), &process_machine, &native_machine) &&
           native_machine == IMAGE_FILE_MACHINE_ARM64 && strcmp(ARCHITECTURE, "arm64") != 0;
#elif defined(__APPLE__)
    size_t size;
    int translated;

    translated = 0;
    size = sizeof(translated);

    return sysctlbyname("sysctl.proc_translated", &translated, &size, NULL, 0) == 0 &&
           translated == 1;
#else
    return false;
#endif
}

COLOPRESSO_GUI_CORE_API extern int32_t
cgui_convert(uint8_t format, const cgui_option_t *options, size_t option_count,
             const uint8_t *protected_colors, size_t protected_color_count, uint32_t thread_count,
             const uint8_t *input, size_t input_size, uint8_t **output, size_t *output_size)
{
    const option_def_t *def;
    option_state_t state;
    cpres_rgba_color_t colors[PROTECTED_COLORS_MAX];
    size_t i;

    if (!input || !output || !output_size || (!options && option_count > 0) ||
        (!protected_colors && protected_color_count > 0) ||
        protected_color_count > PROTECTED_COLORS_MAX) {
        return (int32_t)CPRES_ERROR_INVALID_PARAMETER;
    }

    *output = NULL;
    *output_size = 0;

    init_state(&state, thread_count);

    for (i = 0; i < option_count; ++i) {
        def = options[i].id ? find_option(format, options[i].id) : NULL;
        if (!def || !store_option(&state, def, options[i].value)) {
            return (int32_t)CPRES_ERROR_INVALID_PARAMETER;
        }
    }

    resolve_reduction_type(&state);

    for (i = 0; i < protected_color_count; ++i) {
        colors[i].r = protected_colors[i * 4];
        colors[i].g = protected_colors[i * 4 + 1];
        colors[i].b = protected_colors[i * 4 + 2];
        colors[i].a = protected_colors[i * 4 + 3];
    }

    if (protected_color_count > 0) {
        state.config.pngx_protected_colors = colors;
        state.config.pngx_protected_colors_count = (int)protected_color_count;
    }

    switch (format) {
    case CGUI_FORMAT_WEBP:
        return (int32_t)cpres_encode_webp_memory(input, input_size, output, output_size,
                                                 &state.config);
    case CGUI_FORMAT_AVIF:
        return (int32_t)cpres_encode_avif_memory(input, input_size, output, output_size,
                                                 &state.config);
    case CGUI_FORMAT_PNGX:
        return (int32_t)cpres_encode_pngx_memory(input, input_size, output, output_size,
                                                 &state.config);
    default:
        return (int32_t)CPRES_ERROR_INVALID_FORMAT;
    }
}

COLOPRESSO_GUI_CORE_API extern bool cgui_option_default(uint8_t format, const char *id,
                                                        double *value)
{
    const option_def_t *def;
    option_state_t state;

    if (!id || !value) {
        return false;
    }

    def = find_option(format, id);
    if (!def) {
        return false;
    }

    init_state(&state, 0);
    *value = load_option(&state, def);

    return true;
}

COLOPRESSO_GUI_CORE_API extern void cgui_format_size(uint64_t bytes, char *text, size_t text_size)
{
    const char *const units[] = {"B", "KiB", "MiB", "GiB"};
    uint8_t unit;
    double value;

    if (bytes == 0) {
        snprintf(text, text_size, "0 B");

        return;
    }

    unit = 0;
    value = (double)bytes;
    while (value >= 1024.0 && unit < ARRAY_COUNT(units) - 1) {
        value /= 1024.0;
        ++unit;
    }

    snprintf(text, text_size, "%.1f %s", value, units[unit]);
}

COLOPRESSO_GUI_CORE_API extern void cgui_format_change(uint64_t input_size, uint64_t output_size,
                                                       char *text, size_t text_size)
{
    double percent;

    percent = round(((double)output_size / (double)input_size - 1.0) * 100.0);
    if (percent == 0.0) {
        snprintf(text, text_size, "0%%");
    } else {
        snprintf(text, text_size, "%+.0f%%", percent);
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

COLOPRESSO_GUI_CORE_API extern uint32_t cgui_max_thread_count(void)
{
    uint32_t threads;

    threads = cpres_is_threads_enabled() ? cpres_get_max_thread_count() : 1;

    return threads == 0 ? 1 : threads;
}

COLOPRESSO_GUI_CORE_API extern const char *cgui_architecture(void)
{
    return ARCHITECTURE;
}

COLOPRESSO_GUI_CORE_API extern const char *cgui_native_architecture(void)
{
    return is_emulated() ? "arm64" : ARCHITECTURE;
}

COLOPRESSO_GUI_CORE_API extern void cgui_build_info(char *text, size_t text_size)
{
    uint32_t version, webp, png, avif, oxipng, imagequant;
    char threads[64];
    cpres_datetime_buildtime_str_t build_time;

    version = cpres_get_version();
    webp = cpres_get_libwebp_version();
    png = cpres_get_libpng_version();
    avif = cpres_get_libavif_version();
    oxipng = cpres_get_pngx_oxipng_version();
    imagequant = cpres_get_pngx_libimagequant_version();

    if (cpres_is_threads_enabled()) {
        snprintf(threads, sizeof(threads), "enabled (default: %u, max: %u)",
                 (unsigned int)cgui_thread_count(), (unsigned int)cgui_max_thread_count());
    } else {
        snprintf(threads, sizeof(threads), "disabled");
    }

    if (!cpres_datetime_buildtime2str(cpres_get_buildtime(), build_time)) {
        snprintf(build_time, sizeof(build_time), "unknown");
    }

    /* Every library packs its version in another way. */
    snprintf(text, text_size,
             "libcolopresso: %u.%u.%u\n"
             "libwebp: %u.%u.%u\n"
             "libpng: %u.%u.%u\n"
             "libavif: %u.%u.%u\n"
             "oxipng: %u.%u.%u\n"
             "libimagequant: %u.%u.%u\n"
             "Threads: %s\n"
             "C / C++: %s\n"
             "Rust: %s\n"
             "Architecture: %s\n"
             "Build time: %s",
             (unsigned int)(version / 1000000), (unsigned int)(version % 1000000 / 1000),
             (unsigned int)(version % 1000), (unsigned int)((webp >> 16) & 0xff),
             (unsigned int)((webp >> 8) & 0xff), (unsigned int)(webp & 0xff),
             (unsigned int)(png / 10000), (unsigned int)(png % 10000 / 100),
             (unsigned int)(png % 100), (unsigned int)(avif / 1000000),
             (unsigned int)(avif % 1000000 / 10000), (unsigned int)(avif % 10000 / 100),
             (unsigned int)(oxipng / 10000), (unsigned int)(oxipng % 10000 / 100),
             (unsigned int)(oxipng % 100), (unsigned int)(imagequant / 10000),
             (unsigned int)(imagequant % 10000 / 100), (unsigned int)(imagequant % 100), threads,
             cpres_get_compiler_version_string(), cpres_get_rust_version_string(), ARCHITECTURE,
             build_time);
}
