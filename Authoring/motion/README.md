# Jump reconciliation check (2.24)

`JumpReconciliationCheck` runs the mod's own prediction (`Mod/NativeMotionPrediction.cs`, compiled in) against a stand-in
for the world that takes input as `Server/src/world.rs` does: the latest packet with a press latched on its rising edge
(legacy), or one numbered tick a step through the jitter buffer of `Server/src/commands.rs` (`--ticked`). The world steps
every 20 ms of wall time; frames, one-way delay, jitter and loss are simulated (`--rtt`, `--loss`, `--fps 0` = 30-120 ms
frames). The script is the in-game probe's: standing, walking, running and running-back jumps, three hops (one pressed
before landing) and a short sprint jump. It prints, per jump, how far the picture is from the same input with no network,
and the largest correction; with `--ticked` it fails on any correction over 1 cm.

    dotnet run -c Release -p:GameManaged=$GAME/REPO_Data/Managed -- --ticked --rtt 120 --loss 2 --fps 144

`--deck` (2.25): the floor is the express's carriage, going (from rest to 4.6 m/s, a curve of 0.35 rad/s, braking to a
stop); client and world foresee and step in its frame (`NativeMotionPrediction` deck mode, `Server/src/motion.rs`).
`--deck-off`: the client without the deck frame, as before 2.25 (fails). `--no-curve` drops the curve. In a curve the
"picture-vs-local" figure includes the script's fixed world key direction meeting a turned carriage a round trip later;
the correction figure is the one that counts (mean ≤0.6 cm at 0-120 ms, 2 % loss, 30-144 fps).

`--fence` (2.25 motion): a fence like the express yard's (0.13 m thick, top `--fence-top`, 1.14) 0.3 m to the right of the way;
the run back goes slantwise into it, slides along it and jumps over it, as the stand's run did (crawl-b, 120 ms: 47.6 cm).
The world's stand-in slides a few mm further off it (`--fence-world-r`, 0.195 against the client's 0.19), as PhysX and the
client's sweep differ; footing is the stock ball. Fails on a vertical correction over 1.2 cm. Before the "no footing on the
way up" rule, 23 of 108 cases (tops 1.00-1.32 × 0/60/120 ms × 144/60/50 fps) failed (worst 14.4 cm; picture up to 83 cm off);
after, none (worst 0.9 cm).
