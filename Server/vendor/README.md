# vendor

## physx-sys (PhysX 4.1.2)

The world's physics engine (see `src/physics`): NVIDIA PhysX **4.1.2**, the version Unity 6000.3 ships and REPO runs,
built by Embark's Rust bindings.

- `physx-sys/` is physx-sys **0.8.2** from crates.io (Embark, MIT/Apache-2.0; the last release on PhysX 4 — 0.10 and
  later are PhysX 5), with its bundled PhysX 4.1.1 replaced by NVIDIA's 4.1.2: `PhysX/physx/source`,
  `PhysX/physx/include`, `PhysX/pxshared/include` and `PhysX/physx/version.txt` from
  https://github.com/NVIDIAGameWorks/PhysX branch `4.1`, commit a2c0428 (BSD-3, `physx-sys/LICENSE-BSD`).
- Kept from Embark: `PhysX/physx/source/foundation/include/unix/neon/PsUnixNeonInlineAoS.h` (4.1.2's passes a lane
  index that is not a constant to `vdupq_lane_f32`, which clang on arm64 refuses) and
  `PhysX/physx/source/common/src/CmMathUtils.cpp` (Embark's own).
- The public headers the bindings were generated from differ between 4.1.1 and 4.1.2 only in comments, one new rigid
  body flag (`eFORCE_KINE_KINE_NOTIFICATIONS`) and the order of an articulation enum; no struct the world uses changes
  its layout. The 2.19 spike's scenarios came out bit for bit the same on both.
- Build: ~30 s of C++ from scratch (cached by cargo afterwards); the world's binary grows by some 3 MB.

To refresh: copy the crate from `~/.cargo/registry/src/*/physx-sys-0.8.2`, rsync the four 4.1.2 paths over it, put
back the two Embark files above, and run the parity tests (`cargo test --release parity`).
