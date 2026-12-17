cmake_minimum_required(VERSION 3.24)
# red-luxon-native: the Photon-compatible front door of a Starlight Cabaret server. It speaks Photon's UDP protocol to
# game clients (through Luxon Server, BSD-3, fetched below at a pinned commit with two small patches) and forwards every
# game action to the Rust world over a private Unix socket.
#
# The production adapter MUST be optimised: without a build type CMake passes no -O flag, and at 60 players an
# unoptimised adapter delivered 14-22 world updates a second instead of 50 (16 Dec 2026). Release is the default here.
if(NOT CMAKE_BUILD_TYPE AND NOT CMAKE_CONFIGURATION_TYPES)
  set(CMAKE_BUILD_TYPE Release CACHE STRING "Build type (default Release)" FORCE)
endif()
project(StarlightAdapter LANGUAGES C CXX)
set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
include(FetchContent)

set(LUXON_SERVER_HOOKPOINTS ON CACHE BOOL "Supported admission hooks" FORCE)
set(LUXON_SERVER_ENABLE_COROUTINES OFF CACHE BOOL "Synchronous embedding" FORCE)
set(LUXON_SERVER_ENABLE_MULTIPROCESSING OFF CACHE BOOL "Keep management in one process" FORCE)
set(LUXON_SERVER_USE_SANMAKE OFF CACHE BOOL "No sanitizer" FORCE)
set(LUXON_SERVER_BUILD_FFI OFF CACHE BOOL "C++ API host" FORCE)

# Luxon Server (https://github.com/niansa/LuxonServer, BSD-3-Clause) with its Luxon submodule
# (https://gitlab.com/luxon_project/Luxon, BSD-3-Clause) at the commits production runs, plus:
#   0001 (in Luxon)        bounded disconnect grace while a client loads the level
#   0002 (in LuxonServer)  drain due scheduled tasks and deadlines in one pass (departure bursts)
FetchContent_Declare(luxonserver
  GIT_REPOSITORY https://github.com/niansa/LuxonServer.git
  GIT_TAG e4bab98d8d6b3aee9ecf4035309a78a59b584f93
  GIT_SUBMODULES Luxon tracy
  GIT_SHALLOW FALSE
  UPDATE_DISCONNECTED TRUE
  PATCH_COMMAND git apply --whitespace=nowarn ${CMAKE_CURRENT_SOURCE_DIR}/patches/0002-drain-scheduled-tasks-and-deadlines.patch
        COMMAND git -C Luxon apply --whitespace=nowarn ${CMAKE_CURRENT_SOURCE_DIR}/patches/0001-bounded-loading-grace.patch)
FetchContent_MakeAvailable(luxonserver)

add_executable(red-luxon-native luxon_main.cpp)
# mbedcrypto is built for Luxon's encryption anyway; the adapter uses its PBKDF2 for room passwords.
target_link_libraries(red-luxon-native PRIVATE luxon_server_lib MbedTLS::mbedcrypto)
target_include_directories(red-luxon-native PRIVATE ${luxonserver_SOURCE_DIR}/src)
install(TARGETS red-luxon-native RUNTIME DESTINATION bin)
