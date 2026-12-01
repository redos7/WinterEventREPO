# Native Event Server

From 2.4.0 the normal mod connects to the native Rust + Luxon Event Server on repo.redos7.uk:27000. Use Join Event Server and choose an open room. No separate preview package, JustLateJoin, Haulnet or MorePlayers is required. The server is not a Photon player and humans never become host. All participants need the current mod version.

The server controls movement/capsule collision, chairs, Cabaret mechanisms, train, progression and room admission. Unity runs only in the game client. Rooms and players are managed by the owner's LAN-only panel. Existing campaign/offline F5 visits remain separate; the native Cabaret server does not implement the base campaign, enemies, ragdoll or general grabbing.

Real gameplay and microphone/rendering checks remain manual; automated SDK and null-graphics client probes are not a complete gameplay certification.
