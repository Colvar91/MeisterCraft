"""Build the MeisterCraft package and the Dalamud repository index."""
import json
import subprocess
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src/MeisterCraft"
RAW = "https://raw.githubusercontent.com/Colvar91/MeisterCraft/main"


def main():
    subprocess.run(["dotnet", "build", "MeisterCraft.csproj", "-c", "Release"], cwd=PROJECT, check=True)
    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    package = PROJECT / "bin/Release/MeisterCraft/latest.zip"
    with zipfile.ZipFile(package) as source, zipfile.ZipFile(
        dist / "latest.zip", "w", zipfile.ZIP_DEFLATED
    ) as dest:
        manifest = json.loads(source.read("MeisterCraft.json").decode("utf-8-sig"))
        for name in ("MeisterCraft.dll", "MeisterCraft.Solver.dll",
                     "MeisterCraft.deps.json", "MeisterCraft.json"):
            dest.writestr(name, source.read(name))
        dest.write(PROJECT / "images/icon.png", "images/icon.png")
        for name in ("LICENSE-APACHE-2.0.txt", "NOTICE"):
            dest.write(ROOT / name, name)

    url = f"{RAW}/dist/latest.zip"
    entry = {
        **manifest,
        "IconUrl": f"{RAW}/src/MeisterCraft/images/icon.png",
        "DownloadLinkInstall": url,
        "DownloadLinkUpdate": url,
        "DownloadLinkTesting": url,
        "LastUpdate": int(time.time()),
        "DownloadCount": 0,
        "IsHide": False,
        "IsTestingExclusive": False,
    }
    (ROOT / "repo.json").write_text(
        json.dumps([entry], ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )


if __name__ == "__main__":
    main()
