# Third-party notices

The MIT licence in [LICENSE](LICENSE) covers the code and content written or made by the repository's author (redos7).
It does **not** relicense anything listed below: each third-party component keeps its own licence, and R.E.P.O. itself
(the game, its code and assets, by semiwork) is not part of this repository and not covered by any licence here. The
mod is built against the game's own assemblies from a player's install; a server never needs the game.

Licence information comes from the components’ own licence files, SPDX headers and Cargo manifests.

## Included in this repository

| Component | Where | Licence | Notes |
|---|---|---|---|
| physx-sys 0.8.2 (Embark Studios) | `Server/vendor/physx-sys/` | MIT OR Apache-2.0 (`LICENSE-MIT`, `LICENSE-APACHE`) | Rust bindings, vendored; see `Server/vendor/README.md` |
| NVIDIA PhysX 4.1.2 (branch 4.1, commit a2c0428) | `Server/vendor/physx-sys/PhysX/` | BSD-3-Clause (`LICENSE-BSD`, © 2019 NVIDIA Corporation) | the crate's `LICENSE` file states the combination: `(MIT OR Apache-2.0) AND BSD-3-Clause` |
| Fonts: Lobster, Ruslan Display, PT Sans Narrow, Yeseva One, Neucha, Playfair Display SC, Marck Script, Pacifico | `Mod/FestiveFonts/` (embedded unmodified in the mod DLL) | SIL Open Font License 1.1 | full texts and copyright lines in `Mod/FestiveFonts/LICENSES.txt` |
| Music: "Cool Vibes", "Bossa Antigua", "Vibing Over Venus" by Kevin MacLeod (incompetech.com) | `Mod/Bar/lounge-1.ogg`, `lounge-2.ogg`, `lounge-3.ogg` (embedded in the mod DLL) | Creative Commons Attribution 4.0 International, https://creativecommons.org/licenses/by/4.0/ | changed: silence at the ends cut, level evened, re-encoded |
| Patches to Luxon / Luxon Server | `ServerHost/adapter/patches/` | BSD-3-Clause (the licence of the projects they change) | changes made for this server |

## Fetched while building (not stored in this repository)

The adapter (`ServerHost/adapter/CMakeLists.txt`) downloads Luxon Server at a pinned commit; Luxon Server's own build
downloads the rest. Anyone who ships **binaries** must ship these notices with them.

| Component | Used by | Source | Licence (verified from) |
|---|---|---|---|
| Luxon Server @ e4bab98 | adapter | https://github.com/niansa/LuxonServer | BSD-3-Clause, © the Luxon Server contributors (`LICENSE`) |
| Luxon @ 81458d7 (submodule) | adapter | https://gitlab.com/luxon_project/Luxon | BSD-3-Clause, © the Luxon contributors (`LICENSE`) |
| Tracy (submodule; profiler not enabled) | adapter build | https://github.com/wolfpld/tracy | BSD-3-Clause, © Bartosz Taudul (`LICENSE`) |
| Mbed TLS 3.6.5 | adapter (transport encryption, room-password PBKDF2) | https://github.com/Mbed-TLS/mbedtls | Apache-2.0 OR GPL-2.0-or-later (`LICENSE`); used here under **Apache-2.0** |
| spdlog 1.17.0 | adapter logging | https://github.com/gabime/spdlog | MIT (`LICENSE`) |
| magic_enum 0.9.7 | adapter | https://github.com/Neargye/magic_enum | MIT (`LICENSE`) |
| Boost.PFR (boost-1.91.0) | adapter | https://github.com/boostorg/pfr | BSL-1.0 (`LICENSE_1_0.txt`) |
| commoncpp 1.2.1 | adapter | https://gitlab.com/niansa/commoncpp | Unlicense (`LICENSE`) |
| nlohmann/json (`json.hpp`, inside Luxon Server) | adapter | Luxon Server tree | MIT (SPDX header) |
| SQLite (`sqlite3.c`, inside Luxon Server) | adapter settings | Luxon Server tree | public domain (file header) |
| ring 0.17.14 | world | [crates.io](https://crates.io/crates/ring/0.17.14) | Apache-2.0 AND ISC. See the bundled BoringSSL, fiat-crypto and once_cell notices below. |
| untrusted 0.9.0 | world | [crates.io](https://crates.io/crates/untrusted/0.9.0) | ISC, © 2015–2016 Brian Smith (`LICENSE.txt`) |
| getrandom 0.2.17 | world | [crates.io](https://crates.io/crates/getrandom/0.2.17) | MIT OR Apache-2.0 (`LICENSE-MIT`, `LICENSE-APACHE`) |
| cfg-if 1.0.5 | world | [crates.io](https://crates.io/crates/cfg-if/1.0.5) | MIT OR Apache-2.0 (`LICENSE-MIT`, `LICENSE-APACHE`) |
| Other Rust crates in `Server/Cargo.lock` (serde, serde_json, libc, glam/glamx, num-*, bytemuck, …) | world | crates.io | MIT OR Apache-2.0 (most), Apache-2.0, MIT, Zlib OR Apache-2.0 OR MIT, Unlicense OR MIT, Unicode-3.0 (unicode-ident). Check the Cargo dependency tree for each target before packaging. |

The macOS arm64 world package groups Rust licence files under `Notices/<crate>-<version>/`.
For `ring`, include `LICENSE`, `LICENSE-other-bits`, `LICENSE-BoringSSL` and the copyright and
permission notices from ISC-licensed source headers. Keep `third_party/fiat/LICENSE` and both
`src/polyfill/once_cell/LICENSE-APACHE` and `src/polyfill/once_cell/LICENSE-MIT` at their original
paths within the crate’s notice directory.

Not fetched by this project's builds: sanmake (disabled), embedresource (Windows only).

## Used at run time, installed separately (optional film fetcher)

| Component | Licence |
|---|---|
| yt-dlp | Unlicense |
| FFmpeg | LGPL-2.1+ or GPL, depending on the build your distribution ships |

## Referenced, never redistributed

- The game's assemblies (Unity, Photon PUN/Realtime, TextMeshPro, …) — taken from a player's own R.E.P.O. install when
  building the mod; property of their owners. Test probes under `References/` reference the Photon SDK the same way.
- BepInEx and HarmonyX — the mod loader the mod runs in, referenced from the player's install; not in this repository.

## Generated assets

Models, textures, images and sounds under `Players/`, `Tripo/`, `Map/`, `Audio/`, `Mod/` and `Authoring/` were made by
the author (except what the table above names), several with generation services (Tripo, Meshy, ElevenLabs via Unity AI and others; provenance files such as
`*.unityai.json` and `Authoring/*/sources.json` record them). The terms of those services apply in addition to the MIT
licence.
