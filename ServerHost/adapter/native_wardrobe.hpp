#pragma once
#include "json.hpp"
#include <mbedtls/base64.h>
#include <array>
#include <string>
#include <string_view>

namespace native_wardrobe {
// The compact transport only changes the representation. The admission
// key check and the world's signature verification still consume exactly
// the original pair of lowercase hexadecimal fields.
inline bool expand(nlohmann::json &value) {
  auto field = value.find("compact");
  if (field == value.end()) return true; // legacy request
  if (value.size() != 1 || !field->is_string()) return false;
  const auto &encoded = field->get_ref<const std::string &>();
  constexpr size_t part = 256, length = 4 * ((2 * part + 2) / 3);
  if (encoded.size() != length || encoded.back() != '=') return false;
  std::array<unsigned char, 2 * part> bytes;
  size_t size = 0;
  if (mbedtls_base64_decode(bytes.data(), bytes.size(), &size,
          reinterpret_cast<const unsigned char *>(encoded.data()), length) != 0 ||
      size != bytes.size()) return false;
  // Reject whitespace, nonzero padding bits and noncanonical alphabets.
  std::array<unsigned char, length + 1> canonical;
  if (mbedtls_base64_encode(canonical.data(), canonical.size(), &size, bytes.data(), bytes.size()) != 0 ||
      std::string_view(reinterpret_cast<const char *>(canonical.data()), size) != encoded) return false;
  auto hex = [&](size_t start) {
    constexpr char digits[] = "0123456789abcdef";
    std::string result;
    result.reserve(part * 2);
    for (size_t i = start; i < start + part; ++i) {
      result += digits[bytes[i] >> 4];
      result += digits[bytes[i] & 15];
    }
    return result;
  };
  value = {{"key", hex(0)}, {"proof", hex(part)}};
  return true;
}
} // namespace native_wardrobe
