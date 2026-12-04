# physx-spike (2.19 stage 1, not part of the world binary)

The native world's physics in PhysX 4.1 — the engine Unity 6000.3 ships (4.1.2) — set up the way Unity sets it up
from REPO's own settings, beside the Rapier world the server runs now.

    cd Server/physx-spike
    CARGO_TARGET_DIR=/tmp/physx-spike/target-spike cargo build --release      # ~70 s cold (PhysX C++), 6.6 MB
    red-physx-spike cases <out> <facts.json>     # scenarios -> <out>/{rapier,physx}/<body>.csv, replay check
    red-physx-spike estate ../data/cabaret.json  # every static collider of the map; hall drop; pond slide
    red-physx-spike bench ../data/cabaret.json 60 160
    python3 score.py <out>                       # the same metrics for rapier / physx / unity (<out>/unity)

The stock column comes from the game itself: the private probe `--outdoor-check physics`
(repomods-luxon native-server/probe/PhysicsSpikeViewChecks.cs) writes `facts.json` (the game's physics settings,
the player's body, stock materials) and the same scenarios' CSVs from the game's own PhysX.

What it takes to match the game: Unity's settings (src/px.rs `Settings::unity`, step 0.019999992 s), the stock
materials, the stock grabber's and PlayerController's laws at 50 Hz (src/cases.rs), and FreezeRotation as an
infinite inertia (not PhysX lock flags).
