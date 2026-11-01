using System;
using System.Linq;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Core;

namespace Vampirizm.Networking
{
    internal static class BloodAltarNetwork
    {
        internal static void OnPlayerOperation(BloodAltarInteraction altar, string kind, BloodAltarState offer, ItemDrop.ItemData selected)
        {
            var player = Player.m_localPlayer;
            var controller = VampireController.Local;
            if (player == null || controller == null || offer.Recipient != player.GetPlayerID() || !controller.CanPersist || offer.WorldId != ZNet.instance.GetWorldUID()) return;
            var progression = controller.State.Sacrifices;
            progression.Receipts.TryGetValue(offer.RitualId, out var receipt);
            if (receipt != null && (receipt.Offering.AltarId != offer.AltarId || receipt.Offering.WorldId != offer.WorldId || receipt.Offering.Reward != offer.Reward || receipt.Offering.Stat != offer.Stat || receipt.Offering.Count != offer.Count)) return;
            if (kind == "finish")
            {
                if (receipt?.Outcome == null) return;
                progression.Finish(offer.RitualId); controller.SaveState(); altar.Reply("finished", offer, true); return;
            }
            if (kind == "consume")
            {
                if (offer.Operation == null) return;
                if (progression.RejectedOperations.Contains(offer.Operation)) { altar.Reply("consumed", offer, false); return; }
                bool trophy = offer.Stage == SacrificeStage.Preparing;
                bool done = receipt != null && (trophy ? receipt.TrophyConsumed : receipt.Payments.ContainsKey(offer.Operation ?? ""));
                if (done) { altar.Reply("consumed", offer, true); return; }
                if (receipt?.Outcome != null) return;
                var inventory = player.GetInventory();
                int amount = trophy ? offer.Count : offer.Payment;
                string prefab = trophy ? offer.Trophy : offer.Currency;
                bool valid = controller.CanChange && controller.IsActiveVampire && selected?.m_dropPrefab != null && inventory.ContainsItem(selected) &&
                    Utils.GetPrefabName(selected.m_dropPrefab) == prefab && amount > 0 && selected.m_stack >= amount &&
                    (player.transform.position - altar.transform.position).sqrMagnitude <= Mathf.Pow(Plugin.Instance.AltarSettings.Current.InteractionDistanceM, 2) &&
                    BloodAltarAccess.Check(player, altar.transform.position);
                if (trophy) valid &= selected != null && selected.m_stack == amount && BloodAltarRules.CanOffer(progression, Plugin.Instance.AltarSettings.Current, offer.Trophy, amount);
                else valid &= receipt != null && progression.ActiveRitual == offer.RitualId && receipt.TrophyConsumed && amount <= receipt.Offering.GoldRequired - receipt.Paid;
                if (!valid)
                {
                    progression.RejectedOperations.Add(offer.Operation); controller.SaveState();
                    altar.Reply("consumed", offer, false); return;
                }
                string itemSnapshot = SaveItem(selected);
                if (itemSnapshot.Length > 262144) { progression.RejectedOperations.Add(offer.Operation); controller.SaveState(); altar.Reply("consumed", offer, false); return; }
                if (trophy && !progression.Reserve(offer)) { progression.RejectedOperations.Add(offer.Operation); controller.SaveState(); altar.Reply("consumed", offer, false); return; }
                receipt = progression.Receipts[offer.RitualId];
                inventory.RemoveItem(selected, amount);
                if (trophy) { receipt.TrophyConsumed = true; receipt.TrophyItem = itemSnapshot; }
                else { receipt.Payments.Add(offer.Operation, amount); receipt.PaymentItems.Add(offer.Operation, itemSnapshot); }
                controller.SaveState();
                altar.Reply("consumed", offer, true);
                return;
            }
            if (receipt == null) return;
            if (kind == "grant")
            {
                if (receipt.Outcome == "refunded" || player.IsDead() || !controller.IsActiveVampire) return;
                bool firstGrant = receipt.Outcome != "granted";
                if (!progression.Grant(offer)) return;
                controller.SaveState();
                if (firstGrant) player.Message(MessageHud.MessageType.Center, BloodAltarInteraction.Text("reward", BloodAltarInteraction.RewardText(offer)));
                altar.Reply("delivered", offer, true);
            }
            else if (kind == "refund")
            {
                if (receipt.Outcome == "granted" || player.IsDead()) return;
                int trophies = receipt.TrophyConsumed ? receipt.Offering.Count : 0;
                Return(player, receipt.Offering.Trophy, receipt.TrophyItem, trophies, receipt.TrophiesReturned, n => { receipt.TrophiesReturned = n; controller.SaveState(); });
                int offset = 0;
                foreach (var payment in receipt.Payments.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    receipt.PaymentItems.TryGetValue(payment.Key, out string snapshot);
                    int paymentOffset = offset;
                    Return(player, receipt.Offering.Currency, snapshot, payment.Value, Math.Max(0, receipt.GoldReturned - offset), n => { receipt.GoldReturned = paymentOffset + n; controller.SaveState(); });
                    offset += payment.Value;
                    if (receipt.GoldReturned < offset) break;
                }
                if (receipt.TrophiesReturned != trophies || receipt.GoldReturned != receipt.Paid) return;
                receipt.Outcome = "refunded"; controller.SaveState(); altar.Reply("delivered", offer, true);
            }
        }
        private static string SaveItem(ItemDrop.ItemData item)
        {
            var package = new ZPackage();
            package.Write(110); // Same item schema as the installed Inventory.Save.
            item.Save(package);
            return Convert.ToBase64String(package.GetArray());
        }
        private static void Return(Player player, string id, string snapshot, int total, int returned, Action<int> save)
        {
            GameObject prefab = ObjectDB.instance.GetItemPrefab(id);
            if (prefab == null) return; // missing mod is recoverable when restored
            var inventory = player.GetInventory();
            var item = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
            item.m_dropPrefab = prefab;
            if (snapshot != null)
            {
                var package = new ZPackage(Convert.FromBase64String(snapshot));
                int version = package.ReadInt();
                if (ItemDrop.ItemData.Load(package, item, (global::Version.Item)version) != id.GetStableHashCode()) return;
            }
            item.m_stack = 1; item.m_equipped = false;
            while (returned < total && inventory.CanAddItem(item, 1))
            {
                var batch = item.Clone();
                int amount = Math.Min(total - returned, Math.Max(1, batch.m_shared.m_maxStackSize));
                batch.m_stack = amount;
                bool complete = inventory.AddItem(batch);
                int added = complete ? amount : amount - batch.m_stack;
                if (added > 0) { returned += added; save(returned); }
                if (!complete) break;
            }
        }
    }
}
