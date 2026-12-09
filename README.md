# Vampirizm

A vampirism mod for Valheim. Become a vampire, give up food, live on blood, hide from the sun, and level up the **Vampirism** skill to unlock a dash, Blood Rage, invisibility and a bat form. Make **Blood Altar sacrifices** to boost your character's stats permanently.

New to the mod? Read the simple **[Player Guide](PLAYER_GUIDE.md)**.

## Features

- **Vampire state and skill.** A new `Vampirism` skill (0–100) that grows by drinking blood. It is saved with the character and synced to other players.
- **Vampire appearance.** Red eyes and small ivory fangs on both vanilla character models, visible to other players. Curing restores the normal appearance.
- **Blood instead of food.** Vampires cannot eat food. Maximum health, stamina and regeneration come from stored blood. Meads still work. Blood drains slowly over time.
- **Passive eitr.** Vampirism grants 50 eitr at level 50 and reaches 125 eitr and 11 eitr/s at level 100.
- **Blood HUD.** A vertical blood bar with a blood drop icon sits right of the health bar and forsaken power and matches the health bar size. It pulses when blood is low.
- **Drinking from items.** Raw meat and blood items can be drunk from the inventory or hotbar.
- **Bite.** Drink blood directly from living creatures with a bare-handed bite. Works in multiplayer.
- **Vampire fists.** Bare-handed damage grows with the skill: ×1 at level 0 up to ×5 at level 100.
- **Weaknesses.**
  - Sunlight burns you during the day when you are not under a roof. Rain halves it, thunderstorms stop it; it never burns in the Swamp or Mistlands and burns twice as hard in the Ashlands.
  - The cold can't hurt you: no Cold or Freezing status effect.
  - Silver weapons and spirit damage deal ×2 damage to vampires.
  - Carrying silver burns: 5 damage per second for each inventory stack of silver.
- **Day sleep.** Vampires can sleep in their bed during the day and wake up at dusk.
- **Slime protection.** Smear yourself with Ooze or Guck to resist the sun for a while. Water and rain wash it off.
- **Conversion.**
  - Bite a willing player to turn them.
  - Use the craftable **Vampire Rune** on a clear night under open sky.
- **Abilities**, unlocked by skill level:
  - **Dash** (level 10): a short, fast burst of movement.
  - **Blood Rage** (level 20, configurable): timed physical skill buffs, a four-hit claw combo, lunging secondary, cosmetic wings and a red glint.
  - **Invisibility** (level 25): mobs and bosses ignore you and other players can't see you.
  - **Bat form** (level 50): fly as a bat and bite from the air.
- **Orb of Vampire.** A craftable one-handed orb that summons blood bats: a swarm that bites the creature you aim at and brings back blood, or a circle of bats that guards you and takes creature hits. Costs eitr, uses Blood magic.
- **Blood Altar sacrifices.** Offer trophies, pay gold and sacrifice a nearby feeding donor to earn permanent character stat bonuses. Progress stays with your character across deaths and worlds; server settings control recipes, prices and rewards.
- **Bats are friendly.** Cave bats never attack vampires, even when hit. Vampires can still kill them.
- **Creatures ignore experienced vampires.** At Vampirism 50, regular skeletons, Ghosts and Blobs stop targeting you. At 55, regular Draugr and Rancid Remains do the same, followed by Draugr Elites and Oozers at 65 and Wraiths at 75. If you damage one of these creatures, it can target you for 60 seconds after your last hit.
- **Halloween serpent.** Once per world, the first alerted sea serpent becomes the **Serpent King**. The saved `spawned_serpent_king` world flag prevents any further transformations, including after reloads or the King's death. The King uses the native bossbar, regenerates **5 HP per second**, and never despawns from daylight, event expiry or player distance; it persists until killed. On its first alert, it rises and roars, grows to twice its normal size and gains twice its normal HP (preserving its health percentage). Two skinned necks and heads branch from its body and mirror the main head's animation and direction. The normal bite keeps its vanilla damage; the left head uses Fader's flamebreath particles to poison targets and the right adds Moder's frost breath to freeze them, each with an independent 60-second cooldown. Each breath applies its status for 10 seconds and deals 7 HP per second (70 HP total before resistance and difficulty modifiers), with no initial boss damage. Frost retains the native freezing slow. Repeated hits refresh the matching status; poison and frost can coexist. Both breaths use the serpent's rise-and-roar animation before firing. Transformation and cooldowns survive world reloads. Custom scream audio replaces alert and taunt roars, with a separate death sound; both WAV files are embedded in the mod DLL.
- **Rebindable controls** on Valheim's Controls tab, plus optional gamepad buttons.
- **English and Russian** localization.
- **Server-synced settings.** Gameplay settings come from the server (via Jotunn), so every player uses the same rules.

## Installation

1. Install [BepInEx 5](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) (tested with 5.4.23.3).
2. Install [Jotunn 2.30.2](https://github.com/Valheim-Modding/Jotunn/releases/tag/v2.30.2).
3. Copy `Vampirizm.dll`, `YamlDotNet.dll` and `THIRD-PARTY-NOTICES.md` into `BepInEx/plugins/Vampirizm/`.

The server and all clients must run the same Vampirizm version, and Jotunn checks this when you connect. The mod was previously tested with Valheim 1.0.17; isolated headless blood altar checks also pass on l-1.0.20. Rendered two-client altar acceptance remains pending.

## How to play

### Becoming a vampire

You can be turned in one of two ways:

- **Vampire Rune.** Craft it at a **Workbench** from `Leech trophy ×1 + Stone ×1 + Ruby ×2`. Use it from the inventory or hotbar **at night, in clear weather (no rain, storm, snow, mist, fog or ash), under open sky** (not under a roof or in a dungeon). If any of these conditions isn't met, you'll see the reason and the rune is not spent. When it works, a blood vortex gathers around you under a growing red glow, then red lightning strikes: a column of blood, a shockwave and a camera shake. Nearby players see it too.
- **Bite from another vampire.** A vampire can turn you by biting, unless the server has disabled it or you turned off `Accept conversion by bite` in your local config.

After you turn, your food is cleared and you start with 25% of your blood capacity. A brief first-night tip explains how to bite and where to shelter.

### Living on blood

- **No food.** Food is refused and not used up; its tooltip says vampires cannot consume it. Meads still work (server setting `Allow meads`). Bait and other non-food items still work.
- **Blood items in the food bar.** Drinking a blood item (raw meat, blood bags) puts it in the vanilla food list with a 20-minute timer (`Blood item food time`) that burns twice as fast (`Food burn multiplier`). Up to three different blood items fit, and the same one can be drunk again only once its icon starts blinking. That entry adds no food stats; the blood itself does.
- **Blood capacity** is `100 + 2 × skill level`.
- **More blood means more health and stamina:**
  - max HP = base HP + 0.8 × blood
  - max stamina = base stamina + 0.5 × blood
  - Every 10 seconds you regenerate 0.04 × blood HP.
  - Drinking does not heal you instantly.
- **Eitr.** The skill gives eitr starting at level 50.
  - max eitr = 50 + 1.5 × (whole skill level − 50), so 125 at level 100
  - regen = 1 + 1 per 5 levels above 50 eitr/s, so 11/s at level 100. It does not depend on stored blood.
  - This rate replaces vanilla's base eitr regen. Magic armor regen bonuses and status effects still multiply it, and it pauses for 1 s after you use eitr, as in vanilla.
- **Drain.** You lose 3 blood per minute while playing. At zero blood you keep only your base HP and stamina.
- **Drinking items.** Use raw meat or blood items from the inventory or hotbar. The tooltip shows how much blood each item gives.
  - With a full bar, nothing is consumed.
  - Blood beyond your capacity is lost.
  - Items give up to 2 XP per unit of blood absorbed. You get the full rate when at least half the portion fits. Small top-ups earn less XP per unit.
  - You can still put raw meat on a cooking station normally.

| Item | Blood | Item | Blood |
|---|---|---|---|
| Neck tail | 6 | Lox meat | 20 |
| Raw meat (boar) | 10 | Serpent meat | 20 |
| Deer meat | 10 | Asksvin meat | 22 |
| Chicken meat | 10 | Volture meat | 22 |
| Hare meat | 12 | Bloodbag | 25 |
| Wolf meat | 15 | Giant blood sack | 35 |
| Bjorn meat | 18 | Bloody stew | 35 |

**Bloody stew** is crafted at the food preparation table (`piece_preptable`). One recipe requires **Deer meat ×1 + Raw meat (boar/pork) ×1 + Bjorn meat ×1 + Bloodbag ×1** and produces one stew (`VampirizmBloodyStew`). Only vampires can consume it. It restores **35 blood** immediately and occupies a food slot for **25 minutes** at the normal world food rate. The vampire food burn multiplier and generic blood-item duration do not shorten its timer. Like other food, it can be eaten again after half its duration; a full blood bar does not consume it. Its blood value is fixed and works with existing server configs.

Other cooked dishes, fish and vanilla blood pudding give no blood. The mod adds five more vampire-only foods. Each occupies a 20-minute food slot unaffected by the vampire food burn multiplier, and raises the listed skills by **+15** while its food slot lasts (shown in the skills dialog; bonuses from different foods stack). Seeker blood jelly and serpent blood aspic also add max eitr and **+20%** eitr regen each (stacking to +40%). Below the eitr unlock level this food eitr refills at the base regen rate:

| Food | Station | Blood | Skill bonus | Eitr | Recipe |
|---|---|---:|---|---|---|
| Crimson jerky | Food preparation table | 20 | Run | — | Deer meat ×2 + Bloodbag ×1 |
| Hunter's tartare | Food preparation table | 30 | Swords, Knives, Spears, Bows | — | Wolf meat ×1 + Bloodbag ×1 + Onion ×1 |
| Black blood pudding | Cauldron | 35 | Blocking (parry) | — | Giant blood sack ×1 + Barley flour ×2 + Cloudberry ×2 |
| Seeker blood jelly | Cauldron | 45 | Blood magic, Jump | +20, regen +20% | Giant blood sack ×1 + Raw seeker meat ×2 + Royal jelly ×2 |
| Serpent blood aspic | Cauldron | 40 | Swim | +25, regen +20% | Serpent meat ×2 + Giant blood sack ×1 |

Each vampire food has its own world model: a matching vanilla dish with a custom blood-themed texture (generated from the vanilla texture by `art/food/generate_food_textures.py` and embedded in the DLL), so drops are recognizable on the ground.

**Placing food in the world.** Bloody stew and the five vampire foods can be placed like vanilla feasts: equip the vanilla **Serving Tray** and pick the dish from its **Food** tab (it consumes one item from the inventory). A placed dish is eaten in the world with **Use** — only a vampire can eat it, and it grants the same blood as drinking it from the inventory. Removing it with the Serving Tray returns the item.

**Bloody Wine** (`VampirizmBloodyWine`) is crafted directly at the mead cauldron (`piece_MeadCauldron`, level 1): **Sap ×1 + GiantBloodSack ×1 + ProustitePowder ×1 → one wine**. Use it from the inventory or hotbar like a mead; it occupies no food slot and uses a shared 128×128 wineglass icon for the item and status effect. For **15 minutes**, it grants **+20 Run**, **+15 Blood magic**, **+100 maximum eitr**, and restores **1 HP and 1 eitr per second**, plus **1 blood per second for vampires**. These are flat regeneration additions, capped by the respective resource capacities; blood regeneration grants no feeding XP and normal passive blood drain still applies. Ordinary characters can drink it too. Vampires can drink it even when generic meads are disabled. The normal mead check prevents another drink while the effect is active. It reuses a vanilla mead drop model.

### Biting

To bite, have nothing in your hands (no weapon, shield or torch). Look toward a creature within 1 m of your body and **press the secondary attack** once. Reach is measured between the bodies, so large creatures remain biteable. The closest eligible target inside a forward 45° cone (±22.5° from your look direction) is selected, even if you are hovering over a farther creature. The whole bite then plays out by itself and always takes 2 seconds.

- **How it works.**
  - You move toward the victim with a smooth 0.18-second mini dash that stops short of its body and respects obstacles. Then you hold still and face the victim, raising both hands to your face (the `cry` emote, stretched over the whole bite).
  - At the end of every second the victim takes 6 base damage, multiplied by Vampirism (×1–5) and Blood magic (×1–2). Armor does not reduce it, and you gain 1.5 blood per point of damage actually dealt. Nothing is dealt at the moment you bite; the last hit lands when the bite ends.
  - Only boars, necks and hares are lifted up to your mouth while you drink. Other donors keep their normal height. Immobilization still follows the no-hold donor list, and bat bites never lift victims.
  - Small blood splats spray from the victim and a leech bite sound plays while you drink. Other players see and hear it too.
- **When it stops.** The bite ends after 2 seconds. If your blood bar fills earlier, draining stops but the bite still plays out. It ends early only when:
  - you are staggered or take a big hit
  - the target moves out of range or out of sight
  - either of you dies
  - You then have to wait 4 seconds before biting again.
- **Who you can bite.**
  - Boars, deer, necks, hares, chickens/hens, wolves, bjorns (bears), lox and goblins (Fulings) are donors.
  - Undead, greydwarves, blobs, surtlings, seekers, bosses and tamed creatures are never donors.
  - Goblin Brutes and bjorns give blood but are too big to hold.
- **Experience.** Bites give 4 XP per unit of blood that actually entered your bar. A creature stops giving XP once you have drunk more blood from it than its max HP.
- **Players.** Biting a player never gives blood. Instead, it can convert them (see above).

### Weaknesses

- **Sun.**
  - **When it burns:** during the day, outside, not under a roof and not in a dungeon. Clouds and fog don't protect you. The sun stays harmless for the first 2 minutes after sunrise and the last 2 minutes before sunset.
  - **Weather and biome:** rain halves the damage, a thunderstorm stops it. No burning at all in the Swamp and Mistlands; the Ashlands burn ×2. Weather and biome multiply (Ashlands rain = ×1).
  - **Timing:** you get a warning first, then after 3 seconds you take damage every 2 seconds.
  - **Damage:** 1 + 2% of max HP per tick. Armor, blocking and dodging don't help.
- **Slime.** Use **Ooze** or **Guck** from the inventory for sun protection. By default, Ooze lasts 600 s and Guck lasts 300 s. You can apply either again once the current effect ends.
  - Using it again refreshes the timer; it does not stack.
  - Getting wet (rain, swimming) removes it at once, and you can't apply it while wet.
  - It does not survive relogging.
- **Silver and spirit.** Silver weapons and arrows (sword, mace, knife, arrows), and any hit with spirit damage, deal ×2 damage to you. Silver plus spirit together is still ×2, not ×4.
- **Carrying silver.** Silver in your inventory (ingots, ore, necklaces, silver weapons, arrows and shield) burns you for 5 damage every second **per stack**. A stack of 5 ingots, a silver sword and a silver necklace are 3 stacks, so 15 damage per second. Equipped items count too. Armor doesn't help.

### Sleeping

- A vampire can use its bed at any time of day, not only in the afternoon and at night. All other bed rules still apply: roof, fire, no enemies nearby, not wet, and the 30 s cooldown after waking.
- **Day sleep.** If you go to bed between the vanilla wake-up time (early morning) and nightfall, and **every player in the world is a vampire in bed**, time skips to just after dusk. You wake with "Good evening" and the Rested bonus, and the sun no longer burns.
- **Night sleep** works as in vanilla and skips to the next morning.
- **Mixed groups.** Regular players can't go to bed in the morning or at noon, so a day sleep needs everyone to be a vampire. In the afternoon, when everyone can sleep, a group with at least one regular player skips to the next morning as usual.

Vampires can claim and sleep in two coffins, built with the hammer under **Furniture** near a workbench:

| Coffin | Recipe | Comfort | Blood per completed sleep |
| --- | --- | --- | --- |
| Wooden coffin | 7 Wood | 2 | 15 |
| Vampire's coffin | 7 Ancient bark, 4 Iron, 2 Chain | 5 | 55 |

![Wooden coffin](publish/images/wooden_coffin.png)
![Vampire's coffin](publish/images/vampires_coffin.png)

Coffins retain bed ownership, respawning, shelter/fire checks and the normal sleep cooldown. Blood is restored once when a living vampire wakes from an actual sleep, capped at blood capacity; simply lying down and getting up grants nothing. Coffin comfort applies only to vampires; ordinary players receive no comfort from nearby coffins. Both use the Bed comfort group, so their comfort does not stack with other beds. The wooden coffin has no lid; the vampire coffin's iron-trimmed lid closes while occupied and opens when vacated, including for remote players. The editable models and generator are in the [coffin authoring directory](art/coffins/README.md).

### Blood altar

Build a **Blood altar** under **Hammer → Crafting** for **10 Stone, 5 Ruby,
4 Surtling cores and 1 Vampire rune**. Saved `blood_altar` pieces upgrade in place.
The altar is a sacrificial table with item-on-hover interaction and no workbench UI,
repair service, station radius, roof/fire requirement or item recipes.

Press **Use** at the altar to open Blood Hunts. After the hunt ends, claim one jar
of blood essence per kill through your inventory. Vampires can drink
ten jars of each kind for permanent bonuses. See the [Blood Hunts guide](PLAYER_GUIDE.md#blood-hunts).

1. Use an entire stack of **1–10 configured non-boss trophies** on an empty altar.
2. The same vampire pays the displayed price with **Coins**. Partial stacks work;
   excess coins stay in the inventory.
3. That vampire kills **one eligible donor within the configured radius** of the
   altar's ground-level centre. One death completes the whole trophy batch.
   The altar uses the feeding donor list and accepts eligible tame animals when
   `blood_sacrifice.allow_tamed` is enabled. The kill must be credited to the vampire.
4. A five-second ritual lifts the visible model, draws blood motes toward the chest
   and awards permanent progression. The physical root stays grounded and vampire
   actions are locked during the presentation.

The lifetime allowance is **ten completed trophies per trophy type per character**,
across altars and worlds. Overlarge stacks are rejected intact; split them first.
Only one unfinished offering may be reserved by a character. Boar trophies grant
+0.2% run speed each (50 gold), deer +0.5% jump height (50 gold), and leech +0.5%
drain damage (100 gold). Other recipes grant flat resources, regeneration,
typed damage/resistance, parry power or swim speed. Bonuses stack with equipment,
food, skills and temporary effects; resistance adds percentage points after normal
resistance, so 50% from a mead plus 10 altar points gives 60% protection.

Counts, numeric bonuses and receipts survive death, cure, reconversion and world
changes. Cure disables bonuses until reconversion. Offering prices/rewards freeze
at acceptance. Unfinished offerings and partial gold persist in the original world.
**Shift + Use** cancels an uncommitted offering; destruction creates a persistent
recovery record. Returns wait for inventory space and the original recipient. Return
to the original world/area to reconcile an unfinished offering before starting another.
A committed donor death is never refunded, and reward retries use receipts to avoid
awarding twice. Separate character/world rollbacks or forced shutdowns across a save
boundary cannot be made atomic; back up both together.

The server controls `BepInEx/config/com.igentuman.vampirizm.blood_altar.yaml`.
It is created only when absent, takes effect after restart, and overrides client
settings for that server session. Invalid local files are preserved and fall back
to embedded defaults; invalid server snapshots disconnect the client. The bundled
`blood_altar.defaults.yaml` contains 61 explicit recipes. On the tested stock l-1.0.20
server, 58 are enabled: two have unverified drop sources and the hatchling trophy
also appears in a boss drop table. Unavailable optional
prefabs, boss drops and unverified drop sources are disabled; uncovered trophies
are logged for explicit configuration. `count_key` aliases preserve a trophy's
lifetime allowance after a prefab rename. Editing recipes changes future offerings,
not previously earned values.

The FBX model, textures and hammer icon remain embedded in the DLL. See
[the asset README](art/blood-altar/README.md) for export instructions.

### Abilities

Abilities unlock as your Vampirism skill grows. They work only when you are a vampire and are not in a menu, chat or inventory.

| Ability | Default key | Unlocks at | Cost |
|---|---|---|---|
| Dash | `Left Alt` | level 10 | 5 blood, 2 s cooldown |
| Blood Rage | Q | level 20 | 25 blood, lasts 90 s, 60 s cooldown after exiting |
| Invisibility | `H` (toggle) | level 25 | 5 blood to activate, 15 blood/min while active, 2 s cooldown after exiting |
| Bat form | `B` (toggle) | level 50 | 5 blood to activate, 20 extra blood/min while active, 2 s cooldown after exiting |

Unlocked abilities appear as icons in the bottom-left corner of the HUD. Icons turn gray during cooldown and regain their color when ready. Activation requires enough blood to pay the full cost; a blocked attempt spends nothing. Invisibility and bat form can always be turned off immediately, and their cooldown also applies after a forced exit.

- **Dash.**
  - You dash up to 10 m in the direction you are moving, or forward if you aren't moving. The default speed is 80 m/s (about 0.125 s for 10 m).
  - The dash follows terrain height, uses the jump animation and leaves a faint, short-lived red trail. It stops at unsupported ledges.
  - It stops just before walls, steep slopes and creatures. If there is no room, it doesn't start and costs nothing.
  - You can't dash in the air, in water, while biting, attacking, dodging, sitting, overweight or in build mode.
  - There is no invulnerability during a dash.
- **Blood Rage.** Press **Q** (rebind "Vampire: blood rage" in Settings → Controls). Pressing the ability key again while active has no effect. While its status icon counts down, gain +20 effective Run, Jump, Dodge, Blocking, Unarmed, Swim and Sneak, additive with food; normal skill effectiveness caps remain. Jumps gain an additional 25% height without changing horizontal speed. Activation coils the body before a burst of crimson sparks, an expanding pressure ring, a red flash and a wing unfurl. Long curved claws, a breathing predatory stance, rising blood embers and a pulsing red glint remain on local and remote characters. Textured cave-bat wings react to movement, jump takeoff and each claw strike; the glow surges with attacks. Cape equipment is excluded from the glint. The effect ends on death, cure, teleport, disable or expiry and is not saved. Cooldown starts on exit. Invisibility and Bat Form cannot be activated during Rage. Hand equipment is unequipped and restored on exit when still owned; weapons, shields, torches and tools cannot be equipped during Rage. Primary attack uses Skoll and Hati’s native dual-knives animations with open claw fingers, with a one-input combo buffer. A rising right-hand rake follows the two opening slashes and leads into the finisher. Each primary deals (native bare-fist damage +15), multiplied by Vampirism (×1–3) and Blood magic (×1–3), as slash damage. Blood Rage starts at 50% claw damage and attack speed. Bear and Ulv blood essences from Blood Hunts raise the respective multiplier by 0.05 per jar, up to 100% after ten jars. Secondary uses the normal secondary binding for a two-handed swing dealing 3× primary claw damage. Its cooldown scales from 2 seconds to 1 second as attack speed increases, including on misses. It automatically dashes up to 7 m toward the nearest visible attackable mob whose body intersects an 18° horizontal aim cone within 10 m; without a target it dashes up to 7 m straight forward. Each attacking hand draws three narrow, smoothly fading crimson ribbons anchored to the visible claw tips. The lunge adds a blood wake and a short camera kick on takeoff; confirmed heavy hits add a local camera kick. Jumping and camera pitch do not disable target acquisition. The opening pair and finisher preserve the native dual-knives body, arm and wrist motion; both hands use open fingers instead of the closed knife grip. Damage sweeps sample the same hand motion, and hit windows, trails, wings and glow follow the native swing timing. The secondary coils the hips and spine, tucks the airborne legs and drives both shoulders and wrists through the rake. Grounded feet remain planted as the pelvis moves. Airborne lunges move horizontally and are allowed once until landing, retaining the normal jump/fall trajectory and fall damage. Primary swings spend ordinary primary unarmed stamina; secondary costs 3 additional stamina after modifiers. Confirmed damage to one or more eligible blood donors restores 5 blood total per swing, including killing blows. Non-donors and misses give no blood. Blocking/parrying and dodging are available between attacks; Rage blocks Orb casting and clears existing Orb bats on entry. The rising rake and secondary use procedural player-rig poses. Confirmed donor hits throw blood and tumbling fragments along the cut. Animation fit, lunge physics and multiplayer timing still need in-game validation.

- **Invisibility.**
  - Other players can't see you, and mobs and bosses won't target you. You see yourself as semi-transparent.
  - Sprint speed is reduced by 15% while invisible.
  - It ends when you interact with an object using Use (`E` by default), attack, use an item, take damage, bite, dash, die or teleport, or when you press the ability key again.
  - A puff of smoke and a ghostly sound mark the moment you fade or reappear. Other players see and hear it too.
- **Bat form.**
  - You turn into a bat and fly. Movement keys steer, jump climbs and crouch descends.
  - Hold sprint to fly twice as fast at a base cost of 1 stamina per second. When stamina runs out, you return to normal flight speed.
  - Both transformations take two seconds. Swirling particles warn for the first second, then a wing-like arm sweep and a burst of crimson sparks mark the change. Reverting reveals the player with arms spread before they settle. In midair, the fall starts when the player reappears, and Valheim measures fall damage from that height.
  - Items, interaction, building, attacks, parry and dodge are blocked.
  - Armor pieces grant no armor or direct damage resistance in bat form. Current and maximum health carry over when you transform.
  - Secondary attack pulls you toward the nearest visible bite target within 4 m, measured between bodies. It can pull you up or down and stops at obstacles. The bite deals 20 base damage, multiplied by Vampirism (×1–5) and Blood magic (×1–2), and restores up to 5 blood per tick.
  - The form ends when you die, teleport, enter water, are staggered, are cured or run out of blood.

Rebind the abilities in **Settings → Controls** (rows named "Vampire: …"). Gamepad buttons can be set only in the config file (see [Controls](#controls)).

### Orb of Vampire

Crafted at a **Galdr table** (level 2) from 10 Ruby, 5 Eitr and 1 Surtling core. Upgrades add 5 Ruby and 5 Eitr per level, up to quality 3. The required table level is capped at what the Galdr table can reach, so the top quality stays craftable. Repaired at the Galdr table.

Hold it in the right hand (the left hand stays free for a shield or torch). Only vampires can cast. Each cast costs **55 eitr** at base. The Blood magic discount is applied first (up to 33%), then the cost is rounded down. You can cast with exactly that much eitr. With the default settings, at zero Blood magic and without eitr bonuses, Vampirism level 54 gives enough capacity to cast (56 eitr). Each cast plays the use animation, uses 1 durability and raises Blood magic. Bat bites raise Blood magic too.

| Quality | Bats (swarm and shield) | Shield time | Durability |
|---|---|---|---|
| 1 | 7 | 200 s | 200 |
| 2 | 9 | 225 s | 250 |
| 3 | 11 | 250 s | 300 |

- **Primary attack: swarm.** Bats burst out of the orb toward the creature closest to your aim (30° cone, 30 m, line of sight). They circle it and dive one by one every 3 s, each bite dealing 7 base pierce damage multiplied by Blood magic (×1–5). Hits come from the bats, so the victim fights back against them. If the target dies, the swarm switches to the nearest enemy within 10 m. After 15 s the bats return to you with **3 blood each** if the last target was a donor creature, otherwise they fly away. With nothing in the cone the bats scatter. Only one swarm at a time.
- **Secondary attack: shield.** Bats circle you and dive at fighting monsters within 8 m. The nearest bat takes each creature hit for you; one bat can take at most one hit per 0.5 s. Casting again refreshes the time and tops the circle up. You can't raise a shield while a swarm is out.
- **Shield into swarm.** A primary cast while the shield is up sends the shield bats at the target instead of summoning new ones; the shield ends.
- Bats are real creatures with 15 health: monsters target and kill them. They are never saved with the world, and they fly away when you die, teleport or are cured. Tamed creatures, friendly-listed creatures and other players (unless both have PvP on) are never targeted.

### Ability damage scaling

Damage bonuses grow linearly from ×1 at skill level 1 to their maximum at level 100; levels below 1 give ×1. Food and status bonuses count, capped at 100. Both skill multipliers multiply together:

| Ability | Vampirism | Blood magic | Maximum combined multiplier |
|---|---|---|---|
| Blood Rage claws | ×1–3 | ×1–3 | ×9 |
| Blood drain, including bat form | ×1–5 | ×1–2 | ×10 |
| Orb bat bites, in swarm and shield mode | — | ×1–5 | ×5 |

Rage applies these bonuses to the entire claw hit, including the flat +15, and retains native Unarmed/status scaling. Its Vampirism bonus replaces the ordinary vampire fist multiplier. Levels are read for each swing, drain tick or orb bite, so temporary buffs and skill gains affect subsequent hits. Drain rewards still use damage actually dealt: ordinary drain gains more blood and XP from stronger hits, while bat-form bites retain their fixed blood reward, reduced for partial damage.

### Death and cure

Death keeps your vampire status but halves your stored blood (see `Blood kept on death`). If your skill drops on death, your blood is also capped to the new capacity. There is no in-game cure yet, only the `vampirizm cure` debug command.

## Commands

Commands are for testing and require the game's cheats to be enabled. To use them:

1. Enable the in-game console, e.g. with the `-console` launch option.
2. Run `devcommands`.

The `vampirizm` command is hidden from `help` and autocomplete, and it only ever affects your own character.

| Command | Action |
|---|---|
| `vampirizm status` | Show your blood, capacity and skill level. |
| `vampirizm convert` | Turn yourself into a vampire (at least level 1), grant the starting blood and clear current food. Running it again does not refill blood. |
| `vampirizm cure` | Remove vampirism and reset blood to zero. The skill level is kept. |
| `vampirizm blood <amount>` | Add up to `<amount>` blood, up to your capacity. |
| `vampirizm level <0..100>` | Set the Vampirism skill level and reset XP progress for that level. |

Commands that change state are refused if:

- `devcommands` is off
- your character isn't loaded or is dead
- you run them from a dedicated server console with no character

## Configuration

The config file is `BepInEx/config/com.igentuman.vampirizm.cfg`, and it is created on first launch. Settings marked **server** are admin-only: in multiplayer, the server's values are synced to all clients through Jotunn. Settings marked **local** belong to each player.

Item and creature lists are comma-separated, case-sensitive Valheim prefab IDs.

### `[Blood]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Base capacity | `100` | server | Blood capacity at skill level 0. |
| Capacity per level | `2` | server | Extra capacity per skill level. |
| Initial blood fraction | `0.25` | server | Fraction of capacity given once on conversion. |
| Health per blood | `0.8` | server | Max HP per unit of stored blood. |
| Stamina per blood | `0.5` | server | Max stamina per unit of stored blood. |
| Health regen per blood | `0.04` | server | HP restored every 10 s per unit of stored blood. |
| Drain per minute | `3` | server | Blood lost per minute of play while alive. Scaled by the world food-rate modifier. Not lost while offline. |
| Blood kept on death | `0.5` | server | Fraction of stored blood kept when you die. `0.5` halves it, `1` keeps all of it. |

### `[Eitr]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Unlock level | `50` | server | Skill level that first grants passive eitr. |
| Base eitr | `50` | server | Max eitr at the unlock level. |
| Eitr per level | `1.5` | server | Extra max eitr per whole skill level above the unlock level. |
| Base regen | `1` | server | Eitr per second at the unlock level. Replaces the vanilla rate; armor and status effect bonuses still apply. |
| Regen bonus | `1` | server | Extra eitr per second for each regen step. |
| Levels per regen bonus | `5` | server | Skill levels above the unlock level per regen step. |

Existing configs retain their saved values. Set `Eitr per level = 1.5` under `[Eitr]` to use the new curve.

### `[Feeding]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Blood items | see [table](#living-on-blood) | server | `PrefabId:blood` pairs that vampires can drink from the inventory or hotbar. |
| Allow meads | `true` | server | Vampires can drink meads and other consumables that only apply a status effect. Food is always refused. |
| Food burn multiplier | `2` | server | How many times faster food bar entries run out for a vampire. Bloody stew is exempt. |
| Blood item food time | `1200` | server | Food timer in seconds a drunk blood item puts in the food list, before the burn multiplier. Adds no stats. Bloody stew has its own 1500-second timer. |
| Experience per blood | `2` | server | Full XP rate per unit of item blood absorbed. The rate tapers when less than half the portion fits. |

### `[Weaknesses]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Sun damage | `1` | server | Flat damage per sun tick. |
| Sun damage fraction | `0.02` | server | Extra damage per tick as a fraction of max HP. |
| Sun interval | `2` | server | Seconds between sun ticks. |
| Sun warning | `3` | server | Seconds between the warning and the first tick. |
| Sun twilight | `120` | server | Real seconds after sunrise and before sunset when the sun does not burn. |
| Rain sun multiplier | `0.5` | server | Sun damage multiplier in wet weather. `0` disables burning. |
| Thunderstorm sun multiplier | `0` | server | Sun damage multiplier in a thunderstorm; replaces the rain multiplier. |
| Swamp sun multiplier | `0` | server | Sun damage multiplier in the Swamp. Multiplied with the weather multiplier. |
| Mistlands sun multiplier | `0` | server | Sun damage multiplier in the Mistlands. |
| Ashlands sun multiplier | `0.5` | server | Sun damage multiplier in the Ashlands. |
| Slime item | `Ooze` | server | Prefab ID of the full-duration sun-protection item. Guck always provides half the duration. |
| Slime duration | `600` | server | Seconds of protection per full-duration application. |
| Slime emote | *(empty)* | server | Vanilla emote to play when applying it, e.g. `flex`. Empty uses the eat animation. |
| Silver items | `SwordSilver, MaceSilver, KnifeSilver, ArrowSilver` | server | Silver weapons and ammo. You could add e.g. `SpearWolfFang`, `FistFenrirClaw` or `BowDraugrFang`. |
| Silver and spirit multiplier | `2` | server | Damage multiplier for silver or spirit hits. It is applied only once. |
| Spirit rule | `WholeHit` | server | `WholeHit`: any spirit damage multiplies the whole hit. `SpiritOnly`: without silver, only the spirit part is multiplied. |
| Silver contact items | `Silver, SilverOre, SilverNecklace, SwordSilver, MaceSilver, KnifeSilver, ArrowSilver, ShieldSilver` | server | Items that burn you while carried anywhere in the inventory. |
| Silver contact damage | `5` | server | Damage per tick for each inventory stack of silver. `0` disables it. |
| Silver contact interval | `1` | server | Seconds between silver contact ticks. |

### `[Bite]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Donors | `Boar, Deer, Deer_White, Neck, Hare, Hen, Chicken, Wolf, Wolf_cub, Bjorn, Lox, Lox_Calf, Goblin, GoblinArcher, GoblinShaman, GoblinBrute` | server | Creatures you can drink from. Any creature not listed is forbidden. Bosses and tamed creatures never count. |
| Never donors | greydwarves, skeletons, draugr, unbjorns, ghosts, wraiths, blobs, surtlings, golems, seekers, ticks, deathsquitos | server | Always forbidden, even if also listed in Donors. |
| No hold donors | `Bjorn, Lox, GoblinBrute` | server | Donors that give blood but are not held in place. |
| Range | `1` | server | Maximum gap between bodies in meters within the forward 45° cone. Existing configs with the previous default of `2.5` are updated to `1`; other custom ranges are retained. |
| Tick interval | `1` | server | Seconds between drain ticks. Damage lands at the end of each interval, never at the start of the bite. |
| Damage per tick | `6` | server | Base drain damage before Vampirism (×1–5) and Blood magic (×1–2). Armor does not reduce it. |
| Blood per damage | `1.5` | server | Blood gained per point of damage dealt. |
| Experience per blood | `4` | server | Skill XP per unit of bitten blood that enters the bar. |
| Max duration | `2` | server | Length of one bite, in seconds. |
| Cooldown | `4` | server | Seconds before the next bite. |
| Emote | `cry` | server | Vanilla emote played while drinking, e.g. `cry`, `kneel`. Empty uses a short interact animation. Not used in bat form. |
| Emote speed | `0` | server | Playback speed of the drinking emote. `0` stretches the whole emote over the bite length. |
| Sound | `sfx_leech_attack` | server | Vanilla sound prefab played when drinking starts and every tick interval. Empty disables it. |
| Blood effect | `vfx_player_hit` | server | Vanilla effect prefab spawned as small blood splats while drinking. Empty disables it. |
| Bite converts players | `true` | server | Whether biting a willing player turns them into a vampire. |
| Accept conversion by bite | `true` | **local** | Your consent to being turned by a bite. |

### `[Rune]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Blocked weather | `Rain, Storm, Snow, Mist, Fog, Ash` | server | Keywords (case-insensitive). If the current environment's name contains one, the rune won't work. Wet weather always blocks it. |
| Requires open sky | `true` | server | Whether the ritual fails under a roof or in a dungeon. |
| Start effects | `fx_GP_Activation` | server | Comma-separated vanilla effect prefabs played when the ritual starts. Empty disables them. |
| Strike effects | `fx_Lightning_red, sfx_thunder` | server | Comma-separated vanilla effect prefabs played at the ritual's climax. Empty disables them. |

### `[Abilities]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Unarmed damage multiplier | `5` | server | Ordinary bare-handed damage multiplier at skill 100. Scales linearly from ×1 at skill 0. Blood Rage uses its own skill multipliers. |
| Blood rage level | `20` | server | Minimum Vampirism level to activate Blood Rage. |
| Dash level | `10` | server | Skill level that unlocks the dash. |
| Dash blood cost | `5` | server | Blood spent per dash. |
| Dash cooldown | `2` | server | Seconds between dashes. |
| Dash distance | `10` | server | Maximum dash length in meters. |
| Dash speed | `40` | server | Base speed in m/s, applied at 2× speed: `40` gives 80 m/s. A full 10 m dash takes about 0.125 s. |
| Invisibility level | `25` | server | Skill level that unlocks invisibility. |
| Invisibility blood cost | `5` | server | Blood spent when activating invisibility. |
| Invisibility cooldown | `2` | server | Seconds after invisibility ends before it can be activated again. |
| Invisibility blood drain per minute | `15` | server | Blood spent per minute while invisible. |
| Invisibility effect | `vfx_odin_despawn` | server | Vanilla effect prefab puffed when you fade or reappear. Empty disables it. |
| Invisibility sound | `sfx_ghost_death` | server | Vanilla sound prefab played when you fade or reappear. Empty disables it. |
| Bat form level | `50` | server | Skill level that unlocks bat form. |
| Bat form blood cost | `5` | server | Blood spent when entering bat form. |
| Bat form cooldown | `2` | server | Seconds after bat form ends before it can be activated again. |
| Bat flight speed | `8` | server | Flight speed in m/s. |
| Bat sprint speed multiplier | `2` | server | Flight speed multiplier while sprint is held. |
| Bat form blood drain per minute | `20` | server | Extra blood lost per minute as a bat. |
| Bat transform sounds | `sfx_raven_poof, sfx_bat_alerted` | server | Comma-separated vanilla sound prefabs, all played when you turn into a bat or back. Empty disables them. |
| Bat noise sounds | `sfx_bat_idle` | server | Comma-separated vanilla sound prefabs; one random pick per squeak. Empty disables them. |
| Bat noise interval | `6` | server | Average seconds between squeaks (randomized 0.5×–1.5×). |
| Bat flap sounds | `sfx_raven_flap` | server | Comma-separated vanilla sound prefabs; one random pick per wing flap. Empty disables them. |
| Bat flap interval | `2.5` | server | Average seconds between wing flaps (randomized 0.5×–1.5×). |
| Bat bite damage | `20` | server | Base bat-form drain damage before Vampirism (×1–5) and Blood magic (×1–2). |
| Blood per bat bite | `5` | server | Blood restored per bat bite tick. |

### `[Orb]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Base eitr | `55` | server | Eitr per cast before the Blood magic reduction and rounding down. |
| Skill eitr reduction | `0.33` | server | Fraction of the cost removed at Blood magic 100. |
| Base bats | `7` | server | Bats of a base quality orb, for swarm and shield. |
| Bats per level | `2` | server | Extra bats per upgrade. |
| Bat damage | `7` | server | Base pierce damage per orb bite before Blood magic (×1–5). |
| Bite interval | `3` | server | Seconds between dives of one bat. |
| Swarm duration | `15` | server | Seconds before the swarm returns or leaves. |
| Shield duration | `200` | server | Seconds a base quality shield lasts. |
| Shield duration per level | `25` | server | Extra shield seconds per upgrade. |
| Bat health | `15` | server | Health of one bat. |
| Cone angle | `30` | server | Full aiming cone in degrees. |
| Range | `30` | server | Maximum target distance in meters. |
| Blood per bat | `3` | server | Blood each surviving bat brings back from a donor. |
| Shield absorb | `1` | server | Fraction of a creature hit taken by a shield bat instead of you. |
| Cast delay | `0.35` | server | Seconds from the cast animation start until bats leave the orb. |
| Skill per cast | `1` | server | Blood magic experience per cast. |
| Skill per bite | `0.25` | server | Blood magic experience per bat bite. |
| Target bosses | `true` | server | The swarm may be cast at bosses. |

### `[Creatures]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Friendly to vampires | `Bat` | server | Comma-separated creature prefab IDs that never attack vampires. One-way: vampires can still attack them. |

### `[HUD]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Offset X | `0` | local | Horizontal offset of the blood bar from its spot right of the health bar and forsaken power. |
| Offset Y | `0` | local | Vertical offset of the blood bar from the bottom of the health bar. |

### `[Controls]`

| Setting | Default | Scope | Description |
|---|---|---|---|
| Dash key | `LeftAlt` | local | Keyboard or mouse key. Rebinding in the Controls menu saves here, and clearing a key saves `None`. |
| Invisibility key | `H` | local | Same as above. |
| Bat form key | `B` | local | Same as above. |
| Blood rage key | `Q` | local | Rebind in the Controls menu or here. Existing saved bindings, including `None`, are preserved. |
| Dash / Invisibility / Bat form / Blood rage gamepad button | `None` | local | Gamepad button. It can be set only here, because Valheim cancels rebinding when a gamepad button is pressed. Every gamepad button already has a vanilla action, so pick one you don't use. |

## Development

### Conversion API

Reference `Vampirizm.dll` and declare a BepInEx dependency on `Vampirizm.Plugin.PluginGuid` (`com.igentuman.vampirizm`). Call the API on Unity's main thread after the local character has loaded.

```csharp
using Vampirizm;

// To turn the local player into a vampire:
bool converted = VampireApi.TryConvertToVampire(Player.m_localPlayer);

// To turn the local vampire back into a regular player:
bool cured = VampireApi.TryCure(Player.m_localPlayer);
```

Each method returns `true` only when it changes the player's state. Both return `false` for a null or remote player, an unavailable local character, or a player already in the requested state. In multiplayer, call the API on the client that owns the character.

Direct conversion grants starting blood and clears current food, with no rune or bite requirements. Conversion is blocked during a Blood Altar ritual. A successful cure cancels any active altar ritual, ends vampire abilities and resets blood while retaining Vampirism skill and permanent progression. Both operations update character save data and publish the new state to other clients.

### Environment

- **.NET SDK 8** (`global.json`). The plugin targets `net462` and uses C# 8.
- **JotunnLib 2.29.2**, pinned in the project and in `packages.lock.json`; the plugin requires Jotunn 2.30.2 or newer at runtime.
- **Valheim 1.0.17** and **BepInEx 5.4.23.3** are verified for building and loading.
- The game uses the [official Jotunn release DLL](https://github.com/Valheim-Modding/Jotunn/releases/tag/v2.30.2). The NuGet DLL contains debug components and is not meant for installing into the game.
- The game assemblies (`assembly_valheim`, `assembly_utils`, `assembly_guiutils`, `SoftReferenceableAssets`) and Unity's `netstandard.dll` are referenced from the installed game, not from `publicized_assemblies`, so the build can't compile against stale copies.

Jotunn looks for Valheim in the default Steam directory. To use a different directory, set `VALHEIM_INSTALL`, and if needed `VALHEIM_MANAGED` and `BEPINEX_PATH`, as environment variables or MSBuild properties.

### Build and test

```bash
dotnet restore Vampirizm.sln --locked-mode
dotnet build Vampirizm.sln -c Release --no-restore
dotnet run --project Vampirizm.Tests -c Release
```

The output is `Vampirizm/bin/Release/net462/Vampirizm.dll`. After every Debug or Release build, including builds from Rider, the DLL is copied to `~/.local/share/Steam/steamapps/common/Valheim/BepInEx/plugins/Vampirizm/`. The build also copies `YamlDotNet.dll`, its third-party notice and the editable default YAML example. The active configuration file is never overwritten.

```bash
# Custom deploy directory (or set MOD_DEPLOYPATH)
dotnet build Vampirizm.sln -c Release -p:VampirizmDeployPath=/path/to/Valheim/BepInEx/plugins/Vampirizm
# Build without deploying
dotnet build Vampirizm.sln -c Release -p:DeployVampirizmOnBuild=false
```

`Vampirizm.Tests/Runtime/run-blood-altar.sh` runs isolated real-engine altar checks
using a temporary dedicated server, configuration and worlds. See its
[README](Vampirizm.Tests/Runtime/README.md) for requirements and coverage. It does
not replace rendered two-client acceptance.

`Vampirizm.Tests` is a small executable test suite with no external test framework. It runs without Valheim or Unity and covers altar configuration, progression, transaction retries, refunds, persistence migration and stat composition, alongside the existing systems:

- conversion, blood overflow and consumption, drain
- blood item and ID list parsing
- silver/spirit multiplier, sun timer and damage, silver contact timer and per-stack damage
- donor rules, bite blood cap, tick ordering and session length
- day sleep window and dusk wake-up time
- ritual conditions, ability thresholds and block reasons, dash obstacle distance
- curing, capacity changes, save locale, migration
- restoring invisibility materials, checked against a Unity API model

These tests do not replace running the game.

### Project layout

| Folder | Contents |
|---|---|
| `Vampirizm/Core/`, `Persistence/` | Per-player vampire state, shared rules and save format |
| `Vampirizm/Abilities/` | Drain, dash, invisibility, bat form, Blood Rage, and the Orb item, glow and swarm |
| `Vampirizm/Building/`, `Hunts/` | Coffins, Blood Altar, Heart of Darkness and Blood Hunts |
| `Vampirizm/Feeding/`, `Items/`, `Conversion/` | Donors, blood foods and essences, and the conversion ritual |
| `Vampirizm/Combat/`, `Creatures/`, `Effects/` | Damage and friendly creature rules, Halloween serpent, sunlight and status effects |
| `Vampirizm/Networking/`, `Patches/` | Shared ZDO and RPC integration, and Harmony hooks |
| `Vampirizm/Audio/`, `Visuals/`, `UI/`, `Controls/` | Sound, presentation, HUD, bindings and menu integration |
| `Vampirizm/Configuration/`, `Localization/`, `Skills/`, `Commands/` | Config and defaults, EN/RU strings, skills and console commands |
| `Vampirizm/Assets/` | Embedded icons, food and coffin textures, generated meshes and WAVs |
| `art/` | Editable coffin and altar art, generators and prompts. The plugin also embeds the two altar maps from `art/blood-altar/`. |
| `Vampirizm.Tests/` | Executable rule tests and isolated dedicated-server checks |
| `docs/design/`, `publish/` | Design notes, player screenshots and release packaging |

The plugin installs each Harmony patch class on its own. If one patch fails because a game method signature changed, the error is logged and the other systems still load.

### Technical notes

- **Saving.**
  - `Player.m_customData["com.igentuman.vampirizm.state"]` stores `1|0/1|blood` using the invariant locale. The skill level is saved by vanilla `Skills.Save`.
  - The prototype format `0|True/False|blood` is migrated.
  - Corrupted strings and unknown versions are left untouched, and state changes for that character are blocked with a warning in the log.
  - Regular characters get no state record.
- **Replication.**
  - The owner writes status, blood, level and bat form to the player's ZDO, only when they change. Blood updates about once per second because of drain.
  - Remote clients read this snapshot. For example, the silver multiplier detects a vampire target from its ZDO flag.
- **Bite networking.**
  - The victim's owner coordinates the bite. Every tick, the vampire's client sends the `Vampirizm_Drain` RPC with a session number, tick number and current effective Vampirism and Blood magic levels. The victim owner clamps skill scaling to levels 1–100.
  - Tick 1 is sent on the press and only claims the victim (validation and hold, no damage). Damage ticks follow at the end of each interval, the last one exactly at the session end; the bite waits for its reply before finishing.
  - The owner checks the sender, the vampire flag, distance, donor rules, session uniqueness and tick order. It then applies the damage and replies with the blood actually gained.
  - Duplicate and late replies are ignored.
  - The victim's AI is held only while the session is alive. The hold is released on timeout, owner change or death, so a vampire disconnecting doesn't leave the mob frozen.
  - When the vampire stops drinking, it sends `Vampirizm_DrainRelease` so the victim is let go at once instead of on timeout.
  - A held boar, neck or hare is lifted by its owner, so its position syncs like any other movement. Taller donors are immobilized without being lifted unless listed as no-hold donors.
  - The vampire writes its drink target to its ZDO. Every client uses it to spawn the blood splats and sound locally.
  - Biting a player sends a one-off `Vampirizm_Bite` request instead.
- **Day sleep.**
  - The local vampire's `EnvMan.CalculateCanSleep` result is extended to daytime, because the tiny `EnvMan.CanSleep` getter may be inlined into `Bed.Interact`.
  - The server's `Game.UpdateSleeping` is preceded by a check: during the day, if every character ZDO is in bed and has the vampire flag, it sets up vanilla's time skip with the next dusk (0.76 of the day) as target and sends the vanilla `SleepStart`. Otherwise vanilla runs.
- **Silver and spirit detection.**
  - `HitData` doesn't record the weapon, so the mod remembers the weapon and ammo while the hit is built (`Attack.DoMeleeAttack/DoAreaAttack`, `Projectile.OnHit/DoAOE`, `Aoe.OnHit`).
  - It applies the multiplier in `Character.Damage` on the attacker's machine, on a copy of the `HitData`.
- **Invisibility visuals.**
  - Invisibility uses the `Custom/Fallen Warrior` shader from the `FallenWarrior` material, loaded via SoftRef.
  - The temporary materials are swapped in only during camera rendering, then the originals are restored.

### In-game test checklist

1. Client loads Jotunn 2.30.2 or newer and Vampirizm 0.5.0 (check the log). Dedicated server: isolated blood altar runtime checks pass on l-1.0.20; two-client gameplay acceptance remains pending.
2. Convert, add blood and set the level. Then save, restart, and compare `status` and the skills menu.
3. Cure, switch character or world, die, and lower capacity. A regular character must eat and have stats normally.
4. Server: commands are refused without admin rights or with debug off, and settings sync.
5. Two clients: ZDO state on a remote player, late join, rejoin.
6. Blood: meat from the inventory and hotbar, a full bar, blood items in the food bar with 2× burn, food refused (red tooltip, not used up), meads drunk, cooking station with meat in hand, HUD position.
7. Sleep: bed at morning, noon and afternoon as a vampire (skips to dusk, "Good evening", Rested), at night (skips to morning), within 30 s of waking (refused), as a regular player during the day (refused). Two clients: two vampires in bed by day, and a vampire plus a regular player in the afternoon (skips to morning).
8. Sun: dawn and dusk (`skiptime`), roof edges, dungeons, rain and swimming with slime. Silver sword/arrow, spirit weapon, silver + spirit, armor vs. sun. Carrying silver: ingots, ore, sword and necklace stacks.
9. Rune: crafting, and refusals (day, rain, roof, already a vampire). Bite: allowed and banned donors, last HP, full 2 s session on a single press, target moving away, stagger. Check closest eligible target selection within 1 m and ±22.5° (including when hovering a farther target), and rejection just outside either boundary. Verify a smooth 0.18 s approach, stopping at bodies/walls, uphill/downhill movement and interruptions. Only boars/necks/hares should lift; deer/wolves/Fulings should retain their height, and no-hold donors should keep moving. Two clients: bite a mob owned by the other client, two vampires on one target, logging out mid-bite, biting a player with and without consent.
10. Bat form and invisibility: toggling, flight and collisions, bat bite, drain, blocked actions, exit conditions, and what a remote or late-joining player sees. Check that activation costs 5 blood once, insufficient blood blocks entry without effects or spending, exiting costs nothing, and both manual and forced exits prevent reactivation for 2 seconds. Repeated blocked attempts must not extend cooldown.
    - HUD: icons appear at their configured unlock levels in the bottom-left corner, pack together without gaps for locked abilities, turn gray during cooldown, and regain color when ready. Check hidden HUD, death, cure, respawn and UI scaling.
11. Friendly bats: frost cave bats ignore a vampire and drop aggro after conversion; hitting one doesn't make it attack back; a regular player in the same cave is still attacked.
12. Dash: flat ground, uphill, downhill, hill crests, steps, a ledge, and a wall or creature in the path. Check the 80 m/s default, jump pose without lift, faint red trail and its fade after completion or interruption. Check that existing `Dash speed = 40` configs also get the doubled speed.
13. Bloody stew: one recipe at `piece_preptable`, requiring all four ingredients. Confirm 35 blood, a 25-minute food entry despite the vampire burn multiplier, no consumption at full blood or before the food refresh threshold, human refusal from inventory/hotbar, and the same remaining timer after saving and rejoining.

14. Blood Rage presentation: activate at rest and while moving; check that the body release, sparks, wing opening and pressure ring share one beat. Run the four-hit combo and secondary on ground and in air, including misses and hit-stop. Check the claw ribbons at 30/60+ FPS and with the camera close and zoomed out: cuts should stay on the claw tips without oversized particles, popping or screen flashes. Check grounded soles, wing recovery and return to the idle stance. Cancel through dodge, stagger, death, teleport and expiry; verify no stuck pose, trail or light. Repeat with both player body models, equipment changes and a second client observing attacks.
15. Bloody Wine: craft at `piece_MeadCauldron` with one Sap, GiantBloodSack and ProustitePowder; verify one wine and the wineglass icon. Drink from inventory and hotbar with all food slots occupied and generic meads disabled. Verify a 15-minute status icon, +20 Run, +15 Blood magic, +100 max eitr (also below Vampirism level 50), and +1 HP/eitr/blood each second. Test full resources, stacking with food and Blood Rage, normal passive blood drain, and no feeding XP. A second drink while active must preserve the stack. Check expiry/death removes all bonuses and the eitr cap returns to its prior value on the next stat update. An ordinary character gets the same effect except blood regeneration; a second client must not duplicate resource gains.
