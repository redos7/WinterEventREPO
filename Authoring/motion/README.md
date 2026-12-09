# Jump reconciliation check (2.24)

`JumpReconciliationCheck` runs the mod's own prediction (`Mod/NativeMotionPrediction.cs`, compiled in) against a stand-in
for the world that takes input as `Server/src/world.rs` does: the latest packet with a press latched on its rising edge
(legacy), or one numbered tick a step through the jitter buffer of `Server/src/commands.rs` (`--ticked`). The world steps
every 20 ms of wall time; frames, one-way delay, jitter and loss are simulated (`--rtt`, `--loss`, `--fps 0` = 30-120 ms
frames). The script is the in-game probe's: standing, walking, running and running-back jumps, three hops (one pressed
before landing) and a short sprint jump. It prints, per jump, how far the picture is from the same input with no network,
and the largest correction; with `--ticked` it fails on any correction over 1 cm.

    dotnet run -c Release -p:GameManaged=$GAME/REPO_Data/Managed -- --ticked --rtt 120 --loss 2 --fps 144
