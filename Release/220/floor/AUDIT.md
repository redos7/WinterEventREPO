# 2.20 floor retry verification

Base product: `92d88eb`, containing floor fix `1af6147`. No production deployment.

## Coverage added

- Four-player party: two walkers, two gallery guides.
- Three successive wrong steps, each after the other walker has entered a safe first-row cell.
- Both walkers return to their own spawns; guide remains on gallery; exactly one mistake charged per offending step; arrived count resets.
- Each newly drawn route differs and has a connected first-to-last-row path.
- Final walkthrough waits for both walkers, then solves with exactly three mistakes.
- Test helper now compares mistakes against the pre-walk count, rather than treating any old mistake as a new one.
- Multiwalker approach walks through the free strip before aligning with the path, avoiding another player's body at spawn. No avatar collision bypass or state teleport is used.

## Real-game diagnostic

Uses the existing `RED_Q2183=floor --graphics --outdoor-check difficulty` scenario, extended in scratch to repeat three wrong steps, verify visible chalk refresh on each new route, then finish and verify hidden chalk from the walker viewpoint. Diagnostic changes are retained as patches, not shipped product code.

The first run was rejected because the old SDK guest sent motor=2; adapter logged `NATIVE outdated actor=1`. Updated scratch ClientView guest to motor=3. This was a harness compatibility issue, not a floor failure.

Private stand only, serialized by `/tmp/red-stand.lock`. Unity index and pipeline guide were consulted; this is a shipped game/BepInEx mod, not an editable Unity project, so the existing real Direct3D11-player harness is used rather than installing an Editor package.

## Server result

`cargo test --release --test quest creaking_floor`: **3 passed, 0 failed**, including the new three-retry/two-walker completion test. Existing wall-bypass and wrong-step-then-cross checks also pass. Compiler warnings are pre-existing.

Intermediate diagnostic corrections: the first walker must step aside inside the actual wall clearance at the finish; a coordinate 0.7m from the goal edge exceeded the character clearance, so the probe now uses 1.2m. The real-game repeat extension also now compares mistakes to its completed retry count, rather than the old single-mistake constant. No product workaround was introduced.

Broader `cargo test --release --test quest floor`: **5 passed, 0 failed**, adding all difficulty levels and the warehouse floor reachability regression.

## Tested artifact identities

- `/Users/server/repomods-220-floor-resume/Mod/bin/Release/netstandard2.1/StarlightCabaret.dll`: SHA256 `56624cd64778f9fc9b261526ff7359a7987f18ae1203879533e04ed96cf92197`
- `/tmp/red-220-shop-world`: SHA256 `699651fc154e7c94408239afd0bc3103fdd983279c2ad98ed5c448e5d775c7af`
- `/tmp/red-shop-adapter-build/red-luxon-native`: SHA256 `a3fe113ba5cef84554bbed340e2db7f05e4b2fdd1062a028db48b22978befbaf`
- `/tmp/220-floor-probe-out/ClientView.dll`: SHA256 `f4265128321c72ce23be298192fec36f7ed246b749d4ca01b917453be240eeb5`

## Final real-game result

**PASS**, Direct3D11. 18 positive assertions recorded. Three wrong steps visibly redraw the route and refresh the guide chalk; walker crosses the final 22-step route; second room run verifies walker-side chalk stays hidden and a safe tile does not reset the walker. Contact sheet `game-review.jpg` inspected: gallery chalk, dropped panel, guided walker, and unmarked floor-level view. Stand lock released.

Only server-side four-player testing proves the two-walker synchronized reset and both-required completion; this real-game run has one walker plus one guide, then swaps the game to walker with a second SDK peer. No claim of a four-client rendered game session or a 60-player stress test. Parent still owns final integrated release regression.
