"""Clone only the game and BepInEx runtime into a fresh disposable profile on APFS."""
from pathlib import Path
import subprocess
import sys


def copy(src, dst):
    subprocess.run(["cp", "-cR", src, dst], check=True)


def stage(source, out):
    out.mkdir()
    for name in ("REPO.exe", "REPO_Data", "D3D12", "MonoBleedingEdge", "UnityPlayer.dll",
                 "UnityCrashHandler64.exe", "winhttp.dll", "doorstop_config.ini"):
        copy(source / name, out / name)
    if (source / ".doorstop_version").is_file():
        copy(source / ".doorstop_version", out / ".doorstop_version")
    (out / "BepInEx/config").mkdir(parents=True)
    (out / "BepInEx/plugins").mkdir()
    for name in ("core", "patchers"):
        copy(source / "BepInEx" / name, out / "BepInEx" / name)
    copy(source / "BepInEx/config/BepInEx.cfg", out / "BepInEx/config/BepInEx.cfg")


if __name__ == "__main__":
    from fixture import ROOT
    stage(Path(sys.argv[1]).resolve(), ROOT / "base")
