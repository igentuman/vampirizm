#!/usr/bin/env bash
# Isolated real-engine smoke tests. No copies into the installed plugins or personal saves.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
altar_steam_path="${ALTAR_QA_STEAM_COMMON:-$HOME/.local/share/Steam/steamapps/common}"
altar_game_path="${ALTAR_QA_GAME:-$altar_steam_path/Valheim}"
altar_server_path="${ALTAR_QA_SERVER:-$altar_steam_path/Valheim dedicated server}"
altar_qa_path="$(mktemp -d -t vampirizm-altar-qa-XXXXXXXX)"
echo "Runtime check files and logs: $altar_qa_path"
command -v mono-csc >/dev/null
cd "$root"
dotnet build Vampirizm.sln -c Release -p:DeployVampirizmOnBuild=false
mkdir -p "$altar_qa_path/BepInEx/plugins" "$altar_qa_path/BepInEx/config" "$altar_qa_path/saves"
cp -a "$altar_game_path/BepInEx/core" "$altar_qa_path/BepInEx/core"
for file in valheim_server.x86_64 UnityPlayer.so libsteamwebrtc.so steamclient.so steam_appid.txt libdecor-0.so.0 libdecor-cairo.so; do
    cp "$altar_server_path/$file" "$altar_qa_path/$file"
done
for dir in valheim_server_Data doorstop_libs linux64; do
    ln -s "$altar_server_path/$dir" "$altar_qa_path/$dir"
done
cp "$altar_game_path/BepInEx/plugins/Jotunn.dll" "$altar_qa_path/BepInEx/plugins/"
cp "$root/Vampirizm/bin/Release/net462/"{Vampirizm,YamlDotNet}.dll "$altar_qa_path/BepInEx/plugins/"
refs=("-r:$root/Vampirizm/bin/Release/net462/Vampirizm.dll" "-r:$root/Vampirizm/bin/Release/net462/BepInEx.dll" "-r:$root/Vampirizm/bin/Release/net462/0Harmony.dll")
for file in assembly_valheim assembly_utils SoftReferenceableAssets assembly_guiutils UnityEngine UnityEngine.CoreModule UnityEngine.AnimationModule UnityEngine.PhysicsModule UnityEngine.AudioModule UnityEngine.ParticleSystemModule netstandard; do
    refs+=("-r:$altar_game_path/valheim_Data/Managed/$file.dll")
done
mono-csc -target:library "-out:$altar_qa_path/BepInEx/plugins/AltarQA.dll" "${refs[@]}" "$here/BloodAltarRuntimeChecks.cs"
for phase in create load gameplay; do
    # Also exercise coexistence with the user's installed same-version YAML assembly, when available.
    if [[ "$phase" == load && -f "$altar_game_path/BepInEx/plugins/YamlDotNet.dll" ]]; then
        cp "$altar_game_path/BepInEx/plugins/YamlDotNet.dll" "$altar_qa_path/BepInEx/plugins/YamlDotNet.dll"
    fi
    world=AltarQA
    [[ "$phase" != gameplay ]] || world=AltarQAGameplay
    (
        cd "$altar_qa_path"
        export DOORSTOP_ENABLED=1
        export DOORSTOP_TARGET_ASSEMBLY="$altar_qa_path/BepInEx/core/BepInEx.Preloader.dll"
        export LD_LIBRARY_PATH="$altar_qa_path/doorstop_libs:$altar_qa_path/linux64"
        export LD_PRELOAD="$altar_qa_path/doorstop_libs/libdoorstop_x64.so"
        export SteamAppId=892970
        export VAMPIRIZM_ALTAR_QA_PHASE="$phase"
        timeout --signal=INT 150s ./valheim_server.x86_64 -batchmode -nographics -name 'Vampirizm Altar QA' -port "${ALTAR_QA_PORT:-28566}" -world "$world" -password altarqa2468 -public 0 -savedir "$altar_qa_path/saves" -logFile "$altar_qa_path/unity-$phase.log" > "$altar_qa_path/stdout-$phase.log" 2>&1
    )
    cp "$altar_qa_path/BepInEx/LogOutput.log" "$altar_qa_path/bepinex-$phase.log"
    if rg -q 'Failed to install Harmony|ALTAR_QA FAIL|Rejected altar message' "$altar_qa_path/bepinex-$phase.log"; then
        cat "$altar_qa_path/bepinex-$phase.log"
        exit 1
    fi
    rg 'ALTAR_QA PASS' "$altar_qa_path/bepinex-$phase.log"
done
