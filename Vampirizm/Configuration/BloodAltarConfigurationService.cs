using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Vampirizm.Configuration
{
    internal sealed class BloodAltarConfigurationService
    {
        private BloodAltarConfig _local;
        private string _localYaml;
        internal BloodAltarConfig Current { get; private set; }
        internal string Snapshot { get; private set; }
        internal string Revision { get; private set; }
        private readonly HashSet<string> _available = new HashSet<string>(StringComparer.Ordinal);
        private ObjectDB _resolvedDb;
        private ZNetScene _resolvedScene;
        private bool _resolved;
        internal bool IsRecipeAvailable(string id)
        {
            if (!_resolved || _resolvedDb != ObjectDB.instance || _resolvedScene != ZNetScene.instance) ResolvePrefabs();
            return _available.Contains(id);
        }
        internal void Load(string file)
        {
            _localYaml = BloodAltarConfigLoader.DefaultYaml;
            try
            {
                if (!File.Exists(file))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
                    using var writer = new StreamWriter(stream);
                    writer.Write(_localYaml);
                }
                else
                {
                    if (new FileInfo(file).Length > BloodAltarConfigLoader.MaxYamlBytes) throw new InvalidDataException("YAML exceeds 256 KiB.");
                    string yaml = File.ReadAllText(file);
                    BloodAltarConfigLoader.Parse(yaml);
                    _localYaml = yaml;
                }
            }
            catch (Exception ex) { Plugin.Warn("Blood altar YAML preserved; using defaults: " + ex.Message); }
            _local = BloodAltarConfigLoader.Parse(_localYaml);
            RestoreLocal();
        }
        internal void ApplyServerSnapshot(string yaml)
        {
            Current = BloodAltarConfigLoader.Parse(yaml);
            SetSnapshot(yaml);
            ResolvePrefabs();
        }
        internal void RestoreLocal() { Current = _local; SetSnapshot(_localYaml); ResolvePrefabs(); }
        private void SetSnapshot(string yaml)
        {
            Snapshot = yaml;
            using var sha = SHA256.Create();
            Revision = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(yaml))).Replace("-", "");
        }
        internal void ResolvePrefabs()
        {
            _available.Clear();
            _resolved = false;
            if (Current == null || ObjectDB.instance == null || ZNetScene.instance == null) return;
            ItemDrop currency = Item(Current.CurrencyPrefab);
            if (currency == null) { Plugin.Warn("Blood altar currency is unavailable; offerings disabled."); return; }
            _resolvedDb = ObjectDB.instance; _resolvedScene = ZNetScene.instance; _resolved = true;
            var bossTrophies = new HashSet<string>(Current.ExcludedTrophies, StringComparer.Ordinal);
            var knownSources = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
            {
                var character = prefab != null ? prefab.GetComponent<Character>() : null;
                var drops = prefab != null ? prefab.GetComponent<CharacterDrop>() : null;
                if (character == null || drops == null) continue;
                foreach (var drop in drops.m_drops)
                {
                    if (drop.m_prefab == null) continue;
                    string id = Utils.GetPrefabName(drop.m_prefab);
                    knownSources.Add(id);
                    if (character.IsBoss()) bossTrophies.Add(id);
                }
            }
            foreach (string id in Current.Recipes.Keys)
            {
                var item = Item(id);
                if (item == null) { Plugin.Warn("Blood altar optional trophy unavailable: " + id); continue; }
                string reason = item.m_itemData.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Trophy ? "item is not a trophy" :
                    bossTrophies.Contains(id) ? "boss drop" : !knownSources.Contains(id) ? "unverified drop source" : null;
                if (reason != null) { Plugin.Warn("Blood altar trophy disabled (" + reason + "): " + id); continue; }
                _available.Add(id);
            }
            Plugin.LogInfo($"Blood altar recipes enabled: {_available.Count}/{Current.Recipes.Count}.");
            foreach (GameObject prefab in ObjectDB.instance.m_items)
            {
                var item = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (item == null || item.m_itemData.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Trophy) continue;
                string id = Utils.GetPrefabName(prefab);
                if (!bossTrophies.Contains(id) && !Current.Recipes.ContainsKey(id)) Plugin.Warn("Blood altar uncovered non-boss trophy (add an explicit recipe): " + id);
            }
        }
        private static ItemDrop Item(string id) => ObjectDB.instance.GetItemPrefab(id)?.GetComponent<ItemDrop>();
    }
}
