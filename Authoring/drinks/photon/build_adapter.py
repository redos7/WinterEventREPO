"""Run once in a fresh macOS fixture with ServerHost/ beside this file.

CMake fetches the project's pinned dependencies. Use the resulting test binary
only with fixture.py, which disables IPv6 and HTTP and checks the UDP bindings.
"""
from hashlib import sha256
import json
from pathlib import Path
from subprocess import run

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "build"
SOURCE = BUILD / "_deps/luxonserver-src/Luxon/src/enet/udp_socket.cpp"
# Luxon 81458d75b65df0ace14651d61b5c922f56da3628, pinned by LuxonServer.
ORIGINAL = "803ee6bfbb89b78d1695d4f9ab0a8b53d4a53343bac0653b274c3db7f4db47ed"
BIND = b"sa.sin_addr.s_addr = htonl(INADDR_ANY);"


def main():
    if not (ROOT / "ServerHost/adapter/CMakeLists.txt").is_file():
        raise SystemExit("Put ServerHost/ beside build_adapter.py first.")
    BUILD.mkdir()  # Refuse any pre-existing tree, including a dangling symlink.
    run(["cmake", "-S", "ServerHost/adapter", "-B", "build", "-G", "Unix Makefiles",
         "-DCMAKE_BUILD_TYPE=Release", "-DCMAKE_EXPORT_COMPILE_COMMANDS=ON",
         "-DLUXON_SERVER_USE_SPDLOG=OFF", "-DLUXON_SERVER_ENABLE_SETTINGS_DATABASE=ON"],
        cwd=ROOT, check=True)

    if SOURCE.resolve(strict=True) != SOURCE or SOURCE.stat().st_nlink != 1:
        raise SystemExit("Refusing to patch a linked source file.")
    units = json.loads((BUILD / "compile_commands.json").read_text())
    sockets = {Path(u["directory"]) / u["file"] for u in units
               if Path(u["file"]).name == SOURCE.name}
    if sockets != {SOURCE}:
        raise SystemExit("Unexpected UDP source in the CMake build.")
    data = SOURCE.read_bytes()
    if sha256(data).hexdigest() != ORIGINAL or data.count(BIND) != 1:
        raise SystemExit("Unrecognized Luxon IPv4 bind. No build attempted.")
    local = data.replace(BIND, b"sa.sin_addr.s_addr = htonl(INADDR_LOOPBACK);")
    SOURCE.write_bytes(local)
    if SOURCE.read_bytes() != local or b"INADDR_ANY" in local:
        raise SystemExit("IPv4 loopback patch failed.")
    run(["cmake", "--build", "build", "--target", "red-luxon-native", "--parallel", "4"],
        cwd=ROOT, check=True)
    binary = BUILD / "red-luxon-native"
    if SOURCE.read_bytes() != local or not binary.is_file():
        raise SystemExit("Build verification failed. Discard this scratch build.")
    print(binary)


if __name__ == "__main__":
    main()
