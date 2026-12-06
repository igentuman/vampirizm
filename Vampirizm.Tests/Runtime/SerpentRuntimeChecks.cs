using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("com.igentuman.vampirizm.serpentqa", "Serpent QA", "1.0.0")]
[BepInDependency("com.igentuman.vampirizm")]
// Real Unity/game checks, compiled only by run-serpent.sh.
public class SerpentQA : BaseUnityPlugin
{
    const string Flag = "VampirizmSerpentTransformed", Growth = "VampirizmSerpentGrowth", Intro = "VampirizmSerpentIntro";
    const string Spawned = "spawned_serpent_king";
    const string Poison = "VampirizmSerpentPoisonMouth", Frost = "VampirizmSerpentFrostMouth";
    const string PoisonEffect = "VampirizmSerpentPoisonEffect", FrostEffect = "VampirizmSerpentFrostEffect";
    readonly Type hydraType = typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Creatures.SerpentHydra");
    bool done;
    void Update()
    {
        if (done) return;
        if (Time.realtimeSinceStartup > 120) { done = true; Logger.LogError("SERPENT_QA FAIL: startup timed out"); Application.Quit(2); return; }
        if (ZNetScene.instance == null || ZNet.instance == null || ObjectDB.instance == null || Time.realtimeSinceStartup < 18) return;
        done = true;
        try
        {
            if (Environment.GetEnvironmentVariable("VAMPIRIZM_SERPENT_QA_PHASE") != "create") Reload();
            else Create();
            Logger.LogInfo("SERPENT_QA PASS: " + Environment.GetEnvironmentVariable("VAMPIRIZM_SERPENT_QA_PHASE"));
            Application.Quit(0);
        }
        catch (Exception error) { Logger.LogError("SERPENT_QA FAIL: " + error); Application.Quit(3); }
    }
    void Create()
    {
        var prefab = ZNetScene.instance.GetPrefab("Serpent");
        Check(prefab != null && prefab.GetComponent(hydraType) != null, "hydra controller installed");
        Check(!prefab.GetComponent<ZSyncTransform>().m_syncScale, "scale derived locally without competing transform sync");
        var h = prefab.GetComponent<Humanoid>();
        Check(h.m_defaultItems.Count(x => x.name.StartsWith("VampirizmSerpent")) == 2, "two registered breaths");
        foreach (var pair in new[] { new[] { "VampirizmSerpentPoison", "Fader_Flamebreath" }, new[] { "VampirizmSerpentFrost", "dragon_coldbreath" } })
        {
            var custom = ZNetScene.instance.GetPrefab(pair[0]).GetComponent<ItemDrop>().m_itemData.m_shared;
            var source = Jotunn.Managers.PrefabManager.Instance.GetPrefab(pair[1]).GetComponent<ItemDrop>().m_itemData.m_shared;
            Near(60, custom.m_aiAttackInterval, "independent native cooldown");
            Near(0, custom.m_damages.GetTotalDamage(), "no inherited boss damage");
            Near(0, custom.m_damagesPerLevel.GetTotalDamage(), "no inherited level damage");
            Check(source.m_damages.GetTotalDamage() > 0, "vanilla source retains damage");
            Check(custom.m_attackStatusEffect.name == (pair[0] == "VampirizmSerpentPoison" ? PoisonEffect : FrostEffect), "correct timed effect assigned");
            Near(10, custom.m_attackStatusEffect.m_ttl, "ten-second effect");
            Check(custom.m_attack.m_attackAnimation == "taunt" && source.m_attack.m_attackAnimation != "taunt", "cloning does not modify source attack");
            Check(!custom.m_attack.m_hitThroughWalls, "breaths respect obstacles");
            Check(custom.m_aiWhenSwiming, "borrowed attacks are usable while swimming");
        }
        var visual = ZNetScene.instance.GetPrefab("VampirizmSerpentPoisonStream");
        Check(visual.GetComponentsInChildren<Aoe>(true).Length == 0 && visual.GetComponentsInChildren<Collider>(true).Length == 0 && visual.GetComponent<TimedDestruction>() != null, "poison particles cannot double damage or leak");
        var faderVisual = ZNetScene.instance.GetPrefab("Fader_Flamebreath_AOE");
        Check(faderVisual.GetComponent<Aoe>() != null, "vanilla Fader AOE untouched");
        Check(visual.GetComponentsInChildren<ParticleSystem>(true).Length == faderVisual.GetComponentsInChildren<ParticleSystem>(true).Length, "Fader particles copied");
        var serpent = Spawn(new Vector3(0, 60, 0));
        var view = serpent.GetComponent<ZNetView>(); var data = view.GetZDO();
        var hydra = serpent.GetComponent(hydraType);
        Call(hydra, "Initialize");
        float max = serpent.GetMaxHealth();
        serpent.SetHealth(max * .6f);
        Check(!data.GetBool(Flag), "ordinary serpent before alert");
        Check(!ZoneSystem.instance.GetGlobalKey(Spawned), "fresh world has no King spawn flag");
        serpent.GetComponent<MonsterAI>().SetDespawnInDay(true);
        serpent.GetComponent<MonsterAI>().SetEventCreature(true);
        data.Persistent = false;
        serpent.GetComponent<MonsterAI>().Alert();
        Check(data.GetBool(Flag), "first alert transforms");
        Check(ZoneSystem.instance.GetGlobalKey(Spawned), "King spawn flag set immediately");
        Check(serpent.IsBoss() && serpent.m_name == "$enemy_vampirizm_serpent_king", "native named bossbar enabled");
        Check(data.Persistent && !serpent.GetComponent<MonsterAI>().DespawnInDay() &&
            !serpent.GetComponent<MonsterAI>().IsEventCreature(), "King persists without daylight/event despawn");
        Call(serpent.GetComponent<MonsterAI>(), "MoveAwayAndDespawn", 1f, true);
        Check(view.IsValid(), "native despawn cannot remove the King with no players nearby");
        Near(max * 2, serpent.GetMaxHealth(), "double HP");
        Near(max * 1.2f, serpent.GetHealth(), "wounds preserved");
        float wounded = serpent.GetHealth();
        Call(hydra, "Regenerate", .25f); Call(hydra, "Regenerate", .75f);
        Near(wounded + 5, serpent.GetHealth(), "King regenerates exactly five HP per second");
        Call(serpent.GetComponent<MonsterAI>(), "UpdateRegeneration", 3f);
        Near(wounded + 5, serpent.GetHealth(), "native regeneration cannot add extra healing");
        serpent.SetHealth(serpent.GetMaxHealth() - 1);
        Call(hydra, "Regenerate", 1f);
        Near(serpent.GetMaxHealth(), serpent.GetHealth(), "regeneration caps at maximum health");
        serpent.SetHealth(0); Call(hydra, "Regenerate", 1f);
        Near(0, serpent.GetHealth(), "regeneration never revives a dying King");
        serpent.SetHealth(wounded);
        var ordinary = Spawn(new Vector3(10, 60, 0));
        var ordinaryHydra = ordinary.GetComponent(hydraType);
        ordinary.GetComponent<MonsterAI>().Alert();
        Check(!ordinary.GetComponent<ZNetView>().GetZDO().GetBool(Flag), "second serpent cannot transform");
        Check(!(bool)Call(ordinaryHydra, "UpdateIntro"), "blocked serpent cannot run the King intro");
        var network = typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Networking.SerpentKingNetwork");
        AccessTools.Method(network, "Request").Invoke(null, new object[] { ordinary.GetZDOID() });
        Check(!ordinary.GetComponent<ZNetView>().GetZDO().GetBool(Flag), "server rejects competing claims even if client skips flag check");
        ZoneSystem.instance.RemoveGlobalKey(Spawned);
        Check(!ZoneSystem.instance.GetGlobalKey(Spawned), "prepare legacy save without world flag");
        AccessTools.Method(network, "Request").Invoke(null, new object[] { ordinary.GetZDOID() });
        Check(ZoneSystem.instance.GetGlobalKey(Spawned) && !ordinary.GetComponent<ZNetView>().GetZDO().GetBool(Flag),
            "server adopts an existing legacy King instead of approving another transformation");
        Check(!ordinary.IsBoss(), "ordinary serpent retains its regular health bar");
        ordinary.SetHealth(ordinary.GetMaxHealth() - 10);
        float ordinaryHealth = ordinary.GetHealth(); Call(ordinaryHydra, "Regenerate", 1f);
        Near(ordinaryHealth, ordinary.GetHealth(), "ordinary serpent receives no King regeneration");
        serpent.GetComponent<MonsterAI>().Alert(); Call(hydra, "Alerted");
        Near(max * 2, serpent.GetMaxHealth(), "repeat alerts cannot stack HP");
        Check((bool)Call(hydra, "UpdateIntro"), "first alert starts rise/roar intro");
        Check(serpent.GetCurrentWeapon().m_dropPrefab.name == "Serpent_taunt", "intro uses real native taunt");
        var poison = Weapon(serpent, "VampirizmSerpentPoison"); var frost = Weapon(serpent, "VampirizmSerpentFrost");
        Check(!(bool)Call(hydra, "CanBreathe", poison), "no breath during reveal");
        SetTime(data, Growth, Now - 10); SetTime(data, Intro, Now - 1);
        Call(hydra, "LateUpdate");
        Near(2, serpent.transform.localScale.x, "double size");
        var skins = serpent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Check(skins.Length == 3, "three real skinned heads");
        var main = skins.First(x => x.name == "Serpant");
        var branches = skins.Where(x => x != main).ToArray();
        Check(branches.All(x => x.sharedMesh.triangles.Length > 0 && x.sharedMesh.triangles.Length < main.sharedMesh.triangles.Length), "only neck/head geometry duplicated");
        // Sample actual native clips: independent motion must preserve connected necks and rigid skulls.
        var animator = serpent.GetComponentInChildren<Animator>();
        foreach (var clipName in new[] { "Slithering", "Rawr", "Bite" })
        {
            var clip = UnityEngine.Object.Instantiate(animator.runtimeAnimatorController.animationClips.First(x => x.name == clipName));
            clip.events = new AnimationEvent[0];
            clip.SampleAnimation(animator.gameObject, clip.length * .45f);
            Call(hydra, "LateUpdate");
            int head = Array.FindIndex(main.bones, b => b.name == "Head");
            int neck = Array.FindIndex(main.bones, b => b.name == "Tail2");
            int jaw = Array.FindIndex(main.bones, b => b.name == "Bone.004");
            if (jaw < 0) jaw = head;
            int torso = Array.FindIndex(main.bones, b => b.name == "Main");
            for (int i = 0; i < branches.Length; i++)
            {
                var copy = branches[i].bones;
                float angle = Quaternion.Angle(main.bones[head].rotation, copy[head].rotation);
                Check(angle > .01f && angle < 16f, clipName + " head has bounded independent rotation");
                Vector3 displacement = copy[head].position - main.bones[head].position;
                float side = branches[i].name == "Serpent poison neck" ? -1f : 1f;
                Vector3 expected = serpent.transform.right * (side * 4.5f) - serpent.transform.forward * 1.5f;
                float maxVariation = Vector3.Distance(main.bones[head].position, main.bones[neck].position) *
                    2f * Mathf.Sin(8f * Mathf.Deg2Rad) + .8f;
                Check(Vector3.Distance(displacement, expected) < maxVariation, clipName + " side head stays near its branch");
                Quaternion rotation = copy[head].rotation * Quaternion.Inverse(main.bones[head].rotation);
                Near(0, Vector3.Distance(copy[jaw].position - copy[head].position,
                    rotation * (main.bones[jaw].position - main.bones[head].position)), clipName + " jaw stays attached to skull");
                string mouthName = side < 0 ? Poison : Frost;
                Near(0, Vector3.Distance(Utils.FindChild(serpent.GetVisual().transform, mouthName).position, copy[jaw].position),
                    clipName + " mouth hurtbox follows animated jaw");
                Near(0, Vector3.Distance(main.bones[torso].position, copy[torso].position), clipName + " neck base stays on body");
            }
            Check(Quaternion.Angle(branches[0].bones[head].rotation, branches[1].bones[head].rotation) > .01f,
                clipName + " side heads have different poses");
            if (clipName == "Rawr") Export(skins, serpent.transform);
            UnityEngine.Object.Destroy(clip);
        }
        Logger.LogInfo("SERPENT_QA rig and native animation samples verified");
        Check((bool)Call(hydra, "CanBreathe", poison) && (bool)Call(hydra, "CanBreathe", frost), "both breaths initially ready");
        serpent.EquipItem(poison);
        Check(serpent.StartAttack(null, false), "native poison attack starts");
        Near(60, (float)(GetTime(data, Poison + "Ready") - Now), "poison deadline saved");
        Check(!(bool)Call(hydra, "CanBreathe", poison) && (bool)Call(hydra, "CanBreathe", frost), "poison does not consume frost cooldown");
        Check(!serpent.StartAttack(null, false), "actual start hook rejects cooldown bypass");
        Call(hydra, "SyncCooldowns");
        Near(0, Time.time - poison.m_lastAttackTime, "native AI cooldown seeded from saved deadline");
        serpent.EquipItem(frost);
        Check(serpent.StartAttack(null, false), "frost available independently");
        Near(60, (float)(GetTime(data, Frost + "Ready") - Now), "frost deadline saved");
        // Exercise the real native hit from a side mouth. No game simulation damage substitute.
        Call(hydra, "LateUpdate");
        Transform mouth = Utils.FindChild(serpent.GetVisual().transform, Frost);
        var victim = UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab("Boar"), mouth.position + Vector3.forward * 8 - Vector3.up * 6, Quaternion.identity).GetComponent<Character>();
        victim.GetComponent<BaseAI>().enabled = false;
        victim.SetMaxHealth(1000); victim.SetHealth(1000);
        victim.m_damageModifiers.m_frost = HitData.DamageModifier.Normal;
        victim.m_damageModifiers.m_poison = HitData.DamageModifier.Normal;
        victim.GetComponent<Rigidbody>().isKinematic = true;
        AccessTools.Field(typeof(MonsterAI), "m_targetCreature").SetValue(serpent.GetComponent<MonsterAI>(), victim);
        Physics.SyncTransforms();
        serpent.OnAttackTrigger();
        Check(victim.GetSEMan().HaveStatusEffect(FrostEffect.GetStableHashCode()), "native frost breath aims down from side mouth and freezes lower victim");
        CheckBreathDamage(victim, FrostEffect, true);
        Check(UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None).Any(x => x.name.StartsWith("vfx_dragon_coldbreath")), "native frost stream emitted");
        SetTime(data, Poison + "Ready", Now - .01);
        serpent.EquipItem(poison);
        Check(serpent.StartAttack(null, false), "poison becomes ready at its own deadline");
        Transform poisonMouth = Utils.FindChild(serpent.GetVisual().transform, Poison);
        victim.transform.position = poisonMouth.position + Vector3.forward * 8 - Vector3.up * 6;
        Physics.SyncTransforms();
        serpent.OnAttackTrigger();
        Check(victim.GetSEMan().HaveStatusEffect(PoisonEffect.GetStableHashCode()), "native Fader breath poisons victim");
        CheckBreathDamage(victim, PoisonEffect, false);
        CheckBreathResistance(victim, FrostEffect, true);
        CheckBreathResistance(victim, PoisonEffect, false);
        CheckBreathOverlap(victim);
        Check(UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None).Any(x => x.name.StartsWith("VampirizmSerpentPoisonStream")), "poison stream emitted");
        ZNetScene.instance.Destroy(victim.gameObject);
        serpent.SetLevel(2);
        Near(max * 4, serpent.GetMaxHealth(), "level change retains double base HP");
        // Save one wounded King and one ordinary serpent, then exercise healthy/dead reloads.
        data.Set("SerpentQA", "wounded");
        ordinary.GetComponent<ZNetView>().GetZDO().Set("SerpentQA", "ordinary");
        ZNet.instance.Save(true);
    }
    void CheckBreathDamage(Character victim, string effectName, bool frost)
    {
        var seman = victim.GetSEMan(); var data = victim.GetComponent<ZNetView>().GetZDO();
        int hash = effectName.GetStableHashCode();
        var effect = seman.GetStatusEffect(hash);
        Near(10, effect.m_ttl, "ten-second duration independent of target HP");
        Near(1000, victim.GetHealth(), "no upfront breath damage");
        Check(!seman.HaveStatusEffect(SEMan.s_statusEffectBurning) && !seman.HaveStatusEffect(SEMan.s_statusEffectSpirit) &&
            !seman.HaveStatusEffect(SEMan.s_statusEffectPoison) && !seman.HaveStatusEffect(SEMan.s_statusEffectFrost), "no extra native damage effects");
        float speed = 1; seman.ApplyStatusEffectSpeedMods(ref speed, Vector3.forward);
        Check(frost ? speed < .2f : Math.Abs(speed - 1) < .01f, "only frost applies native freezing slow");
        seman.Update(data, .5f); Near(1000, victim.GetHealth(), "no damage before first full second");
        seman.Update(data, .5f); Near(993, victim.GetHealth(), "seven HP per second");
        seman.Update(data, 2.25f); seman.Update(data, 3.25f); seman.Update(data, 3.5f);
        Near(930, victim.GetHealth(), "ten ticks total seventy HP across uneven updates");
        Check(!seman.HaveStatusEffect(hash), "effect expires after exactly ten seconds");
        seman.Update(data, 2); Near(930, victim.GetHealth(), "no damage after expiry");
        speed = 1; seman.ApplyStatusEffectSpeedMods(ref speed, Vector3.forward);
        Near(1, speed, "normal movement restored after expiry");
        victim.SetHealth(1000);
    }
    void CheckBreathResistance(Character victim, string effectName, bool frost)
    {
        var seman = victim.GetSEMan(); var data = victim.GetComponent<ZNetView>().GetZDO();
        int hash = effectName.GetStableHashCode();
        if (frost) victim.m_damageModifiers.m_frost = HitData.DamageModifier.Immune;
        else victim.m_damageModifiers.m_poison = HitData.DamageModifier.Immune;
        seman.AddStatusEffect(hash);
        Check(!seman.HaveStatusEffect(hash), "immune targets reject breath status");
        if (frost) victim.m_damageModifiers.m_frost = HitData.DamageModifier.Resistant;
        else victim.m_damageModifiers.m_poison = HitData.DamageModifier.Resistant;
        seman.AddStatusEffect(hash); seman.Update(data, 10);
        Near(965, victim.GetHealth(), "resistance halves breath damage without shortening duration");
        if (frost) victim.m_damageModifiers.m_frost = HitData.DamageModifier.Normal;
        else victim.m_damageModifiers.m_poison = HitData.DamageModifier.Normal;
        victim.SetHealth(1000);
    }
    void CheckBreathOverlap(Character victim)
    {
        var seman = victim.GetSEMan(); var data = victim.GetComponent<ZNetView>().GetZDO();
        int frost = FrostEffect.GetStableHashCode(), poison = PoisonEffect.GetStableHashCode();
        seman.AddStatusEffect(frost); seman.AddStatusEffect(poison);
        seman.Update(data, 5); Near(930, victim.GetHealth(), "both breaths deal damage independently");
        seman.AddStatusEffect(poison, resetTime: true);
        seman.Update(data, 5); Near(860, victim.GetHealth(), "repeat poison refreshes without stacking ticks");
        Check(!seman.HaveStatusEffect(frost) && seman.HaveStatusEffect(poison), "refresh does not extend other breath");
        seman.Update(data, 5); Near(825, victim.GetHealth(), "refreshed poison finishes after ten seconds");
        Check(!seman.HaveStatusEffect(poison), "refreshed poison expires");
        victim.SetHealth(1000);
    }
    void Reload()
    {
        string phase = Environment.GetEnvironmentVariable("VAMPIRIZM_SERPENT_QA_PHASE");
        Check(ZoneSystem.instance.GetGlobalKey(Spawned), "world-wide King flag survives reload");
        var all = (Dictionary<ZDOID, ZDO>)AccessTools.Field(typeof(ZDOMan), "m_objectsByID").GetValue(ZDOMan.instance);
        var records = all.Values.Where(z => z.GetString("SerpentQA") != "").ToArray();
        Check(records.Length == (phase == "dead" ? 1 : 2), "saved serpent records loaded; killed King stays dead");
        var serpents = records.Select(z => {
            var instance = ZNetScene.instance.FindInstance(z);
            var go = instance != null ? instance.gameObject : (GameObject)AccessTools.Method(typeof(ZNetScene), "CreateObject").Invoke(ZNetScene.instance, new object[] { z });
            go.GetComponent<ZNetView>().ClaimOwnership();
            go.GetComponent<MonsterAI>().enabled = false;
            return go.GetComponent<Humanoid>();
        }).ToArray();
        foreach (var serpent in serpents)
        {
            var data = serpent.GetComponent<ZNetView>().GetZDO();
            var hydra = serpent.GetComponent(hydraType);
            if (data.GetString("SerpentQA") == "ordinary")
            {
                serpent.GetComponent<MonsterAI>().Alert();
                Call(hydra, "Alerted"); Call(hydra, "LateUpdate");
                Check(!data.GetBool(Flag) && !serpent.IsBoss(), "saved flag blocks transformation after reload and after King's death");
                Check(!(bool)Call(hydra, "UpdateIntro"), "ordinary serpent has no boss intro after reload");
                var fresh = Spawn(new Vector3(20, 60, 0));
                fresh.GetComponent<MonsterAI>().Alert();
                Check(!fresh.GetComponent<ZNetView>().GetZDO().GetBool(Flag), "newly spawned serpent also cannot transform after reload");
                ZNetScene.instance.Destroy(fresh.gameObject);
                continue;
            }
            Near(serpent.m_health * serpent.GetLevel() * 2, serpent.GetMaxHealth(), "reload retains exactly double HP");
            if (phase == "healthy") Near(serpent.GetMaxHealth(), serpent.GetHealth(), "full health reload retains doubled health");
            else Check(GetTime(data, Poison + "Ready") > 0 && GetTime(data, Frost + "Ready") > 0, "both saved cooldowns survived reload");
            float health = serpent.GetHealth(); Call(hydra, "Alerted");
            Near(health, serpent.GetHealth(), "reload alert never heals");
            Call(hydra, "LateUpdate"); Near(2, serpent.transform.localScale.x, "reload is twice normal size, without growth stacking");
            Check(serpent.IsBoss() && data.Persistent, "bossbar and persistence restored after reload");
            if (phase == "healthy")
            {
                ZDOID kingId = data.m_uid;
                serpent.SetHealth(0);
                Call(hydra, "Regenerate", 1f);
                Near(0, serpent.GetHealth(), "King stays at zero HP before death processing");
                Call(serpent, "CheckDeath");
                if (serpent.m_deathAnimation) serpent.OnDeath();
                // Native destruction is queued until ZDOMan's send step.
                Call(ZDOMan.instance, "SendDestroyed");
                Check(ZDOMan.instance.GetZDO(kingId) == null, "native death removes King's saved record");
                Check(ZoneSystem.instance.GetGlobalKey(Spawned), "killing King does not reset spawn flag");
            }
            else serpent.SetHealth(serpent.GetMaxHealth());
        }
        ZNet.instance.Save(true);
    }
    static void Export(SkinnedMeshRenderer[] skins, Transform root)
    {
        var text = new StringBuilder(); int offset = 1;
        foreach (var renderer in skins)
        {
            var mesh = renderer.sharedMesh;
            var vertices = mesh.vertices; var weights = mesh.boneWeights; var binds = mesh.bindposes;
            var matrices = renderer.bones.Select((bone, i) => bone.localToWorldMatrix * binds[i]).ToArray();
            text.AppendLine("o " + renderer.name.Replace(' ', '_'));
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i]; var w = weights[i];
                var world = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1 +
                    matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                var point = root.InverseTransformPoint(world);
                text.AppendFormat(CultureInfo.InvariantCulture, "v {0} {1} {2}\n", point.x, point.y, point.z);
            }
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                text.AppendFormat("f {0} {1} {2}\n", triangles[i] + offset, triangles[i+1] + offset, triangles[i+2] + offset);
            offset += mesh.vertexCount;
        }
        File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "serpent-rawr.obj"), text.ToString());
    }
    Humanoid Spawn(Vector3 point)
    {
        var serpent = UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab("Serpent"), point, Quaternion.identity).GetComponent<Humanoid>();
        serpent.GiveDefaultItems();
        serpent.GetComponent<MonsterAI>().enabled = false;
        serpent.GetComponent<Rigidbody>().isKinematic = true;
        return serpent;
    }
    static ItemDrop.ItemData Weapon(Humanoid h, string name) => h.GetInventory().GetAllItems().First(x => x.m_dropPrefab != null && x.m_dropPrefab.name == name);
    static object Call(object instance, string name, params object[] args) => AccessTools.Method(instance.GetType(), name).Invoke(instance, args);
    static double Now => ZNet.instance.GetTimeSeconds();
    static double GetTime(ZDO data, string key) => data.GetLong(key) / (double)TimeSpan.TicksPerSecond;
    static void SetTime(ZDO data, string key, double seconds) => data.Set(key, (long)(seconds * TimeSpan.TicksPerSecond));
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Near(float expected, float actual, string message) => Check(Math.Abs(expected - actual) < .02f, message + ": expected " + expected + ", got " + actual);
}
