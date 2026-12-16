# Third-party software used by a Starlight Cabaret server

See [../THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) for every third-party component the server bundles, fetches
while building, or uses at run time, with the licence verified from each component's own files.

`ServerHost/adapter/CMakeLists.txt` fetches Luxon Server (BSD-3-Clause) at a pinned commit; Luxon Server's build fetches
the rest. The two files in `ServerHost/adapter/patches/` change Luxon / Luxon Server and are published under those
projects' BSD-3-Clause terms. If you ship binaries, ship those notices with them.

Not needed to host, and not to be redistributed: the Photon SDK DLLs that RED's test probes reference from the game's
own install, and any file of the game itself. A server never needs the game.

The server's own code (`Server/`, `ServerHost/`) is under the repository's MIT licence ([../LICENSE](../LICENSE)).
