"""Bake the shaders of the guiding star and the call's bell for the Windows client (D3D11) in a Unity project of their own.

    python3 Authoring/GuideStar/build.py /path/to/Unity.app/Contents/MacOS/Unity [--work DIR]"""
import argparse, hashlib, json, shutil, subprocess, tempfile
from pathlib import Path

parser = argparse.ArgumentParser(); parser.add_argument("editor", type=Path); parser.add_argument("--work", type=Path); args = parser.parse_args()
src = Path(__file__).resolve().parent; out = src.parents[1] / "Mod/GuideStar"; work = Path(args.work or tempfile.mkdtemp(prefix="guide-shaders-")).resolve(); work.mkdir(parents=True, exist_ok=True)
shutil.rmtree(work / "Assets", ignore_errors=True); shutil.copytree(src / "Assets", work / "Assets"); (work / "Packages").mkdir(exist_ok=True); (work / "ProjectSettings").mkdir(exist_ok=True)
(work / "Packages/manifest.json").write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
subprocess.run([str(args.editor.resolve()), "-batchmode", "-quit", "-nographics", "-projectPath", str(work), "-buildTarget", "Win64", "-executeMethod", "BuildGuide.Build", "-logFile", str(work / "build.log")], check=True)
version = (work / "build.log").read_text(errors="replace").split("Guide shaders built ")[1].splitlines()[0]; out.mkdir(parents=True, exist_ok=True); bundle = out / "guide-d3d11"; shutil.copyfile(work / "Bundles/guide-d3d11", bundle)
digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
(out / "build.json").write_text(json.dumps(dict(editor=version, target="StandaloneWindows64/D3D11", bundle=digest(bundle), sources={p.relative_to(src).as_posix(): digest(p) for p in sorted((src / "Assets").rglob("*")) if p.suffix in (".shader", ".cginc", ".cs")}), indent=2) + "\n"); print(version, bundle.stat().st_size)
