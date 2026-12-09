# Vampirizm: Player Guide

Become a vampire in Valheim. Drink blood instead of eating, hide from the sun, and get stronger with every drink. Unlock Blood Rage, dash, invisibility and bat form, and perform **Blood Altar sacrifices** for permanent character stat boosts.

> Numbers below are the defaults. Your server may use different settings.

## Installing

1. Install **BepInEx** and **Jotunn** (with a mod manager like r2modman or Thunderstore, or by hand).
2. Put the included `Vampirizm.dll`, `YamlDotNet.dll` and third-party notice in `BepInEx/plugins/Vampirizm/`.
3. If you play with friends, everyone (and the server) needs the same version of the mod.

## How to become a vampire

There are two ways:

- **Craft a Vampire Rune** at a Workbench: 1 Leech trophy, 1 Stone, 2 Rubies.
  Use it **at night**, **outside under open sky**, in **clear weather** (no rain, snow, fog or storm).
  If something is wrong, the game tells you why and the rune is not used up.
- **Get bitten by another vampire.** You can turn this off for yourself in the mod settings.

After you turn, your food is gone and your blood bar starts a quarter full. Look for the first-night tip on how to feed and shelter from the sun.

![Vampire appearance](publish/images/vampire.png)

![Vampire Rune](publish/images/vampire_rune.png)

## The blood bar

A red bar appears next to your health bar. It is your new "food".

- **More blood = more health and stamina**, and faster healing.
- Blood slowly goes down over time. When it is empty, you are as weak as a fresh character.
- The bar pulses when you are running low. Go feed!

## How to feed

**You can't eat normal food anymore.** Meads and potions still work.

### Drink raw meat

Use raw meat or blood items from your inventory or hotbar, like you would eat food.
Their tooltip shows how much blood they give. Cooked food and fish give nothing.
For the full experience rate, wait until at least half the portion fits in your blood bar. Small top-ups still give some experience.

Best sources: **Bloodbag** and **Giant blood sack**, then Lox, Serpent, Bjorn and Wolf meat.

Vampire dishes also boost a skill by **+15** until their food slot runs out:
crimson jerky (Run), hunter's tartare (Swords, Knives, Spears and Bows), black blood pudding (Blocking), seeker blood jelly
(Blood magic and Jump), serpent blood aspic (Swim).
The jelly also gives +20 eitr and the aspic +25 eitr, and each speeds up eitr regen by 20%.

![Bloody stew](publish/images/bloody_stew.png) ![Crimson jerky](publish/images/crimson_jerky.png) ![Hunter's tartare](publish/images/hunters_tartare.png) ![Seeker blood jelly](publish/images/seeker_blood_jelly.png) ![Serpent blood aspic](publish/images/serpent_blood_aspic.png)

### Place vampire food

Bloody stew and the other vampire dishes can be set out like feasts: equip the **Serving Tray**, pick
the **Food** tab and place the dish. Anyone can place it, but only a vampire can eat it — walk up
and press **Use**. It gives the same blood as drinking it from the inventory. Removing a placed
dish with the Serving Tray gives the item back.

### Bite creatures

1. Put away your weapon, shield and torch. **Hands must be empty.**
2. Get within 1 meter and face the animal.
3. Press **secondary attack** (mid mouse button by default).

The closest eligible target in a forward 45° cone is selected. You make a short, smooth dash toward it, then drink for 2 seconds. Only boars, necks and hares are lifted; other creatures stay at their normal height. Then wait a few seconds before biting again.

- **You can bite:** boars, deer, necks, hares, chickens, wolves, bjorns (bears), lox and Fulings (goblins).
- **You can't bite:** skeletons, draugr, Unbjorns (undead bears), greydwarves, blobs, surtlings, bosses and tamed animals.
- Taking a big hit or the target running away stops the bite.

Biting gives **4 XP per unit of blood absorbed**, compared with up to 2 XP from items.

Drain damage grows with Vampirism (×1–5) and Blood magic (×1–2), multiplying together up to ×10. This also applies to bat-form bites. Ordinary drain gains blood and experience from actual damage dealt; bat form keeps its fixed blood reward per full bite.

## Getting stronger

You have a new skill called **Vampirism**. It goes up every time you drink blood.

Higher skill gives you:

- **A bigger blood bar** (more health and stamina when full).
- **Stronger fists.** Your bare hands hit up to 5 times harder at max skill.
- **Eitr (magic).** Vampirism gives you 50 Eitr at level 50, then adds 1.5 per level up to 125 at level 100.
- **New powers:**

| Level | Power | Key | What it does |
|---|---|---|---|
| 10 | **Dash** | `Left Alt` | Quick jump forward. Costs a bit of blood. |
| 20 | **Blood Rage** | Q | 25 blood for 90 seconds of +20 Run, Jump, Dodge, Blocking, Unarmed, Swim and Sneak. 25% higher jumps, claws, animated cosmetic wings and red glint; status icon shows remaining time. 60-second cooldown after exit. |
| 25 | **Invisibility** | `H` | Monsters ignore you and players can't see you. Sprint 15% slower. Attacking, getting hit or interacting with an object (`E` by default) ends it. Uses blood while on. |
| 50 | **Bat form** | `B` | Turn into a bat and fly. Jump to go up, crouch to go down, sprint to fly faster for 1 stamina per second. Bite from the air. Uses blood while on. |

Creatures start ignoring you at these Vampirism levels:

| Level | Creatures |
|---|---|
| 50 | Regular skeletons, Ghosts and Blobs |
| 55 | Regular Draugr (including archers) and Rancid Remains |
| 65 | Draugr Elites and Oozers |
| 75 | Wraiths |

If you damage one of these creatures, it can target you for 60 seconds after your last hit. Cave bats ignore vampires at any level, even when hit. Bosses stay hostile.

Press the power key again to turn invisibility or bat form off. Blood Rage lasts until its timer ends; pressing its key again while active has no effect.

During Blood Rage, normal attack performs a four-hit claw combo with two opening slashes, a rising right claw and a heavy finisher. Hits on blood donors throw a directional spray and fragments. Claw damage starts at half of (bare-fist damage +15) as slash damage. Attack speed also starts at 50%. Bear and Ulv blood essences raise these two multipliers to 100%. Secondary attack deals 3× claw damage and automatically dashes up to 7 m toward a visible mob ahead within 10 m, or straight forward when no mob is found. Its cooldown starts at 2 seconds and falls to 1 second at full speed. You can lunge forward once per jump. Normal fall damage still applies. Primary swings spend ordinary unarmed stamina. Secondary costs 3 additional stamina. Each swing restores 5 blood if it damages any eligible donor, even several donors or a killing blow. Hand equipment is temporarily removed and restored when still owned after Rage ends. You can block, parry and dodge between swings. Secondary attack returns to blood draining outside Rage. You can change the keys in **Settings → Controls** (look for "Vampire: …").

The entire claw hit also receives Vampirism (×1–3) and Blood magic (×1–3) multipliers, up to ×9 together. These replace the ordinary vampire fist bonus while retaining Unarmed skill scaling.

Unlocked powers appear in the bottom-left corner. A gray icon means the power is on cooldown. Invisibility and bat form each cost **5 blood to activate**, in addition to their ongoing drain. You need enough blood to enter either form. Leaving a form is free, with a **2-second wait** before you can activate it again, including after a forced exit.

![Blood Rage](publish/images/blood_rage.png)

## Blood altar

Build one under **Hammer → Crafting**: 10 Stone, 5 Ruby, 4 Surtling cores and
1 Vampire rune. Use a whole stack of **1–10 non-boss trophies**, pay the displayed
price in **coins**, then personally kill **one eligible donor within the altar's
configured radius**. The same vampire must offer, pay and kill. One donor completes
the whole stack. Tame animals on the donor list qualify when the server enables
`blood_sacrifice.allow_tamed`.

The altar says **Ready for sacrifice → Cheer Gods with gold → Spill some blood**.
Partial coin payments work, and it takes only the remaining price from a large coin
stack. A short blood ritual awards a permanent bonus. Boar trophies increase run
speed, deer jump height, and leech bite damage. Other trophies improve resources,
resistance, typed damage, parrying or swimming. Equipment and meads still stack with
these bonuses.

You may complete **ten trophies of each type over your character's lifetime**.
Split oversized stacks before offering. Progress survives death, relogging and world
changes. Cure preserves it but disables the bonuses until you become a vampire again.

**Shift + Use** cancels an offering before the donor sacrifice and returns the paid
trophies/coins. Unfinished offerings survive world saves. Return to the original
world and altar area to finish or recover one, including after destruction. Refunds
wait if your inventory is full. You can have only one unfinished offering at a time.
The server's blood altar YAML controls recipes, prices and reward amounts.

## Blood hunts

Press **Use** at a Blood Altar, select **Hunt the Bear**, and press **Start hunt**. Once the altar finds a hunting ground, it spends 50 blood and marks the area on your map. Enter within 50 m of the marked center at night to spawn the targets and start the timer. Follow the red trails for land targets. Trophies drop where the targets fall.

After the hunt ends, select **Claim blood essence** in your inventory from wherever you are. You earn one jar per kill. If you run out of space, make room and claim the remaining jars to unlock the next hunt. With zero kills, select **Record hunt result** to unlock it. The order is bear, sea serpent, Ulv, Fuling berserker, Asksvin and moose. Hunts cost 50, 55, 60, 65, 70 and 75 blood respectively.

Vampires can drink up to ten jars of each kind. The jar tooltip shows your progress. Bonuses persist through death and reloading.

| Essence | Per jar in Blood Rage | Per jar outside Rage |
| --- | --- | --- |
| Bear | +0.05 attack damage multiplier, larger hands | +0.025 attack damage multiplier |
| Sea serpent | +5% drain damage and swim speed, larger head | +2.5% drain damage and swim speed |
| Ulv | +0.05 attack speed multiplier, +2% jump height and sunlight resistance, larger legs | +0.025 attack speed multiplier, +1% jump height and sunlight resistance |
| Fuling berserker | +1% max stamina and timed block power, thicker arms and torso | +0.5% max stamina and timed block power |
| Asksvin | — | +1% max eitr and eitr regeneration |
| Moose | +2% max health | +1% max health |

## Orb of Vampire

Craft the **Orb of Vampire** at a Galdr table (level 2): 10 Ruby, 5 Eitr, 1 Surtling core. Upgrade it twice for more bats and a longer shield. Hold it like a one-handed weapon. Only vampires can use it. A cast costs **55 eitr** at base, reduced by Blood magic and rounded down. At zero Blood magic, Vampirism level 54 gives enough passive eitr to cast. Food and effects that add eitr can let you cast earlier.

![Orb of Vampire](publish/images/orb_of_vampire.png) ![Holding the Orb of Vampire](publish/images/orb_of_vampire_look.png)

- **Attack:** aim at a creature and press attack. A swarm of blood bats circles it and bites it for 15 seconds. If it was a creature you could drink from, the bats bring the blood back to you.
- **Secondary attack:** bats circle you for over three minutes, bite nearby monsters and take hits for you.
- **Attack with the shield up:** your guard bats fly at the target instead.
- Bats can be killed. Aim carefully: with nothing in sight, the swarm just flies away.

Orb bites deal 7 base pierce damage, multiplied by Blood magic (×1–5), in both swarm and shield modes. All ability damage multipliers grow linearly from skill level 1 to 100. Food/status skill bonuses count up to level 100; damage uses current levels on each hit.

![Bat shield](publish/images/orb_of_vampire_bat_shield.png)

## Dangers

### The sun

The sun **burns you** during the day when you are outside.

- Stay **under a roof**, in a **dungeon**, or in a **cave** during the day.
- **Rain** makes it weaker. **Thunderstorms** stop it.
- The **Swamp** and **Mistlands** are safe. The **Ashlands** burn twice as hard.
- Right after sunrise and right before sunset you have a short safe time.
- You get a warning before the burning starts. Armor does not help.

**Tip:** Rub **Ooze** on yourself (use it from your inventory) for 5 minutes of sun protection. Water and rain wash it off.

### Silver

- Silver weapons and arrows hit you **twice as hard**. So do spirit (ghost) attacks.
- **Carrying silver hurts you!** Every stack of silver in your bag (ore, bars, silver gear) burns you every second. Store it in a chest.

### Death

You stay a vampire when you die, but you **lose half your blood**.

## Good things

- **No cold.** You never freeze, even in the Mountains.
- **Sleep during the day.** You can go to bed any time. If everyone in the world is a vampire and in bed during the day, you all wake up at dusk, ready to hunt.
- **Build a coffin.** Hammer → Furniture, near a workbench. A wooden coffin costs 7 Wood, provides 2 comfort and restores 15 blood per completed sleep. A vampire's coffin costs 7 Ancient bark, 4 Iron and 2 Chain, provides 5 comfort and restores 55 blood. Only vampires can claim or use them; normal bed shelter and fire requirements apply. Blood is capped at your capacity, and getting up before sleeping gives no blood. Coffin comfort shares the bed group and does not stack with another bed.

![Wooden coffin](publish/images/wooden_coffin.png)
![Vampire's coffin](publish/images/vampires_coffin.png)

- **Build a Blood Bath.** Hammer → Furniture, near a workbench. It costs 20 Black marble, 5 Sap and 5 Giant blood sacks. It requires no fuel and grants vampires 2 comfort under normal shelter rules. It shares the Leisure comfort group with the Hot tub.
- **Bats are your friends.** Cave bats never attack you.

## Quick tips for new vampires

1. Turn at night, then **get indoors before sunrise**.
2. Keep some raw meat in your hotbar as an emergency snack.
3. Hunt deer and boars with your bare hands to level up fast.
4. Keep Ooze with you for daytime trips.
5. Never carry silver. Put it in a chest right away.
6. Travel by night, rest by day.
