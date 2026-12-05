# Starlight Cabaret 2.22.1

The client combines physics reconciliation, 28 costumes, the interactive fitting room, courtyard tracks and stage lighting. The world combines the physics update with server-side role checks for all 18 staff costumes.

- **Client.** The [Thunderstore package workflow](../../.github/workflows/thunderstore-package.yml) builds the player ZIP from the checked-in DLL on pushes to `main`. To reproduce it locally, run `python3 ci/package.py` at the repository root and import `dist/StarlightCabaret-2.22.1.zip` into your mod profile.
- **World for macOS on Apple Silicon.** [Download the server archive](./StarlightCabaret-World-macOS-arm64-2.22.1.zip). Use its executable and map with the existing 50 Hz PhysX transport. Keep the current save directory.
- **Verification.** [Integration test results](../../Authoring/physics-evidence/2.22.1/) and [the physics test fixtures](../../Authoring/physics/) are included in this revision.
