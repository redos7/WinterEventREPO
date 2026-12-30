# Bind a saved wardrobe to a profile

Use `bind_wardrobe.py` **once per verified legacy guest and room**, before their new profile earns any items there. A nickname alone proves nothing. Confirm the guest’s old name and their new public `wardrobe.id` through a trusted channel outside the game. A host can check old event records and contact the guest through a previously known account. Leave shared or disputed names unmapped. There is no automatic claim on login.

1. Stop the world and disable automatic restarts. Run as the owner of the private state directory (0700) with Python 3 on Linux or macOS. Keep the existing `owner.lock`. Both modes take the server’s exclusive lock.
2. Create a private UTF-8 JSON object mapping each old name to the guest’s exact 64-hex `wardrobe.id` (SHA-256 of their 256-byte public modulus; the file lies in `BepInEx/StarlightCabaret`, before 2.35 in `BepInEx/config/StarlightCabaret`). Never request or copy a private key. This example uses a dummy ID.

   ```json
   {"Mira":"40aff2e9d2d8922e47afd4648e6967497158785fbd1da870e7110266bf944880"}
   ```

3. From `Server/tools`, preview changes using the exact room name from `worlds.json`. Check every name, ID and item in the preview. A valid but mistyped ID can point to the wrong profile. The tool cannot verify your evidence.

   ```sh
   python3 bind_wardrobe.py /srv/cabaret/private "Winter Hall" confirmed.json
   ```

4. With the same files and world still stopped, repeat with `--apply`.

   ```sh
   python3 bind_wardrobe.py /srv/cabaret/private "Winter Hall" confirmed.json --apply
   ```

The tool matches old names case-sensitively after trimming surrounding whitespace. It rejects the batch for missing legacy records, duplicate names or IDs, or an ID already represented in that room. It updates owner numbers on the seven stands, gears, tree lights, snowmen and flowers. Quest progress, claim times, outfit settings and other rooms remain intact.

The tool prints the name of a private, byte-for-byte `worlds.estate.json.*.bak` before atomically replacing `worlds.estate.json`. It leaves the main checkpoint and ledger alone. Keep the backup private. To undo before restarting, restore that backup as `worlds.estate.json` with mode 0600 while the world is stopped. After further play, restoring an old estate can overwrite new progress.

## Reconnecting after migration

Keep the existing room state and each guest’s original local profile. Update the Unity plugin, Luxon adapter and native world together. Reconnecting or changing a display name requires no further migration. Older clients can still join, but they cannot prove ownership before appearing in the roster.

The updated client signs the room and connection invitation before joining. The adapter checks the room password first and removes private join properties before publishing a player. If the same profile is already active, a responsive session keeps its place. For a silent session the adapter waits for at least 1.25 seconds of inactivity, removes the old player and queues the departure for the other clients before allowing the new player in. A separate wardrobe check restores the outfit. Different profiles can use the same display name at the same time.
