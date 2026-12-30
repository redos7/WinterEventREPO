# FetchContent can reuse a checkout from an earlier build. Skip only
# patches whose reverse applies cleanly to those exact sources.
function(apply_luxon_patch directory name)
  set(patch "${CMAKE_CURRENT_LIST_DIR}/patches/${name}.patch")
  execute_process(COMMAND git -C "${directory}" apply --check --reverse --whitespace=nowarn "${patch}"
    ERROR_QUIET RESULT_VARIABLE already_applied)
  if(NOT already_applied EQUAL 0)
    execute_process(COMMAND git -C "${directory}" apply --whitespace=nowarn "${patch}"
      COMMAND_ERROR_IS_FATAL ANY)
  endif()
endfunction()

apply_luxon_patch(. 0002-drain-scheduled-tasks-and-deadlines)
apply_luxon_patch(Luxon 0001-bounded-loading-grace)
apply_luxon_patch(Luxon 0003-retry-early-handshake-data)
apply_luxon_patch(Luxon 0004-fast-admission-retries)
# Later patches share context with the earlier handshake code. Unwind
# them in reverse order before checking or applying the base patches.
foreach(name IN ITEMS 0009-early-control-probe 0008-entry-fragment-gaps)
  set(entry_patch "${CMAKE_CURRENT_LIST_DIR}/patches/${name}.patch")
  execute_process(COMMAND git -C Luxon apply --check --reverse --whitespace=nowarn "${entry_patch}"
    ERROR_QUIET RESULT_VARIABLE already_applied)
  if(already_applied EQUAL 0)
    execute_process(COMMAND git -C Luxon apply --reverse --whitespace=nowarn "${entry_patch}"
      COMMAND_ERROR_IS_FATAL ANY)
  endif()
endforeach()
apply_luxon_patch(Luxon 0005-handshake-timing)
apply_luxon_patch(Luxon 0006-opening-recovery)
apply_luxon_patch(Luxon 0007-preserve-retry-deadlines)
apply_luxon_patch(Luxon 0008-entry-fragment-gaps)
apply_luxon_patch(Luxon 0009-early-control-probe)
