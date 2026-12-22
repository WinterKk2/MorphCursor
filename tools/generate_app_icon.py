"""Keep the legacy CLI for Windows builds that call the icon generator."""
import argparse
from pathlib import Path
import subprocess


def main() -> None:
    parser = argparse.ArgumentParser(description="Build the Windows ICO from MorphCursor.svg.")
    parser.add_argument("output", type=Path)
    parser.add_argument("--preview", type=Path)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    script = Path(__file__).with_name("Generate-AppIcon.ps1")
    cmd = ["powershell.exe", "-NoProfile", "-STA", "-File", str(script),
           "-OutputPath", str(args.output.resolve())]
    if args.preview:
        args.preview.parent.mkdir(parents=True, exist_ok=True)
        cmd.extend(["-PreviewPath", str(args.preview.resolve())])
    subprocess.run(cmd, check=True)


if __name__ == "__main__":
    main()
