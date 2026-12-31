#pragma once
// How many props there are and which one an entry is about, in the prop stream (event 188, "NP01"). Up to 255 the two bytes for each are what they have always been:
// the count and how many entries follow; the index and its flags. Past that (2.38: the bar's glasses) the upper bits stand in bits that were never used: two of the count
// over the number of entries (at most 40), four of an index over the flags (bit 0 asleep, bits 1 to 3 up to four holders). Mod/NativeProps.cs, Observe, reads it.
#include <cstddef>
#include <cstdint>
#include <utility>

namespace native_props {
constexpr size_t Most = 1023;      // props in a world
constexpr size_t EntriesMost = 40; // in one datagram (982 bytes)

using Two = std::pair<uint8_t, uint8_t>;
constexpr Two counts(size_t props, size_t entries) {
  return {uint8_t(props & 0xff), uint8_t((entries & 0x3f) | (props >> 8 & 3) << 6)};
}
constexpr Two entry(size_t index, uint32_t flags) {
  return {uint8_t(index & 0xff), uint8_t((flags & 0x0f) | (index >> 8 & 15) << 4)};
}
// The way back, as the client reads it.
constexpr size_t props_of(Two t) { return t.first | size_t(t.second >> 6) << 8; }
constexpr size_t entries_of(Two t) { return t.second & 0x3f; }
constexpr size_t index_of(Two t) { return t.first | size_t(t.second >> 4) << 8; }
constexpr uint32_t flags_of(Two t) { return t.second & 0x0f; }
} // namespace native_props
