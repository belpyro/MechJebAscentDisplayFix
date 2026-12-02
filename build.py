#!/usr/bin/env python3
"""Build the MechJeb PSG display patch against the installed KSP and Harmony."""
import argparse
from pathlib import Path
import subprocess
import sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--ksp-root", type=Path, required=True)
root = parser.parse_args().ksp_root
project = Path(__file__).resolve().parent
managed = root / "KSP_x64_Data/Managed"
output = project / "dist/GameData/MechJebAscentDisplayFix/Plugins/MechJebAscentDisplayFix.dll"
output.parent.mkdir(parents=True, exist_ok=True)

references = [
    managed / "Assembly-CSharp.dll",
    managed / "UnityEngine.CoreModule.dll",
    root / "GameData/000_Harmony/0Harmony.dll",
]
subprocess.run(
    ["mcs", "-sdk:4.8", "-langversion:7.2", "-warnaserror", "-optimize+", "-target:library",
     f"-out:{output}", *(f"-r:{path}" for path in references), *sorted((project / "src").glob("*.cs"))],
    check=True,
)
print(output)

subprocess.run([sys.executable, project / "scripts/package.py"], check=True)
