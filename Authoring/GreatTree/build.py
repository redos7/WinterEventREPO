"""Bake the shaders of the great tree for the Windows client (D3D11) in a Unity project of their own.

    python3 Authoring/GreatTree/build.py /path/to/Unity.app/Contents/MacOS/Unity [--work DIR] [--toys: only the glass figures' shader, in a bundle of its own]"""
import argparse, hashlib, json, shutil, subprocess, tempfile
from pathlib import Path

parser = argparse.ArgumentParser(); parser.add_argument("editor", type=Path); parser.add_argument("--work", type=Path); parser.add_argument("--toys", action="store_true"); args = parser.parse_args()
src = Path(__file__).resolve().parent; out = src.parents[1] / "Mod/GreatTree"; work = Path(args.work or tempfile.mkdtemp(prefix="tree-shaders-")).resolve(); work.mkdir(parents=True, exist_ok=True)
shutil.rmtree(work / "Assets", ignore_errors=True); shutil.copytree(src / "Assets", work / "Assets"); [p.unlink() for p in (work / "Assets").glob("*.shader") if args.toys and p.name != "TreeToy.shader"]; (work / "Packages").mkdir(exist_ok=True); (work / "ProjectSettings").mkdir(exist_ok=True)
(work / "Packages/manifest.json").write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
subprocess.run([str(args.editor.resolve()), "-batchmode", "-quit", "-nographics", "-projectPath", str(work), "-buildTarget", "Win64", "-executeMethod", "BuildToys.Build" if args.toys else "BuildTree.Build", "-logFile", str(work / "build.log")], check=True)
version = (work / "build.log").read_text(errors="replace").split("Tree shaders built ")[1].splitlines()[0]; out.mkdir(parents=True, exist_ok=True); bundle = out / ("toys-d3d11" if args.toys else "great-tree-d3d11"); shutil.copyfile(work / ("BundlesToys" if args.toys else "Bundles") / bundle.name, bundle)
digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
(out / ("build-toys.json" if args.toys else "build.json")).write_text(json.dumps(dict(editor=version, target="StandaloneWindows64/D3D11", bundle=digest(bundle), sources={p.relative_to(src).as_posix(): digest(p) for p in sorted((src / "Assets").rglob("*")) if p.suffix in (".shader", ".cginc", ".cs") and (not args.toys or p.name in ("TreeToy.shader", "GreatTree.cginc", "BuildToys.cs"))}), indent=2) + "\n"); print(version, bundle.stat().st_size)
