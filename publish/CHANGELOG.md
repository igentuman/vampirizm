# Changelog

## 1.0.2

- Updated bat transformation animation
- Player takes fall damage if transforming from bat to normal state in mid air
- Nerfed Eitr level relation to Vampirizm level
- Player has run speed debuf (15%) in invisibility mode


## 1.0.1

- Added missing building parts sounds
- Added the Blood Bath grants vampires 2 comfort.


## 1.0.0

- Project refactored
- Fixed issue when mobs are not attacking vampuire
- Introduced trohpy stands

## 0.9.0

- Added Heart of Darkness - analog of campfire for vampires
- Fixed blood altar placement

## 0.8.0

- Added Blood Hunt events
- Updated balance
- Added blood essences
- Added Heart of Darkness, a glowing blood crystal that lets vampires rest and sleep nearby and grants 1 comfort.
- Minor visual fixes


## 0.7.0

- Guck now also works as sunproof
- Fixed wakeup sunburn bug
- Added game key for vampires. Ulvs now chasing vampires

## 0.6.0

- Minor balance changes.
- Blood rage activation sound.
- Bat bite attack fixes.

## 0.5.0

- Updated attack animations in Blood Rage.
- Adjusted damage in Blood Rage.
- Implemented Blood Altar sacrifices, allowing permanent character stat boosts.
- Minor changes.

## 0.4.0

- Replaced the blood altar workbench with trophy → gold → donor sacrifices, permanent per-character bonuses and a synchronized visual ritual.
- Added server-synchronized blood altar YAML with 61 explicit non-boss trophy recipes, lifetime per-type limits and stat caps.
- Added schema 2 character progression, frozen offering escrow, retry receipts, cancellation refunds and persistent destruction recovery.
- Added altar bonuses for running, jumping, drain/unarmed/typed damage, resources, regeneration, typed resistance, timed parry and swimming; equipment and temporary effects compose with earned bonuses.
- Bundled YamlDotNet 16.3.0, a default YAML example and third-party notices in deployments and release packages.

- Added Blood Rage ability for vampire. Lasts 90 seconds by default, cooldown 60 seconds. In this mode vampire has buff for physical skills and can use bare hands only.
- Blood rage requires blood for activation, but every attack to living mob grants +5 blood in return.
- Implemented visual update of character in Blood Rage.
- Updated vampire look. Red eyes and fangs
- Orb of Vampire improvements: removed bat names and health bars. Added some VFX and SFX
- Increased Ooze sun protection from 5 to at least 10 minutes per application.
- Aligned the blood HUD bar with the bottom of the health bar.
- Simplified self-only `vampirizm` console commands to require `devcommands`, removing the additional admin and `Debug.Enable commands` checks.

## 0.3.0

- Updated vampire food recipes: black blood pudding and serpent blood aspic now use Giant blood sacks.
- Added wooden coffins and vampire coffins with sleep blood restoration.

## 0.2.0

- New item: Orb of Vampire (Galdr table, quality 1-3). Right-hand orb that costs eitr and uses Blood magic.
  - Primary: bat swarm that attacks the aimed creature and brings back blood from donors.
  - Secondary: bat shield that circles you, attacks nearby monsters and absorbs creature hits.
  - Primary cast while shielded sends the shield bats at the target.
- New vampire-only foods with custom textures:
  - Bloody stew (35 blood, 25 min food slot, exempt from the vampire burn multiplier).
  - Crimson jerky, Hunter's tartare, Black blood pudding, Seeker blood jelly, Serpent blood aspic: blood, +15 skill bonuses while active; jelly and aspic also add max eitr and eitr regen.
- Vampire foods can be placed in the world with the Serving Tray and eaten with Use.
- Ability HUD: unlocked ability icons in the bottom-left corner, grayed out during cooldown.
- Invisibility and bat form now cost 5 blood to activate and have a 2 s cooldown after exiting. Drain raised to 15 and 20 blood/min.
- Dash is twice as fast (80 m/s default), follows terrain, stops at ledges, uses the jump animation and leaves a red trail.
- New `[Orb]` config section and new invisibility/bat form cost and cooldown settings.

## 0.1.0

- First public release.
- Vampire state and `Vampirism` skill (0-100), saved with the character and synced to other players.
- Blood replaces food: max HP, stamina and regen scale with stored blood; blood drains over time.
- Blood HUD bar above the health panel.
- Drink raw meat and blood items; bite living creatures (multiplayer-aware).
- Weaknesses: sunlight, silver weapons and spirit damage. Ooze grants temporary sun protection.
- Conversion via Vampire Rune ritual or bite from another vampire (with consent).
- Abilities: Dash (lvl 10), Invisibility (lvl 25), Bat form (lvl 50). Rebindable in the Controls menu.
- English and Russian localization.
- Server-synced gameplay settings via Jotunn.
