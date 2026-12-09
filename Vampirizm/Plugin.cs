using BepInEx;
using HarmonyLib;
using Jotunn.Utils;
using System;
using System.Linq;
using System.Reflection;
using Vampirizm.Combat;
using Vampirizm.Commands;
using Vampirizm.Configuration;
using Vampirizm.Controls;
using Vampirizm.Feeding;
using Vampirizm.Items;
using Vampirizm.Localization;
using Vampirizm.Skills;

namespace Vampirizm
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid, "2.30.2")]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.igentuman.vampirizm";
        public const string PluginName = "Vampirizm";
        public const string PluginVersion = "1.0.1";
        internal static Plugin Instance { get; private set; }
        internal VampireConfig Settings { get; private set; }
        internal BloodAltarConfigurationService AltarSettings { get; private set; }
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Settings = new VampireConfig(Config);
            AltarSettings = new BloodAltarConfigurationService();
            AltarSettings.Load(System.IO.Path.Combine(BepInEx.Paths.ConfigPath, PluginGuid + ".blood_altar.yaml"));
            Networking.BloodAltarConfigurationSync.Register();
            Jotunn.Managers.PrefabManager.OnPrefabsRegistered += AltarSettings.ResolvePrefabs;
            Jotunn.Managers.ItemManager.OnItemsRegistered += AltarSettings.ResolvePrefabs;
            BloodItemRegistry.Initialize(Settings.BloodItems, Settings.AllowMeads);
            SilverRegistry.Initialize(Settings.SilverItems, Settings.SilverContactItems);
            DonorRegistry.Initialize(Settings.Donors, Settings.NeverDonors, Settings.NoHoldDonors);
            FriendlyRegistry.Initialize(Settings.FriendlyCreatures);
            VampireLocalization.Register();
            VampirismSkill.Register();
            VampireRune.Register();
            BloodyStew.Register();
            BloodyWine.Register();
            BloodEssences.Register();
            VampireFoods.Register();
            VampireOrb.Register();
            Building.Coffins.Register();
            Building.BloodBath.Register();
            Building.HeartOfDarkness.Register();
            Building.TrophyStand.Register();
            Building.BloodAltar.Register();
            Hunts.BloodHuntServer.RegisterPrefab();
            Hunts.BloodHuntClient.RegisterLocalization();
            Abilities.Orb.SwarmBatPrefab.Register();
            Audio.SerpentSounds.Register();
            Creatures.SerpentHalloween.Register();
            VampireCommand.Register();
            VampireInput.Register(Config);
            _harmony = new Harmony(PluginGuid);
            // Patch classes independently: a stale game method signature must not prevent
            // unrelated systems (food, HUD, persistence) from being installed.
            foreach (Type patchType in typeof(Plugin).Assembly.GetTypes()
                .Where(type => type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0))
            {
                try
                {
                    _harmony.CreateClassProcessor(patchType).Patch();
                }
                catch (Exception exception)
                {
                    Logger.LogError($"Failed to install Harmony patches from {patchType.FullName}: {exception}");
                }
            }
            Logger.LogInfo($"{PluginName} {PluginVersion} loaded; Valheim {(global::Version.GetVersionString())}");
        }

        internal static void Warn(string message) => Instance?.Logger.LogWarning(message);
        internal static void LogInfo(string message) => Instance?.Logger.LogInfo(message);

        internal static void SaveControlSettings()
        {
            try
            {
                Instance?.Config.Save();
            }
            catch (Exception exception)
            {
                Warn($"Could not save ability controls: {exception}");
            }
        }

        private void OnDestroy()
        {
            Jotunn.Managers.PrefabManager.OnPrefabsRegistered -= AltarSettings.ResolvePrefabs;
            Jotunn.Managers.ItemManager.OnItemsRegistered -= AltarSettings.ResolvePrefabs;
            _harmony?.UnpatchSelf();
            Audio.SerpentSounds.Clear();
            Audio.EmbeddedSounds.Clear();
            Creatures.SerpentHalloween.Clear();
            foreach (var controller in UnityEngine.Object.FindObjectsByType<Core.VampireController>(UnityEngine.FindObjectsSortMode.None))
            {
                Building.BloodAltarRitualEffect.Cancel(controller.GetComponent<Player>());
                controller.BloodRage?.End();
                controller.Invisibility?.End(false);
            }
            Effects.BloodRageEffect.Clear();
            Instance = null;
        }
    }
}
