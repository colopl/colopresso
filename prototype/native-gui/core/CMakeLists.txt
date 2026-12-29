# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

# Shared library that the SwiftUI and WinUI prototypes load, so both share one conversion backend.
add_library(colopresso_gui_core SHARED colopresso_gui_core.c colopresso_gui_zip.c)
colopresso_set_c_standard(colopresso_gui_core)
target_compile_definitions(colopresso_gui_core PRIVATE COLOPRESSO_GUI_CORE_BUILD)
target_include_directories(colopresso_gui_core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(colopresso_gui_core PRIVATE colopresso)
set_target_properties(colopresso_gui_core PROPERTIES
  C_VISIBILITY_PRESET hidden
  LIBRARY_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/gui-core"
  RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/gui-core"
)
