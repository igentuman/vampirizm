# Blood altar runtime checks

Run `./Vampirizm.Tests/Runtime/run-blood-altar.sh` from the repository. Requires
installed Valheim and Valheim Dedicated Server, BepInEx 5, Jotunn, the .NET SDK,
`mono-csc`, `timeout`, and `rg`. Override `ALTAR_QA_GAME`, `ALTAR_QA_SERVER`,
`ALTAR_QA_STEAM_COMMON` or `ALTAR_QA_PORT` when needed.

The script builds with automatic deployment disabled. It creates a temporary game
root, copies the executable/runtime plugins, links the read-only game data, and
uses temporary configuration, worlds, logs and generated QA character data.
The installed plugin/configuration directories and existing worlds are not changed.
The generated directory is printed and retained for inspection. Servers are private
and each process exits after its checks (150-second timeout).

Three real-engine passes verify:

- Registration, removal of inherited station/trigger behaviour, retained collision
  and placement sole, installed sound prefabs and default YAML parsing.
- Transfer of five destruction records (partial gold, paid offering, active ritual,
  pending reward, pending inventory operation), world save and subsequent reload.
- Actual item-on-hover trophy/partial/excess-gold handling, helper-payment rejection,
  early/helper/recipient donor kills, numeric reward delivery and acknowledgement,
  cancellation with metadata-preserving item refunds, a full inventory with a
  partially inserted refund and subsequent recovery, character-record persistence,
  poison resistance composed with a status effect and its removal, outgoing typed
  damage composed with normal multiplayer difficulty without repeated scaling,
  timed-parry, jump-height and run-speed hooks.
- Native Forsaken Power gesture sampling without gameplay events, phase timing,
  suspended pose consistency, restoration, and unchanged root, scale and cooldown.

The gameplay pass instantiates local QA players on the headless server. It does
**not** replace two-client testing of remote ownership transfers, disconnect/reconnect,
configuration authentication, latency/reordering, ward permissions or visual/audio
quality and levitation on rendered character rigs. It also does not establish atomic
behaviour across independent character/world rollbacks. See the [altar in-game checks](../../art/blood-altar/README.md#in-game-checks).

## Halloween serpent runtime checks

Run `./Vampirizm.Tests/Runtime/run-serpent.sh` with the same prerequisites. Optional
overrides use the `SERPENT_QA_GAME`, `SERPENT_QA_SERVER`, `SERPENT_QA_STEAM_COMMON`
and `SERPENT_QA_PORT` variables. The script builds without deployment and uses a
temporary server, configuration and world; it never writes personal saves or installed plugins.

The create/load/healthy/dead passes check registration without modifying vanilla attacks, swimming
eligibility, first-alert growth, doubled HP with retained wounds, repeated alerts and
level changes, three skinned renderers, independently varied head poses, attached jaws,
mouth hurtboxes and connected neck bases in the native swim/roar/bite clips, independent cooldowns and rejection of early
attacks, native mouth hit detection, Fader particles without AOE damage, frozen/poisoned
statuses lasting ten seconds with ten 7 HP ticks each, resistance/immunity, independent
overlapping effects and refresh without stacking, stream spawning, and
healthy/wounded King restoration from real world saves. They also check the persistent
`spawned_serpent_king` world flag, rejection of competing transformation claims,
ordinary serpents retaining their regular HUD and skipping the boss intro, native boss
classification, daylight/event/distance despawn protection, exact 5 HP/s regeneration
without native healing stacking, health caps and no revival, and native death followed
by another world reload without another transformation. An OBJ snapshot of the
sampled roar pose is retained in the temporary BepInEx directory for geometry inspection.

These headless checks do not verify rendered materials, sound playback, appearance at
the waterline, the rendered bossbar layout, or two-client ownership transfers and latency. Check those in game.
