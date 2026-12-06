#!/usr/bin/env bash
# Isolated real-engine serpent checks. Never writes installed plugins or personal saves.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
serpent_steam_path="${SERPENT_QA_STEAM_COMMON:-$HOME/.local/share/Steam/steamapps/common}"
serpent_game_path="${SERPENT_QA_GAME:-$serpent_steam_path/Valheim}"
serpent_server_path="${SERPENT_QA_SERVER:-$serpent_steam_path/Valheim dedicated server}"
serpent_qa_path="$(mktemp -d -t vampirizm-serpent-qa-XXXXXXXX)"
echo "Runtime check files and logs: $serpent_qa_path"
command -v mono-csc >/dev/null
cd "$root"
dotnet build Vampirizm.sln -c Release -p:DeployVampirizmOnBuild=false
mkdir -p "$serpent_qa_path/BepInEx/plugins" "$serpent_qa_path/BepInEx/config" "$serpent_qa_path/saves"
cp -a "$serpent_game_path/BepInEx/core" "$serpent_qa_path/BepInEx/core"
for file in valheim_server.x86_64 UnityPlayer.so libsteamwebrtc.so steamclient.so steam_appid.txt libdecor-0.so.0 libdecor-cairo.so; do
    cp "$serpent_server_path/$file" "$serpent_qa_path/$file"
done
for dir in valheim_server_Data doorstop_libs linux64; do
    ln -s "$serpent_server_path/$dir" "$serpent_qa_path/$dir"
done
cp "$serpent_game_path/BepInEx/plugins/Jotunn.dll" "$serpent_qa_path/BepInEx/plugins/"
cp "$root/Vampirizm/bin/Release/net462/"{Vampirizm,YamlDotNet}.dll "$serpent_qa_path/BepInEx/plugins/"
refs=("-r:$serpent_game_path/BepInEx/plugins/Jotunn.dll" "-r:$root/Vampirizm/bin/Release/net462/Vampirizm.dll" "-r:$root/Vampirizm/bin/Release/net462/BepInEx.dll" "-r:$root/Vampirizm/bin/Release/net462/0Harmony.dll")
for file in assembly_valheim assembly_utils SoftReferenceableAssets assembly_guiutils UnityEngine UnityEngine.CoreModule UnityEngine.AnimationModule UnityEngine.PhysicsModule UnityEngine.AudioModule UnityEngine.ParticleSystemModule netstandard; do
    refs+=("-r:$serpent_game_path/valheim_Data/Managed/$file.dll")
done
mono-csc -debug -target:library "-out:$serpent_qa_path/BepInEx/plugins/SerpentQA.dll" "${refs[@]}" "$here/SerpentRuntimeChecks.cs"
for phase in create load healthy dead; do
    world=SerpentQA
    status=0
    (
        cd "$serpent_qa_path"
        export DOORSTOP_ENABLED=1
        export DOORSTOP_TARGET_ASSEMBLY="$serpent_qa_path/BepInEx/core/BepInEx.Preloader.dll"
        export LD_LIBRARY_PATH="$serpent_qa_path/doorstop_libs:$serpent_qa_path/linux64"
        export LD_PRELOAD="$serpent_qa_path/doorstop_libs/libdoorstop_x64.so"
        export SteamAppId=892970
        export VAMPIRIZM_SERPENT_QA_PHASE="$phase"
        timeout --signal=INT 150s ./valheim_server.x86_64 -batchmode -nographics -name 'Vampirizm Serpent QA' -port "${SERPENT_QA_PORT:-28576}" -world "$world" -password serpentqa2468 -public 0 -savedir "$serpent_qa_path/saves" -logFile "$serpent_qa_path/unity-$phase.log" > "$serpent_qa_path/stdout-$phase.log" 2>&1
    ) || status=$?
    cp "$serpent_qa_path/BepInEx/LogOutput.log" "$serpent_qa_path/bepinex-$phase.log"
    if [[ "$status" != 0 ]] || rg -q 'Failed to install Harmony|SERPENT_QA FAIL|Halloween serpent could not be registered' "$serpent_qa_path/bepinex-$phase.log"; then
        cat "$serpent_qa_path/bepinex-$phase.log"
        exit 1
    fi
    rg 'SERPENT_QA PASS' "$serpent_qa_path/bepinex-$phase.log"
done
