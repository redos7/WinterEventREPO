#!/usr/bin/env python3
"""Move host-verified legacy estate records to wardrobe profiles, offline only."""

import argparse
import fcntl
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import stat
import sys
import time


ESTATE = "worlds.estate.json"
LIMIT = 2 * 1024 * 1024  # engine.rs, both the checkpoint and its side file
U64 = (1 << 64) - 1
HEX_ID = re.compile(r"[0-9a-fA-F]{64}")
DECORATIONS = {"tree": 240, "glass": 96, "flowers": 120}
SUITS = ("Brass", "Glass", "Water", "High Road", "Film", "Firebird", "Midnight Sentinel")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def legacy_owner(room, name):
    # Historical TreeLight::person, including Rust's unsigned wrapping multiply.
    h = 0xcbf29ce484222325
    for byte in room.encode() + b"\0" + name.strip().encode():
        h = ((h ^ byte) * 0x100000001b3) & U64
    return h ^ (h >> 29)


def profile_owner(room, wardrobe_id):
    key = b"StarlightCabaret/owner/v1\0" + room.encode() + b"\0" + bytes.fromhex(wardrobe_id)
    return int.from_bytes(hashlib.sha256(key).digest()[:8], "big")


def unique_object(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, f"duplicate JSON key {key!r}")
        result[key] = value
    return result


def invalid_number(value):
    raise ValueError(f"invalid JSON number {value!r}")


def decode(data):
    obj = json.loads(data.decode("utf-8"), object_pairs_hook=unique_object, parse_constant=invalid_number)
    require(isinstance(obj, dict), "expected a JSON object")
    return obj


def uint(value, label, limit=U64):
    require(type(value) is int and 0 <= value <= limit, f"invalid {label}")
    return value


def text_ok(value, byte_limit):
    return (isinstance(value, str) and 0 < len(value.encode()) <= byte_limit
            and not re.search(r"[\x00-\x1f\x7f-\x9f]", value))


def records(estate):
    """Index only owner fields. The same owner may have several legacy suits."""
    owners = {}

    def add(container, key, label):
        who = uint(container[key], f"{label} owner")
        owners.setdefault(who, []).append((container, key, label))

    others = estate.get("fineries", [])
    require(isinstance(others, list) and len(others) < len(SUITS), "invalid fineries")
    for label, item in zip(SUITS, [estate.get("finery")] + others):
        if item is None:
            continue
        require(isinstance(item, dict) and "who" in item, f"invalid {label} record")
        uint(item.get("at"), f"{label} timestamp")
        for flag in ("taken", "on"):
            require(isinstance(item.get(flag, False), bool), f"invalid {label} {flag}")
        add(item, "who", label)

    gears = estate.get("gears", [])
    require(isinstance(gears, list) and len(gears) <= 2048, "invalid gears")
    for index in range(len(gears)):
        add(gears, index, "gear")
    require(len(gears) == len(set(gears)), "duplicate gear owner")

    for label, capacity in DECORATIONS.items():
        items = estate.get(label, [])
        require(isinstance(items, list) and len(items) <= capacity, f"invalid {label}")
        people, spots = set(), set()
        for item in items:
            require(isinstance(item, dict) and "who" in item, f"invalid {label} record")
            add(item, "who", label)
            uint(item.get("colour"), f"{label} colour", 255)
            spot = uint(item.get("spot"), f"{label} spot", capacity - 1)
            require(spot not in spots and item["who"] not in people, f"duplicate {label} spot or owner")
            people.add(item["who"])
            spots.add(spot)
    return owners


def room_records(checkpoint, estate, room):
    for obj in (checkpoint, estate):
        require(uint(obj.get("schema"), "schema") == 1, "unsupported save schema")
    saved, rooms = checkpoint.get("rooms"), estate.get("rooms")
    require(isinstance(saved, list) and 0 < len(saved) <= 16 and isinstance(rooms, dict),
            "invalid room list")
    ticks = {}
    for entry in saved:
        require(isinstance(entry, dict) and text_ok(entry.get("room"), 80), "invalid saved room")
        name = entry["room"]
        require(name not in ticks, "duplicate saved room")
        ticks[name] = uint(entry.get("tick"), "room tick")
    require(ticks.keys() == rooms.keys(), "checkpoint and estate room lists differ")
    require(room in rooms, "unknown room (use the exact saved room name)")
    for name, data in rooms.items():
        require(isinstance(data, dict), "invalid estate room")
        # A side file ahead of its checkpoint can be dropped on restore (world.rs).
        night, valves = data.get("night", {}), data.get("valves", [None, None])
        require(isinstance(night, dict) and isinstance(valves, list) and len(valves) == 2,
                "invalid night or valve record")
        times = ("star_open", "owl_sent", "owl_reply", "owl_wind", "owl_carousel", "owl_sleigh")
        for at in [night.get("called"), *valves, *(data.get(k) for k in times)]:
            if at is not None:
                uint(at, "estate time relative to checkpoint", ticks[name])
        if data.get("mini_run") is not None:
            uint(data["mini_run"], "mini_run time", min(U64, ticks[name] + 640))
        owners = records(data)
        if name == room:
            selected = owners
    return selected


def transfer(room, owners, confirmed):
    require(confirmed, "empty binding list")
    sources, targets, plan = set(), set(), []
    for name, profile in confirmed.items():
        require(text_ok(name, 192) and name.strip() and len(name) <= 64, "invalid legacy name")
        require(isinstance(profile, str) and HEX_ID.fullmatch(profile),
                f"expected a 64-hex wardrobe.id for {name!r}")
        old = legacy_owner(room, name)
        new = profile_owner(room, profile)
        require(old not in sources, f"duplicate trimmed name or source collision for {name!r}")
        require(old in owners, f"no legacy records for {name!r} (wrong name or already bound)")
        require(new not in owners, f"destination for {name!r} already owns records in this room")
        require(new not in targets, f"duplicate profile or destination collision for {name!r}")
        sources.add(old)
        targets.add(new)
        plan.append((name, profile.lower(), new, owners[old]))

    lines = []
    for name, profile, new, fields in plan:
        lines.append(f"{name!r} -> {profile}   [{', '.join(label for _, _, label in fields)}]")
        for container, key, _ in fields:
            container[key] = new
    return lines


def checked_file(path, directory=None, flags=os.O_RDONLY):
    fd = os.open(path, flags | os.O_NOFOLLOW | os.O_NONBLOCK, dir_fd=directory)
    info = os.fstat(fd)
    if (not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or info.st_uid != os.geteuid()
            or info.st_mode & 0o022):
        os.close(fd)
        raise ValueError(f"unsafe file, ownership or permissions on {path}")
    return os.fdopen(fd, "rb")


def read(path, directory=None):
    with checked_file(path, directory) as stream:
        data = stream.read(LIMIT + 1)
    require(len(data) <= LIMIT, f"{path} exceeds 2 MiB")
    return data


def create(directory, filename, data):
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW
    fd = os.open(filename, flags, 0o600, dir_fd=directory)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
    except BaseException:
        os.unlink(filename, dir_fd=directory)
        raise


def migrate(state, room, mapping, apply=False):
    directory = os.open(Path(state), os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
    try:
        info = os.fstat(directory)
        require(info.st_uid == os.geteuid() and not info.st_mode & 0o077,
                "run as the owner of the private (0700) state directory")
        with checked_file("owner.lock", directory, os.O_RDWR) as lock:
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError:
                raise ValueError("owner.lock is held. Stop the world before continuing") from None
            main = read("worlds.json", directory)
            original = read(ESTATE, directory)
            estate = decode(original)
            owners = room_records(decode(main), estate, room)
            lines = transfer(room, owners, decode(read(mapping)))
            result = json.dumps(estate, ensure_ascii=False, allow_nan=False, separators=(",", ":")).encode()
            require(len(result) <= LIMIT, "new estate would exceed 2 MiB")
            print(f"Room {room!r} ({len(lines)} profiles)", *lines, sep="\n")
            if not apply:
                print("Dry run. No files changed. Use --apply after verifying every match.")
                return

            suffix = time.strftime("%Y%m%dT%H%M%SZ", time.gmtime()) + "-" + secrets.token_hex(6)
            backup, temp = f"{ESTATE}.{suffix}.bak", f"{ESTATE}.{suffix}.tmp"
            create(directory, backup, original)
            os.fsync(directory)
            print(f"Backup saved as {backup}", flush=True)
            create(directory, temp, result)
            try:
                require(os.path.samestat(info, os.stat(state, follow_symlinks=False))
                        and os.path.samestat(os.fstat(lock.fileno()), os.stat(
                            "owner.lock", dir_fd=directory, follow_symlinks=False))
                        and main == read("worlds.json", directory) and original == read(ESTATE, directory),
                        "state changed while locked, refusing replacement")
                os.replace(temp, ESTATE, src_dir_fd=directory, dst_dir_fd=directory)
            finally:
                try:
                    os.unlink(temp, dir_fd=directory)
                except FileNotFoundError:
                    pass
            os.fsync(directory)
            print(f"Updated {ESTATE}.")
    finally:
        os.close(directory)


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("state", metavar="STATE_DIR", type=Path, help="private world directory with owner.lock")
    parser.add_argument("room", metavar="ROOM", help="exact saved room name")
    parser.add_argument("mapping", metavar="CONFIRMED.json", type=Path, help="old names mapped to verified wardrobe IDs")
    parser.add_argument("--apply", action="store_true", help="make a backup and commit the displayed changes")
    args = parser.parse_args()
    try:
        migrate(args.state, args.room, args.mapping, args.apply)
    except (ValueError, OSError, RecursionError) as exc:
        print(f"bind_wardrobe: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
