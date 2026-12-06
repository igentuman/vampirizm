#!/usr/bin/env bash
# Builds Release, runs tests and produces release zips in publish/dist:
#   Vampirizm-<ver>-thunderstore.zip  (upload to thunderstore.io / r2modman "import local mod")
#   Vampirizm-<ver>-manual.zip        (Nexus / manual install: extract into the Valheim folder)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(dirname "$here")"
cd "$root"

version="$(grep -oP 'PluginVersion = "\K[^"]+' Vampirizm/Plugin.cs)"
manifest_version="$(python3 -c "import json;print(json.load(open('$here/manifest.json'))['version_number'])")"
if [[ "$version" != "$manifest_version" ]]; then
    echo "Version mismatch: Plugin.cs=$version manifest.json=$manifest_version" >&2
    exit 1
fi
grep -q "^## $version" "$here/CHANGELOG.md" || { echo "CHANGELOG.md has no '## $version' entry" >&2; exit 1; }

dotnet restore Vampirizm.sln --locked-mode
dotnet build Vampirizm.sln -c Release --no-restore -p:DeployVampirizmOnBuild=false
if [[ "${SKIP_TESTS:-0}" != "1" ]]; then
    dotnet run --project Vampirizm.Tests -c Release --no-build
fi

dll="Vampirizm/bin/Release/net462/Vampirizm.dll"
[[ -f "$here/icon.png" ]] || python3 "$here/generate_icon.py" "$here"

dist="$here/dist"
stage="$dist/stage"
rm -rf "$stage"
mkdir -p "$stage/ts/plugins" "$stage/manual/BepInEx/plugins/Vampirizm"

# Use the player guide as the package description shown by mod managers.
python3 - "$root/PLAYER_GUIDE.md" "$stage/ts/README.md" "$here/images" <<'PY'
import os, re, sys
text = open(sys.argv[1], encoding="utf-8").read()
text = text.split("\n## Development", 1)[0].rstrip() + "\n"
install = """## Installation

**Mod manager (recommended):** install with r2modman or Thunderstore Mod Manager. BepInExPack and Jotunn are installed automatically.

**Manual:**

1. Install [BepInExPack_Valheim](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) (tested with 5.4.23.3).
2. Install [Jotunn](https://valheim.thunderstore.io/package/ValheimModding/Jotunn/) 2.30.2 or newer.
3. Copy the included plugin files (`Vampirizm.dll`, `YamlDotNet.dll` and third-party notice) into `BepInEx/plugins/Vampirizm/`.

The server and all clients must run the same Vampirizm version; Jotunn checks this when you connect. Previously tested with Valheim 1.0.17; isolated headless blood altar checks also pass on l-1.0.20. Rendered two-client altar acceptance remains pending.
"""
text, n = re.subn(r"## Install(?:ation|ing)\n.*?(?=\n## )", install, text, count=1, flags=re.S)
if n != 1:
    sys.exit("PLAYER_GUIDE.md has no '## Installing' section")
# Mod managers can't resolve repo-relative paths: serve guide images from GitHub (push before uploading).
raw = "https://raw.githubusercontent.com/igentuman/vampirizm/main/"
used = set(re.findall(r"\]\(publish/images/([^)]+)\)", text))
missing = sorted(set(f for f in os.listdir(sys.argv[3]) if f.endswith(".png")) - used)
if missing:
    sys.exit("PLAYER_GUIDE.md does not reference: " + ", ".join(missing))
text = text.replace("](publish/images/", "](" + raw + "publish/images/")
text += "\n## Source and issues\n\nhttps://github.com/igentuman/vampirizm\n"
open(sys.argv[2], "w", encoding="utf-8").write(text)
PY

cp "$here/manifest.json" "$here/icon.png" "$here/CHANGELOG.md" "$stage/ts/"
cp "$dll" "$stage/ts/plugins/"
cp "$dll" "$stage/manual/BepInEx/plugins/Vampirizm/"
for target in "$stage/ts/plugins" "$stage/manual/BepInEx/plugins/Vampirizm"; do
    cp "$root/Vampirizm/bin/Release/net462/YamlDotNet.dll" "$target/"
    cp "$root/THIRD-PARTY-NOTICES.md" "$target/"
    cp "$root/Vampirizm/Configuration/blood_altar.defaults.yaml" "$target/"
done
cp "$stage/ts/README.md" "$here/CHANGELOG.md" "$stage/manual/BepInEx/plugins/Vampirizm/"

ts_zip="$dist/Vampirizm-$version-thunderstore.zip"
manual_zip="$dist/Vampirizm-$version-manual.zip"
rm -f "$ts_zip" "$manual_zip"
(cd "$stage/ts" && zip -qrX "$ts_zip" manifest.json icon.png README.md CHANGELOG.md plugins)
(cd "$stage/manual" && zip -qrX "$manual_zip" BepInEx)
rm -rf "$stage"

echo "Built:"
unzip -l "$ts_zip"
unzip -l "$manual_zip"
