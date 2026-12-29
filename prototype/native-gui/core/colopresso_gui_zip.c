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
#include <stdlib.h>
#include <string.h>
#include <time.h>

#include "colopresso_gui_core.h"

#define CRC_TABLE_SIZE      256
#define LOCAL_HEADER_SIZE   30
#define CENTRAL_HEADER_SIZE 46
#define END_RECORD_SIZE     22
#define VERSION_NEEDED      20
#define FLAG_UTF8_NAME      0x0800
#define DOS_EPOCH_YEAR      80 /* 1980 as in struct tm */

typedef struct {
    uint8_t *data;
    size_t size, capacity;
} buffer_t;

struct cgui_zip {
    buffer_t files, directory;
    uint32_t crc_table[CRC_TABLE_SIZE];
    uint16_t count, dos_time, dos_date;
    bool finished;
};

static inline void put_u16(uint8_t *target, uint16_t value)
{
    target[0] = (uint8_t)value;
    target[1] = (uint8_t)(value >> 8);
}

static inline void put_u32(uint8_t *target, uint32_t value)
{
    put_u16(target, (uint16_t)value);
    put_u16(target + 2, (uint16_t)(value >> 16));
}

static inline bool reserve(buffer_t *buffer, size_t size)
{
    uint8_t *data;
    size_t capacity;

    /* The offsets in the archive have 32 bits. */
    if (size > UINT32_MAX || buffer->size > UINT32_MAX - size) {
        return false;
    }

    if (buffer->size + size <= buffer->capacity) {
        return true;
    }

    capacity = buffer->capacity > SIZE_MAX / 2 ? SIZE_MAX : buffer->capacity * 2;
    if (capacity < buffer->size + size) {
        capacity = buffer->size + size;
    }

    data = realloc(buffer->data, capacity);
    if (!data) {
        return false;
    }

    buffer->data = data;
    buffer->capacity = capacity;

    return true;
}

static inline void append(buffer_t *buffer, const void *data, size_t size)
{
    if (size == 0) {
        return;
    }

    memcpy(buffer->data + buffer->size, data, size);
    buffer->size += size;
}

static inline void init_crc_table(uint32_t *table)
{
    uint32_t i, value;
    uint8_t bit;

    for (i = 0; i < CRC_TABLE_SIZE; ++i) {
        value = i;
        for (bit = 0; bit < 8; ++bit) {
            value = (value >> 1) ^ ((value & 1) ? 0xEDB88320U : 0);
        }
        table[i] = value;
    }
}

static inline uint32_t calculate_crc(const uint32_t *table, const uint8_t *data, size_t size)
{
    uint32_t crc;
    size_t i;

    crc = UINT32_MAX;
    for (i = 0; i < size; ++i) {
        crc = (crc >> 8) ^ table[(crc ^ data[i]) & 0xFF];
    }

    return ~crc;
}

static inline void init_timestamp(cgui_zip_t *zip)
{
    struct tm local;
    time_t now;
    bool valid;

    now = time(NULL);
#if defined(_WIN32)
    valid = localtime_s(&local, &now) == 0;
#else
    valid = localtime_r(&now, &local) != NULL;
#endif

    /* January 1, 1980 is the first date of the format. */
    if (!valid || local.tm_year < DOS_EPOCH_YEAR) {
        zip->dos_date = (1 << 5) | 1;

        return;
    }

    zip->dos_time = (uint16_t)((local.tm_hour << 11) | (local.tm_min << 5) | (local.tm_sec / 2));
    zip->dos_date = (uint16_t)(((local.tm_year - DOS_EPOCH_YEAR) << 9) | ((local.tm_mon + 1) << 5) |
                               local.tm_mday);
}

/* The fields from the version to the length of the name are the same in both headers of a file. */
static inline void put_common_fields(const cgui_zip_t *zip, uint8_t *target, uint32_t crc,
                                     uint32_t size, uint16_t name_size)
{
    put_u16(target, VERSION_NEEDED);
    put_u16(target + 2, FLAG_UTF8_NAME);
    put_u16(target + 6, zip->dos_time);
    put_u16(target + 8, zip->dos_date);
    put_u32(target + 10, crc);
    put_u32(target + 14, size);
    put_u32(target + 18, size);
    put_u16(target + 22, name_size);
}

COLOPRESSO_GUI_CORE_API extern cgui_zip_t *cgui_zip_create(void)
{
    cgui_zip_t *zip;

    zip = calloc(1, sizeof(*zip));
    if (!zip) {
        return NULL;
    }

    init_crc_table(zip->crc_table);
    init_timestamp(zip);

    return zip;
}

COLOPRESSO_GUI_CORE_API extern bool cgui_zip_add(cgui_zip_t *zip, const char *name,
                                                 const uint8_t *data, size_t size)
{
    uint32_t crc;
    uint8_t local[LOCAL_HEADER_SIZE] = {0}, central[CENTRAL_HEADER_SIZE] = {0};
    size_t name_size;

    if (!zip || zip->finished || !name || (!data && size > 0)) {
        return false;
    }

    name_size = strlen(name);
    if (name_size == 0 || name_size > UINT16_MAX || zip->count == UINT16_MAX ||
        size > UINT32_MAX - sizeof(local) - name_size ||
        !reserve(&zip->files, sizeof(local) + name_size + size) ||
        !reserve(&zip->directory, sizeof(central) + name_size)) {
        return false;
    }

    crc = calculate_crc(zip->crc_table, data, size);

    put_u32(central, 0x02014B50U);
    put_u16(central + 4, VERSION_NEEDED);
    put_common_fields(zip, central + 6, crc, (uint32_t)size, (uint16_t)name_size);
    put_u32(central + 42, (uint32_t)zip->files.size);

    put_u32(local, 0x04034B50U);
    put_common_fields(zip, local + 4, crc, (uint32_t)size, (uint16_t)name_size);

    append(&zip->files, local, sizeof(local));
    append(&zip->files, name, name_size);
    append(&zip->files, data, size);
    append(&zip->directory, central, sizeof(central));
    append(&zip->directory, name, name_size);
    ++zip->count;

    return true;
}

COLOPRESSO_GUI_CORE_API extern bool cgui_zip_finish(cgui_zip_t *zip, const uint8_t **data,
                                                    size_t *size)
{
    uint8_t end[END_RECORD_SIZE] = {0};

    if (!zip || !data || !size) {
        return false;
    }

    if (!zip->finished) {
        if (!reserve(&zip->files, zip->directory.size + sizeof(end))) {
            return false;
        }

        put_u32(end, 0x06054B50U);
        put_u16(end + 8, zip->count);
        put_u16(end + 10, zip->count);
        put_u32(end + 12, (uint32_t)zip->directory.size);
        put_u32(end + 16, (uint32_t)zip->files.size);

        append(&zip->files, zip->directory.data, zip->directory.size);
        append(&zip->files, end, sizeof(end));
        zip->finished = true;
    }

    *data = zip->files.data;
    *size = zip->files.size;

    return true;
}

COLOPRESSO_GUI_CORE_API extern void cgui_zip_destroy(cgui_zip_t *zip)
{
    if (!zip) {
        return;
    }

    free(zip->files.data);
    free(zip->directory.data);
    free(zip);
}
