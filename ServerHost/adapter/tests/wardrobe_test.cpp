// Build with the same json.hpp, mbedTLS headers and libmbedcrypto as the adapter.
#include "native_wardrobe.hpp"
#include <cassert>
#include <iostream>

using J = nlohmann::json;

int main() {
  // Exercise every possible byte, including leading zeros, with distinct
  // halves so a swapped or truncated field cannot pass the comparison.
  std::array<unsigned char, 512> raw{};
  for (size_t i = 0; i < 256; ++i) {
    raw[i] = static_cast<unsigned char>(255 - i);
    raw[i + 256] = static_cast<unsigned char>(i);
  }
  std::array<unsigned char, 685> text{};
  size_t length = 0;
  assert(mbedtls_base64_encode(text.data(), text.size(), &length, raw.data(), raw.size()) == 0);
  const std::string encoded(reinterpret_cast<const char *>(text.data()), length);
  assert(encoded.size() == 684 && encoded.ends_with("/v8="));
  std::string expected;
  for (auto byte : raw) {
    constexpr char digits[] = "0123456789abcdef";
    expected.push_back(digits[byte / 16]);
    expected.push_back(digits[byte % 16]);
  }
  J legacy = {{"key", expected.substr(0, 512)}, {"proof", expected.substr(512)}};
  J value = {{"compact", encoded}};
  assert(native_wardrobe::expand(value) && value == legacy);
  assert(value.at("key") != legacy.at("proof"));
  std::cout << "PASS compact transport preserves all 512 bytes in the original key and proof fields\n";
  assert(native_wardrobe::expand(value) && value == legacy);
  std::cout << "PASS legacy hexadecimal wardrobe fields unchanged\n";

  auto invalid = [](J input) {
    const auto original = input;
    assert(!native_wardrobe::expand(input) && input == original);
  };
  invalid({{"compact", 3}});
  invalid({{"compact", nullptr}});
  invalid({{"compact", encoded}, {"key", expected.substr(0, 512)}});
  invalid({{"compact", encoded}, {"proof", expected.substr(512)}});
  invalid({{"compact", encoded.substr(1)}});
  invalid({{"compact", encoded + "="}});
  for (char c : {'\0', ' ', '\n', '!', '=', '-'}) {
    auto damaged = encoded;
    damaged[10] = c;
    invalid({{"compact", damaged}});
  }
  invalid({{"compact", encoded.substr(0, 683) + "A"}});
  invalid({{"compact", encoded.substr(0, 682) + "=="}});
  invalid({{"compact", encoded.substr(0, 682) + "9="}}); // nonzero unused bits
  std::cout << "PASS invalid lengths, padding, alphabet, types and ambiguous fields rejected\n";
}
