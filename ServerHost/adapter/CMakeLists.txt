cmake_minimum_required(VERSION 3.24)
# red-luxon-native: the Photon-compatible front door of a Starlight Cabaret server. It speaks Photon's UDP protocol to
# game clients (through Luxon Server, BSD-3, fetched below at a pinned commit with local patches) and forwards every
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
#   0003 (in Luxon)        allow early init data to retry after a lost handshake acknowledgement
#   0004 (in Luxon)        bounded fast retransmission while awaiting the native hello
#   0005 (in Luxon)        seed server RTT from the handshake and bound early retransmission
#   0006 (in Luxon)        earlier first probe and measured retries during room entry
#   0007 (in Luxon)        preserve missing packets' retry deadlines when later packets are acknowledged
#   0008 (in Luxon)        recover missing room fragments on gaps and retain delayed opening samples
#   0009 (in Luxon)        allow one early probe for small initial control replies
FetchContent_Declare(luxonserver
  GIT_REPOSITORY https://github.com/niansa/LuxonServer.git
  GIT_TAG e4bab98d8d6b3aee9ecf4035309a78a59b584f93
  GIT_SUBMODULES Luxon tracy
  GIT_SHALLOW FALSE
  UPDATE_DISCONNECTED TRUE
  PATCH_COMMAND ${CMAKE_COMMAND} -P "${CMAKE_CURRENT_SOURCE_DIR}/apply_luxon_patches.cmake")
FetchContent_MakeAvailable(luxonserver)

add_executable(red-luxon-native luxon_main.cpp)
# mbedcrypto is built for Luxon's encryption anyway; the adapter uses its PBKDF2 for room passwords.
target_link_libraries(red-luxon-native PRIVATE luxon_server_lib MbedTLS::mbedcrypto)
target_include_directories(red-luxon-native PRIVATE ${luxonserver_SOURCE_DIR}/src)
install(TARGETS red-luxon-native RUNTIME DESTINATION bin)

if(UNIX)
  add_executable(handshake_test EXCLUDE_FROM_ALL tests/handshake_test.cpp)
  target_link_libraries(handshake_test PRIVATE luxon_enet)
endif()
