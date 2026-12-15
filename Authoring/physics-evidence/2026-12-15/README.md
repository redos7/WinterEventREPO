# Physics audit, 15 December 2026

The reference is the original R.E.P.O. host. The [ten recorded tracks](../../../Server/tests/data/physx219-unity.csv) and their 2 mm position tolerance are unchanged. The server remains authoritative at 50 Hz.

## Findings and fixes

| Area | Finding | Change |
| --- | --- | --- |
| Throwing | A 10 cm box moving at 14 m/s cleared a 2 cm wall before collision sweeping began. | Check the host's 5 m/s threshold before the first step. Sweep predicted and displayed movement, including initial contact and sliding. |
| Grab and release | An expired hand could still share a pull and apply lift and damping. | Validate all holds before counting hands or applying forces. |
| Hinges | Turning the camera could turn an intact hinge. | Match the host's doubled pull gain and omit camera torque. Predict gravity about the pin. |
| Contact response | The client used a common material for different props and integrated excess spin. | Carry non-default material pairs in the room description. Apply the bounce threshold, ice friction, shape inertia and angular speed limit in prediction. |
| Footing | A falling crate could renew a jump. The client could also predict a jump from a held prop after a server update. | Separate floor contact from jump support. Exclude held props and those descending faster than 1 m/s, using the existing snow contact threshold. |
| Headroom | A jump with 6 cm of clearance rose 25 cm. A pushable box could be missed when standing up. | Limit the floor probe to overhead clearance, stop the remaining upward motion and check the full headroom volume. Use the short crouch capsule for riders who support it. |
| Queued movement | Combining steps during acceleration lost 4.8 mm on the first merge. Late train-relative input could be mistaken for world-relative input. | Carry the new motor velocity through the merge. Keep train-relative steps separate, compare coordinate frames and acknowledge only accepted input. |

## Verification

- [Host replay](host-parity.txt) covered 3,000 position samples. The largest deviation was 1.4509 mm on the tilted drop. Walking peaked at 0.0213 mm and the grab spring at 0.0003 mm.
- [Server tests](server-tests.txt) passed all 449 regular tests and the 14 separate diagnostics. [Throw delivery](throw-order.txt) produced the same 0.557 m horizontal displacement over five steps with reordered and missing input.
- [Offline Unity](unity-reconciliation.txt) passed 34 scenarios. In the recorded cup impact the owner frame restored both velocities exactly at the sampled precision. Position error was 1.82 cm after 40 ms. [Observer checks](observer.txt) passed at regular cadence and after delayed stops.

The offline client used the physics edits applied to `72490cd` in a separate game copy running Unity 6000.3.28f1 with BepInEx. The same 34 scenarios gave identical results with the concurrent quest edits included. That second test build omitted the missing `Mod/Quest/stationmaster.bin` resource using a temporary MSBuild override.

No live multiplayer session was used. Client prediction is approximate, especially at a cylinder rim or during contact with a moving body. The server resolves the final pose. See the [reproduction instructions](../../physics/README.md).
