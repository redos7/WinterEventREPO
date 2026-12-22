# Movement check

`Audit` compiles the mod's own movement files (`Mod/NativeMotionPrediction.cs`, `Mod/NativeGuestMotion.cs`) and runs them
against the real server (`Server/examples/audit_bridge.rs`: the room, PhysX, the input queue) over a simulated link.
The client's casts meet the estate's own boxes and meshes (`Estate.cs` reads `Server/data/cabaret.json`). It replaces
`Authoring/motion/JumpReconciliationCheck`, whose stand-in server had fallen behind.

    cd Server && cargo build --release --example audit_bridge && cd ..
    GameManaged=$GAME/REPO_Data/Managed dotnet build -c Release Authoring/motion-audit -o /tmp/motion-audit
    dotnet /tmp/motion-audit/Audit.dll Server/target/release/examples/audit_bridge Server/data/cabaret.json --course ramp-down --rtt 80 --loss 1

What to run: `--course <name>` (an unknown name lists them; `flat` is 30 s of every kind of walking on bare ground),
`--wander <seed>` (30 s of random input somewhere on the estate) or `--edge <heading>` (into the estate's edge, `--walk`).
Link and frames: `--rtt --loss --jitter --fps --hitch --seed`. `--csv file` writes every frame. `--limit cm` fails on a
larger own correction or on a picture past the edge; `--observer-limit cm` on a larger mean height error of another player.

One line a run: the own picture's correction (what is still being smoothed away, cm); then how far another player's drawn
feet are from where the server has them, how often they show the jump pose while standing and while off the ground, and
the same for the rule used up to 2.34.33. To compare two predictions, build twice, once with `-p:Prediction=<other file>`.

`all.sh <Audit.dll> <audit_bridge>` runs the short set that must pass before a change to either file ships.

Not covered: the express, the library's gravity, seats, props and other players' bodies (`Stubs.cs` leaves them out).
`Server/examples/audit_seats.rs` and `audit_sprint.rs` look at seats and at vertical speeds over the whole estate;
`feel_trace.rs` writes the table that is laid beside a recording of the stock game.
