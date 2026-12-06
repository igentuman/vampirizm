using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Configuration;
using Vampirizm.Core;
using Vampirizm.Persistence;

[BepInPlugin("com.igentuman.vampirizm.altarqa", "Altar QA", "1.0.0")]
[BepInDependency("com.igentuman.vampirizm")]
// Compiled only by run-blood-altar.sh, never shipped with the mod or loaded by the pure test harness.
public class AltarQA : BaseUnityPlugin
{
    bool done;
    const string Key="com.igentuman.vampirizm.altar.v1";
    void Update()
    {
        if(done) return;
        if(Time.realtimeSinceStartup>120) { done=true; Logger.LogError("ALTAR_QA FAIL: startup timed out"); Application.Quit(2); return; }
        if(ZNetScene.instance==null || ZNet.instance==null || ZoneSystem.instance==null || ObjectDB.instance==null || Time.realtimeSinceStartup<15) return;
        done=true;
        try {
            var scene=ZNetScene.instance;
            var prefab=scene.GetPrefab("blood_altar");
            Check(prefab!=null,"altar registered");
            Check(prefab.GetComponent<CraftingStation>()==null,"no inherited crafting station");
            Check(prefab.GetComponentsInChildren<EffectArea>(true).Length==0,"no inherited station volumes");
            Check(prefab.GetComponentsInChildren<CircleProjector>(true).Length==0,"no inherited crafting radius projector");
            Check(!prefab.GetComponentsInChildren<Collider>(true).Any(c=>c.isTrigger),"no inherited station triggers");
            Check(prefab.GetComponentsInChildren<MeshCollider>(true).Length>0 && prefab.GetComponentsInChildren<BoxCollider>(true).Length>0,"mesh collision and placement sole preserved");
            foreach(var sound in new[]{"sfx_greydwarf_shaman_heal","sfx_perfectblock","sfx_staffthunderblood_thunder"}) {
                Check(scene.GetPrefab(sound)!=null,"installed sound "+sound);
            }
            var config=BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.DefaultYaml);
            Check(config.Recipes.Count==61,"61 validated default recipes");
            foreach(var id in new[]{"TrophyHatchling","TrophyForestTroll","TrophyDraugrFem"}) {
                foreach(var source in scene.m_prefabs.Where(p=>p!=null && p.GetComponent<CharacterDrop>()!=null)) {
                    if(source.GetComponent<CharacterDrop>().m_drops.Any(d=>d.m_prefab!=null && d.m_prefab.name==id)) Logger.LogInfo("QA source "+id+" -> "+source.name+" boss="+(source.GetComponent<Character>()!=null && source.GetComponent<Character>().IsBoss()));
                }
            }
            string phase=Environment.GetEnvironmentVariable("VAMPIRIZM_ALTAR_QA_PHASE");
            if(phase=="gameplay") { Gameplay(prefab); Application.Quit(0); return; }
            if(phase=="create") {
                foreach(var stage in new[]{SacrificeStage.AwaitingGold,SacrificeStage.AwaitingBlood,SacrificeStage.RitualPlaying,SacrificeStage.RewardPending,SacrificeStage.Preparing}) {
                    var go=UnityEngine.Object.Instantiate(prefab,new Vector3(0,30,(int)stage*2),Quaternion.identity);
                    var view=go.GetComponent<ZNetView>(); Check(view!=null && view.IsValid(),"spawn network altar "+stage);
                    var s=new BloodAltarState {
                        RitualId=Guid.NewGuid().ToString("N"),WorldId=ZNet.instance.GetWorldUID(),AltarId=view.GetZDO().m_uid.ToString(),Recipient=3456,RecipientName="QA",
                        Trophy="TrophyBoar",CountKey="TrophyBoar",Count=4,Currency="Coins",GoldRequired=200,GoldPaid=stage==SacrificeStage.AwaitingGold ? 50 : stage==SacrificeStage.Preparing ? 0 : 200,
                        Stat="run_speed_percent",Reward=.8f,ConfigurationRevision="QA",Stage=stage,Ritual=config.Ritual,StartedAt=ZNet.instance.GetTimeSeconds()+3600
                    };
                    if(stage==SacrificeStage.Preparing) s.Operation=Guid.NewGuid().ToString("N");
                    view.GetZDO().Set(Key,s.Serialize());
                    scene.Destroy(go);
                }
                var records=Records(); Check(records.Count==5,"five destruction recoveries registered");
                Check(records.Count(s=>s.Stage==SacrificeStage.Refunding)==2,"uncommitted escrow becomes refunds");
                Check(records.Any(s=>s.Stage==SacrificeStage.Refunding && s.GoldPaid==50),"partial gold retained");
                Check(records.Any(s=>s.Stage==SacrificeStage.RitualPlaying) && records.Any(s=>s.Stage==SacrificeStage.RewardPending),"committed rewards stay committed");
                Check(records.Any(s=>s.Stage==SacrificeStage.Preparing && s.Operation!=null),"in-flight consumption retained for reconciliation");
                ZNet.instance.Save(true);
                Logger.LogInfo("ALTAR_QA PASS: create, destruction recovery and world save");
            } else {
                var records=Records(); Check(records.Count==5,"five recovery records restored from world save");
                Check(records.Count(s=>s.Stage==SacrificeStage.Refunding)==2 && records.Any(s=>s.GoldPaid==50),"restored partial and full escrow");
                Check(records.Any(s=>s.Stage==SacrificeStage.RitualPlaying) && records.Any(s=>s.Stage==SacrificeStage.RewardPending),"restored committed rewards without second sacrifice");
                Check(records.Any(s=>s.Stage==SacrificeStage.Preparing && s.Operation!=null),"restored pending consume operation");
                Logger.LogInfo("ALTAR_QA PASS: world reload");
            }
            Application.Quit(0);
        } catch(Exception ex) { Logger.LogError("ALTAR_QA FAIL: "+ex); Application.Quit(3); }
    }
    void Gameplay(GameObject prefab) {
        var scene=ZNetScene.instance;
        var playerPrefab=scene.GetPrefab("Player"); Check(playerPrefab!=null,"player prefab available for runtime interaction test");
        var point=new Vector3(25,30,25);
        var player=UnityEngine.Object.Instantiate(playerPrefab,point+Vector3.forward,Quaternion.identity).GetComponent<Player>();
        player.SetPlayerID(12345,"QA vampire"); player.SetLocalPlayer();
        player.m_customData[VampireSaveData.Key]=VampireSaveData.Serialize(new VampireState(true,25));
        var type=typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Core.VampireController");
        var controller=player.GetComponent(type);
        AccessTools.Method(type,"LoadState").Invoke(controller,null);
        AccessTools.Method(type,"SaveState").Invoke(controller,null);
        var state=(VampireState)AccessTools.Property(type,"State").GetValue(controller,null);
        Check(state.IsVampire,"loaded living local vampire");
        RitualAnimation(player);
        var go=UnityEngine.Object.Instantiate(prefab,point,Quaternion.identity);
        var altar=go.GetComponent<Interactable>(); var view=go.GetComponent<ZNetView>();
        var altarType=typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Building.BloodAltarInteraction");
        var altarComponent=go.GetComponent(altarType);
        var inventory=player.GetInventory();
        inventory.AddItem(ObjectDB.instance.GetItemPrefab("TrophyBoar"),5);
        var trophy=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="TrophyBoar");
        altar.UseItem(player,trophy);
        var s=BloodAltarState.Read(view.GetZDO().GetString(Key));
        Check(s!=null && s.Stage==SacrificeStage.AwaitingGold && s.Count==5 && !inventory.ContainsItem(trophy),"actual trophy use consumes whole stack and awaits gold");
        inventory.AddItem(ObjectDB.instance.GetItemPrefab("Coins"),100);
        var coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins"); altar.UseItem(player,coins);
        s=BloodAltarState.Read(view.GetZDO().GetString(Key));
        Check(s.GoldPaid==100 && s.Stage==SacrificeStage.AwaitingGold,"actual partial gold payment");
        var helper=UnityEngine.Object.Instantiate(playerPrefab,point+Vector3.left,Quaternion.identity).GetComponent<Player>();
        helper.SetPlayerID(54321,"QA helper"); helper.GetComponent<ZNetView>().GetZDO().Set("com.igentuman.vampirizm.vampire",true);
        var request=new ZPackage(); request.Write("gold"); request.Write(helper.GetZDOID()); request.Write(s.Revision); request.Write(s.RitualId); request.Write(Guid.NewGuid().ToString("N")); request.Write("Coins"); request.Write(50);
        view.InvokeRPC("Vampirizm_AltarV1",request);
        Check(BloodAltarState.Read(view.GetZDO().GetString(Key)).GoldPaid==100,"helper payment rejected by actual owner RPC");
        var early=UnityEngine.Object.Instantiate(scene.GetPrefab("Boar"),point+Vector3.right*.5f,Quaternion.identity).GetComponent<Character>();
        Kill(early,player);
        Check(BloodAltarState.Read(view.GetZDO().GetString(Key)).Stage==SacrificeStage.AwaitingGold,"early donor death does not count");
        inventory.AddItem(ObjectDB.instance.GetItemPrefab("Coins"),250);
        coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins"); altar.UseItem(player,coins);
        s=BloodAltarState.Read(view.GetZDO().GetString(Key));
        Check(s.Stage==SacrificeStage.AwaitingBlood && s.GoldPaid==250 && coins.m_stack==100,"excess coin stack charges only remaining price");
        var helperDonor=UnityEngine.Object.Instantiate(scene.GetPrefab("Boar"),point+Vector3.right*.5f,Quaternion.identity).GetComponent<Character>();
        AccessTools.Method(altarType,"ArmDonors").Invoke(altarComponent,null); Kill(helperDonor,helper);
        Check(BloodAltarState.Read(view.GetZDO().GetString(Key)).Stage==SacrificeStage.AwaitingBlood,"helper kill cannot satisfy recipient ritual");

        var plugin = AccessTools.Property(typeof(Vampirizm.Plugin), "Instance").GetValue(null, null);
        var settings = AccessTools.Property(plugin.GetType(), "AltarSettings").GetValue(plugin, null);
        var policy = ((BloodAltarConfig)AccessTools.Property(settings.GetType(), "Current").GetValue(settings, null)).BloodSacrifice;
        bool originalAllowTamed = policy.AllowTamed;
        var excludedDonor = UnityEngine.Object.Instantiate(scene.GetPrefab("Boar"), point + Vector3.right * .5f, Quaternion.identity).GetComponent<Character>();
        excludedDonor.SetTamed(true);
        Check(excludedDonor.IsTamed(), "boar is tamed before checking altar eligibility");
        policy.AllowTamed = false;
        AccessTools.Method(altarType, "ArmDonors").Invoke(altarComponent, null);
        Kill(excludedDonor, player);
        Check(BloodAltarState.Read(view.GetZDO().GetString(Key)).Stage == SacrificeStage.AwaitingBlood,
            "allow_tamed false excludes a tamed donor");

        var donor=UnityEngine.Object.Instantiate(scene.GetPrefab("Boar"),point+Vector3.right*.5f,Quaternion.identity).GetComponent<Character>();
        donor.SetTamed(true);
        policy.AllowTamed = true;
        var donorRegistry = typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Feeding.DonorRegistry");
        Check(donor.IsTamed() && !(bool)AccessTools.Method(donorRegistry, "CanFeed").Invoke(null, new object[] { donor }),
            "a tamed donor remains ineligible for regular feeding");
        AccessTools.Method(altarType,"ArmDonors").Invoke(altarComponent,null); Kill(donor,player);
        policy.AllowTamed = originalAllowTamed;
        s=BloodAltarState.Read(view.GetZDO().GetString(Key));
        Check(s.Stage==SacrificeStage.RitualPlaying && s.Victim!=null,"allow_tamed true commits the batch on a tamed donor kill");
        Check(s.StartedAt>ZNet.instance.GetTimeSeconds(),"donor kill schedules the ritual after the one-second buildup");
        AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        Check(state.Sacrifices.Completed("TrophyBoar")==0,"buildup cannot grant the reward early");
        s.StartedAt=ZNet.instance.GetTimeSeconds()-4.5; view.GetZDO().Set(Key,s.Serialize());
        AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        Check(state.Sacrifices.Completed("TrophyBoar")==5 && Math.Abs(state.Sacrifices.Bonus("run_speed_percent")-1)<.0001,"owner grant writes numeric reward and completed count");
        AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        s=BloodAltarState.Read(view.GetZDO().GetString(Key));
        Check(s!=null && s.Stage==SacrificeStage.Complete,"altar remains occupied during the final settling phase after reward acknowledgement");
        s.StartedAt=ZNet.instance.GetTimeSeconds()-10; view.GetZDO().Set(Key,s.Serialize());
        AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        Check(string.IsNullOrEmpty(view.GetZDO().GetString(Key)) && state.Sacrifices.ActiveRitual==null,"grant acknowledgement returns altar to ready");
        inventory.AddItem(ObjectDB.instance.GetItemPrefab("TrophyDeer"),3);
        trophy=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="TrophyDeer"); trophy.m_customData["qa_metadata"]="retained";
        altar.UseItem(player,trophy); coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins"); altar.UseItem(player,coins);
        s=BloodAltarState.Read(view.GetZDO().GetString(Key)); Check(s.GoldPaid==100,"second offering retains partial payment");
        altar.Interact(player,false,true); AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null); AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        trophy=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="TrophyDeer"); coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins");
        Check(trophy.m_stack==3 && trophy.m_customData["qa_metadata"]=="retained" && coins.m_stack==100,"actual cancellation returns trophies with metadata and exact gold");
        Check(state.Sacrifices.Completed("TrophyDeer")==0 && state.Sacrifices.ActiveRitual==null,"refund releases reservation without earning reward");
        Check(VampireSaveData.Read(player.m_customData,out state)==SaveReadResult.Loaded && state.Sacrifices.Completed("TrophyBoar")==5,"runtime character record roundtrips earned progress");
        state=(VampireState)AccessTools.Property(type,"State").GetValue(controller,null);
        // A full inventory permits only a prefix of a coin return. Confirm the exact prefix is
        // receipted and the remaining trophy/coin escrow resumes without duplicating that prefix.
        altar.UseItem(player,trophy);
        coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins"); altar.UseItem(player,coins);
        s=BloodAltarState.Read(view.GetZDO().GetString(Key)); string refundRitual=s.RitualId;
        inventory.AddItem(ObjectDB.instance.GetItemPrefab("Coins"),999);
        coins=inventory.GetAllItems().First(i=>i.m_dropPrefab.name=="Coins"); coins.m_stack=coins.m_shared.m_maxStackSize-20;
        while(inventory.HaveEmptySlot()) inventory.AddItem(ObjectDB.instance.GetItemPrefab("Wood"),50);
        altar.Interact(player,false,true); AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        var receipt=state.Sacrifices.Receipts[refundRitual];
        Check(receipt.GoldReturned==20 && receipt.TrophiesReturned==0 && receipt.Outcome==null,"full inventory persists exact partially inserted refund prefix");
        foreach(var wood in inventory.GetAllItems().Where(i=>i.m_dropPrefab.name=="Wood").Take(2).ToList()) inventory.RemoveItem(wood);
        AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null); AccessTools.Method(altarType,"TickOwner").Invoke(altarComponent,null);
        Check(receipt.GoldReturned==100 && receipt.TrophiesReturned==3 && receipt.Outcome=="refunded" && state.Sacrifices.ActiveRitual==null,"refund resumes remaining escrow once after space is available");
                StatChecks(player,controller,type,state,point);
        Logger.LogInfo("ALTAR_QA PASS: gameplay item payments, donor attribution, grants, refunds and stat composition");
        Player.m_localPlayer=null;
    }
    void StatChecks(Player player,Component controller,Type controllerType,VampireState state,Vector3 point) {
        state=(VampireState)AccessTools.Property(controllerType,"State").GetValue(controller,null);
        var seman=player.GetSEMan();
        state.Sacrifices.Bonuses["resist_poison_percent"]=10;
        AccessTools.Method(controllerType,"SaveState").Invoke(controller,null);
        var mead=ScriptableObject.CreateInstance<SE_Stats>(); mead.name="QA poison resistance"; mead.m_ttl=60;
        mead.m_mods.Add(new HitData.DamageModPair { m_type=HitData.DamageType.Poison,m_modifier=HitData.DamageModifier.Resistant });
        var active=seman.AddStatusEffect(mead);
        var poison=new HitData(); poison.m_damage.m_poison=100; poison.m_point=player.transform.position;
        player.Damage(poison);
        var poisonEffect=seman.GetStatusEffect(SEMan.s_statusEffectPoison);
        float remaining=(float)AccessTools.Field(typeof(SE_Poison),"m_damageLeft").GetValue(poisonEffect);
        Check(Math.Abs(remaining-40)<.001,"actual poison hit stacks 50-percent status resistance plus 10 altar points");
        seman.RemoveStatusEffect(active,true); seman.RemoveStatusEffect(poisonEffect,true);
        player.Damage(poison);
        poisonEffect=seman.GetStatusEffect(SEMan.s_statusEffectPoison);
        remaining=(float)AccessTools.Field(typeof(SE_Poison),"m_damageLeft").GetValue(poisonEffect);
        Check(Math.Abs(remaining-90)<.001,"expiring status protection preserves altar poison resistance without accumulating it");
        seman.RemoveStatusEffect(poisonEffect,true);
        var donor=UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab("Boar"),point+Vector3.right,Quaternion.identity).GetComponent<Character>();
        donor.SetMaxHealth(1000); donor.SetHealth(1000);
        var hit=new HitData(); hit.m_damage.m_blunt=100; hit.m_attacker=player.GetZDOID(); hit.m_point=donor.transform.position;
        donor.Damage(hit); float normalDamage=1000-donor.GetHealth(); donor.SetHealth(1000);
        state.Sacrifices.Bonuses["damage_blunt_percent"]=25;
        AccessTools.Method(controllerType,"SaveState").Invoke(controller,null);
        donor.Damage(hit); float one=1000-donor.GetHealth(); donor.Damage(hit); float two=1000-donor.GetHealth()-one;
        Check(Math.Abs(one-normalDamage*1.25f)<.001 && Math.Abs(two-one)<.001 && hit.m_damage.m_blunt==100,"actual outgoing typed hits scale once without mutating reused source hits");
        state.Sacrifices.Bonuses["parry_bonus_percent"]=25;
        float block=100; seman.ModifyTimedBlockBonus(ref block); Check(Math.Abs(block-125)<.001,"timed-parry composition scales calculated block power");
        state.Sacrifices.Bonuses["jump_height_percent"]=44;
        var jump=new Vector3(2,10,3); seman.ApplyStatusEffectJumpMods(ref jump);
        Check(Math.Abs(jump.y-12)<.001 && jump.x==2 && jump.z==3,"actual jump hook uses square-root height scaling and preserves horizontal velocity");
        state.Sacrifices.Bonuses["run_speed_percent"]=0;
        float baseline=(float)AccessTools.Method(typeof(Player),"GetRunSpeedFactor").Invoke(player,null);
        state.Sacrifices.Bonuses["run_speed_percent"]=10;
        float boosted=(float)AccessTools.Method(typeof(Player),"GetRunSpeedFactor").Invoke(player,null);
        Check(Math.Abs(boosted-baseline*1.1f)<.001,"actual running hook composes earned speed with normal calculation");
    }
    void RitualAnimation(Player player) {
        var animator=player.GetComponentInChildren<Animator>();
        Check(animator!=null,"recipient animator available");
        var type=typeof(Vampirizm.Plugin).Assembly.GetType("Vampirizm.Building.BloodAltarRitualAnimation");
        var animation=Activator.CreateInstance(type,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new object[]{animator},null);
        try {
            var clip=(AnimationClip)AccessTools.Field(type,"_clip").GetValue(animation);
            Check(clip!=null && clip.events.Length==0,"native power clip cloned without gameplay events");
            var ritual=BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.DefaultYaml).Ritual;
            var bones=animator.GetComponentsInChildren<Transform>(true);
            var rotations=bones.Select(b=>b.localRotation).ToArray();
            var positions=bones.Select(b=>b.localPosition).ToArray();
            var scales=bones.Select(b=>b.localScale).ToArray();
            var rootPosition=player.transform.position; var rootRotation=player.transform.rotation;
            player.GetGuardianPowerHUD(out var powerBefore,out var cooldownBefore);
            var apply=AccessTools.Method(type,"Apply"); var restore=AccessTools.Method(type,"Restore");
            apply.Invoke(animation,new object[]{ritual.ChargeSeconds*.5f,ritual});
            Check(bones.Select((b,i)=>Quaternion.Angle(b.localRotation,rotations[i])).All(a=>a<.01f),"gesture waits for lift phase");
            apply.Invoke(animation,new object[]{ritual.ChargeSeconds+ritual.LiftSeconds,ritual});
            Check(bones.Select((b,i)=>Quaternion.Angle(b.localRotation,rotations[i])).Any(a=>a>1f),"native power gesture changes skeleton pose during lift");
            Check(bones.Select((b,i)=>(b.localPosition-positions[i]).sqrMagnitude).All(d=>d<.000001f) &&
                bones.Select((b,i)=>(b.localScale-scales[i]).sqrMagnitude).All(d=>d<.000001f),"gesture preserves rig translations and scales");
            Check((player.transform.position-rootPosition).sqrMagnitude<.000001f && Quaternion.Angle(player.transform.rotation,rootRotation)<.01f,"gesture leaves player root grounded");
            player.GetGuardianPowerHUD(out var powerAfter,out var cooldownAfter);
            Check(powerBefore==powerAfter && cooldownBefore==cooldownAfter,"gesture leaves Forsaken Power and cooldown unchanged");
            var held=bones.Select(b=>b.localRotation).ToArray();
            apply.Invoke(animation,new object[]{ritual.StrikeAt-.01f,ritual});
            Check(bones.Select((b,i)=>Quaternion.Angle(b.localRotation,held[i])).All(a=>a<.01f),"late observer receives the same suspended power pose");
            restore.Invoke(animation,null);
            Check(bones.Select((b,i)=>Quaternion.Angle(b.localRotation,rotations[i])).All(a=>a<.01f),"cancellation restores underlying pose");
            apply.Invoke(animation,new object[]{ritual.Duration,ritual});
            Check(bones.Select((b,i)=>Quaternion.Angle(b.localRotation,rotations[i])).All(a=>a<.01f),"gesture releases pose after settling");
        } finally { AccessTools.Method(type,"Destroy").Invoke(animation,null); }
    }
    void Kill(Character victim,Player killer) {
        var hit=new HitData(); hit.m_damage.m_blunt=10000; hit.m_attacker=killer.GetZDOID(); hit.m_point=victim.transform.position; hit.m_hitType=HitData.HitType.PlayerHit;
        victim.Damage(hit); Check(victim.GetHealth()<=0,"donor receives real fatal damage");
    }
    List<BloodAltarState> Records() {
        var all=(Dictionary<ZDOID,ZDO>)AccessTools.Field(typeof(ZDOMan),"m_objectsByID").GetValue(ZDOMan.instance);
        return all.Values.Where(z=>z.GetPrefab()=="vampirizm_altar_recovery".GetStableHashCode()).Select(z=>BloodAltarState.Read(z.GetString(Key))).ToList();
    }
    void Check(bool valid,string name) { if(!valid) throw new Exception(name); Logger.LogInfo("ALTAR_QA check: "+name); }
}
