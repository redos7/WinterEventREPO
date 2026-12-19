"""Clone only the game and BepInEx runtime into a fresh disposable profile on APFS."""
from pathlib import Path
import subprocess
import sys

from fixture import ROOT


def copy(src, dst):
    subprocess.run(["cp", "-cR", src, dst], check=True)


if __name__ == "__main__":
    source = Path(sys.argv[1]).resolve()
    out = ROOT / "base"
    out.mkdir()
    for name in ("REPO.exe", "REPO_Data", "D3D12", "MonoBleedingEdge", "UnityPlayer.dll",
                 "UnityCrashHandler64.exe", "winhttp.dll", "doorstop_config.ini", ".doorstop_version"):
        copy(source / name, out / name)
    (out / "BepInEx/config").mkdir(parents=True)
    (out / "BepInEx/plugins").mkdir()
    for name in ("core", "patchers"):
        copy(source / "BepInEx" / name, out / "BepInEx" / name)
    copy(source / "BepInEx/config/BepInEx.cfg", out / "BepInEx/config/BepInEx.cfg")
