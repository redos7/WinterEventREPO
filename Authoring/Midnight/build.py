"""Bake two Built-in Pipeline shaders for the Windows client in an isolated Unity project."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser()
parser.add_argument("editor", type=Path)
args = parser.parse_args()
src = Path(__file__).resolve().parent
out = src.parents[1] / "Mod/Midnight"
work = Path(tempfile.mkdtemp(prefix="chimes-shaders-"))
shutil.copytree(src/"Assets", work/"Assets")
(work/"Packages").mkdir()
(work/"Packages/manifest.json").write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
(work/"ProjectSettings").mkdir()
print(work, flush=True)
subprocess.run([str(args.editor.resolve()), "-batchmode", "-quit", "-nographics", "-projectPath", str(work),
                "-buildTarget", "Win64", "-executeMethod", "BuildChimes.Build", "-logFile", str(work/"build.log")], check=True)
version = (work/"build.log").read_text().split("Chimes built ")[1].splitlines()[0]
out.mkdir(parents=True, exist_ok=True)
bundle = out/"midnight-d3d11"
shutil.copyfile(work/"Bundles/midnight-d3d11", bundle)
def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()
record = dict(editor=version, target="Windows/D3D11", bundle=digest(bundle),
              sources={p.relative_to(src).as_posix():digest(p) for p in sorted((src/"Assets").rglob("*")) if p.is_file()})
(out/"build.json").write_text(json.dumps(record, indent=2)+"\n")
print(version, bundle.stat().st_size)
