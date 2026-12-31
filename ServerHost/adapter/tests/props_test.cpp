// The prop stream's two bytes, there and back: c++ -std=c++20 -I.. props_test.cpp && ./a.out
#include "native_props.hpp"
#undef NDEBUG
#include <cassert>
#include <cstdio>

using namespace native_props;
int main() {
  // Up to 255 props every byte is what it was before.
  for (size_t props = 1; props <= 255; props++)
    for (size_t entries = 0; entries <= EntriesMost; entries++)
      assert(counts(props, entries) == Two(uint8_t(props), uint8_t(entries)));
  for (size_t index = 0; index < 255; index++)
    for (uint32_t flags = 0; flags <= 9; flags++) // (asleep or not, up to four holders)
      assert(entry(index, flags) == Two(uint8_t(index), uint8_t(flags)));
  // Past that nothing gets mixed up: every index with every flag, every count with every number of entries.
  for (size_t index = 0; index <= Most; index++)
    for (uint32_t flags = 0; flags <= 9; flags++) {
      const auto t = entry(index, flags);
      assert(index_of(t) == index && flags_of(t) == flags);
    }
  for (size_t props = 1; props <= Most; props++)
    for (size_t entries = 0; entries <= EntriesMost; entries++) {
      const auto t = counts(props, entries);
      assert(props_of(t) == props && entries_of(t) == entries);
    }
  // The three at the edge, as bytes (ci/glass-tests in the mod's repository reads the same ones).
  assert(entry(255, 9) == Two(0xff, 0x09));
  assert(entry(256, 9) == Two(0x00, 0x19));
  assert(entry(303, 2) == Two(0x2f, 0x12));
  assert(counts(255, 40) == Two(0xff, 0x28));
  assert(counts(303, 40) == Two(0x2f, 0x68));
  std::puts("prop stream: 0 to 1023 there and back, up to 255 byte for byte as before");
}
