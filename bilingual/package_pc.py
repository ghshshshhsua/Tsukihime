"""Bundle the bilingual manifest with a matching Windows Mono runtime."""
import argparse
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED


def build(assembly, output):
    root = Path(__file__).resolve().parent
    runtime = "Runtime/Tsukihime_Data/Managed/Assembly-CSharp.dll"
    if assembly.name != "Assembly-CSharp.dll" or b"LoadParallelScript" not in assembly.read_bytes():
        raise ValueError("Use the bilingual Windows player Assembly-CSharp.dll")
    with ZipFile(output, "x", compression=ZIP_DEFLATED) as archive:
        for name in ("Mods/Bilingual/mod.json", "双语对照说明.txt"):
            archive.write(root / name, name)
        archive.write(assembly, runtime)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assembly", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    build(args.assembly, args.output)
