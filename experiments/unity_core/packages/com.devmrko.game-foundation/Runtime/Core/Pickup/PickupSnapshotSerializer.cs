using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Snapshot & atomic Restore validator/serializer for ItemPickupCoordinator.
    /// </summary>
    internal static class PickupSnapshotSerializer
    {
        public static Dictionary<string, object> Serialize(
            PickupRuleConfig config,
            List<string> holderOrder,
            Dictionary<string, PickupHolderState> holders,
            List<string> boxOrder,
            Dictionary<string, PickupBoxState> boxes,
            HashSet<string> processedRequests)
        {
            var playersList = new List<object>(holderOrder.Count);
            for (var i = 0; i < holderOrder.Count; i++)
            {
                var h = holders[holderOrder[i]];
                playersList.Add(new Dictionary<string, object>
                {
                    ["id"] = h.Id, ["x"] = h.X, ["item"] = h.Item, ["pending_item"] = h.PendingItem,
                    ["opening_remaining"] = h.OpeningRemaining, ["can_sense_pickups"] = h.CanSensePickups, ["sense_range"] = h.SenseRange
                });
            }

            var boxesList = new List<object>(boxOrder.Count);
            for (var i = 0; i < boxOrder.Count; i++)
            {
                var b = boxes[boxOrder[i]];
                boxesList.Add(new Dictionary<string, object>
                {
                    ["id"] = b.Id, ["x"] = b.X, ["loot"] = b.Loot, ["ready_in"] = b.ReadyIn,
                    ["respawn_queue"] = new List<string>(b.RespawnQueue)
                });
            }

            var polarities = new Dictionary<string, object>();
            foreach (var kv in config.ItemPolarities) polarities[kv.Key] = kv.Value;

            return new Dictionary<string, object>
            {
                ["config"] = new Dictionary<string, object>
                {
                    ["box_open_seconds"] = config.BoxOpenSeconds,
                    ["box_respawn_seconds"] = config.BoxRespawnSeconds,
                    ["tie_epsilon"] = config.TieEpsilon,
                    ["item_polarities"] = polarities
                },
                ["players"] = playersList,
                ["boxes"] = boxesList,
                ["processed_requests"] = new List<string>(processedRequests)
            };
        }

        public static string Deserialize(
            Dictionary<string, object> data,
            out PickupRuleConfig newConfig,
            out List<string> newHolderOrder,
            out Dictionary<string, PickupHolderState> newHolders,
            out List<string> newBoxOrder,
            out Dictionary<string, PickupBoxState> newBoxes,
            out HashSet<string> newProcessed)
        {
            newConfig = null;
            newHolderOrder = new List<string>();
            newHolders = new Dictionary<string, PickupHolderState>();
            newBoxOrder = new List<string>();
            newBoxes = new Dictionary<string, PickupBoxState>();
            newProcessed = new HashSet<string>();

            if (data == null) return "복원 데이터가 비어 있습니다.";
            if (!data.TryGetValue("config", out var rawCfg) || !(rawCfg is Dictionary<string, object> cfgDict))
                return "설정이 올바르지 않습니다.";
            if (!ItemPickupCoordinator.TryGetDouble(cfgDict, "box_open_seconds", out var openSec)
                || !ItemPickupCoordinator.TryGetDouble(cfgDict, "box_respawn_seconds", out var respawnSec)
                || !ItemPickupCoordinator.TryGetDouble(cfgDict, "tie_epsilon", out var tieEps))
                return "설정 수치가 올바르지 않습니다.";

            newConfig = new PickupRuleConfig { BoxOpenSeconds = openSec, BoxRespawnSeconds = respawnSec, TieEpsilon = tieEps };
            if (cfgDict.TryGetValue("item_polarities", out var rawPol) && rawPol is Dictionary<string, object> polDict)
            {
                foreach (var kv in polDict)
                {
                    if (!(kv.Value is string polVal)) return "아이템 극성 설정이 올바르지 않습니다.";
                    newConfig.ItemPolarities[kv.Key] = polVal;
                }
            }
            var cfgErr = newConfig.Validate();
            if (!string.IsNullOrEmpty(cfgErr)) return cfgErr;

            if (!data.TryGetValue("players", out var rawPlayers) || !(rawPlayers is List<object> playerEntries))
                return "플레이어 상태가 올바르지 않습니다.";
            for (var i = 0; i < playerEntries.Count; i++)
            {
                if (!(playerEntries[i] is Dictionary<string, object> p)
                    || !GameSession.TryGetString(p, "id", out var id) || string.IsNullOrEmpty(id) || newHolders.ContainsKey(id)
                    || !ItemPickupCoordinator.TryGetDouble(p, "x", out var x)
                    || !GameSession.TryGetString(p, "item", out var item)
                    || !GameSession.TryGetString(p, "pending_item", out var pendingItem)
                    || !ItemPickupCoordinator.TryGetDouble(p, "opening_remaining", out var opening) || opening < 0.0
                    || !ItemPickupCoordinator.TryGetBool(p, "can_sense_pickups", out var canSense)
                    || !ItemPickupCoordinator.TryGetDouble(p, "sense_range", out var senseRange) || senseRange < 0.0)
                    return "플레이어 항목이 올바르지 않습니다.";
                newHolders[id] = new PickupHolderState
                {
                    Id = id, X = x, Item = item, PendingItem = pendingItem,
                    OpeningRemaining = opening, CanSensePickups = canSense, SenseRange = senseRange
                };
                newHolderOrder.Add(id);
            }

            if (!data.TryGetValue("boxes", out var rawBoxes) || !(rawBoxes is List<object> boxEntries))
                return "상자 상태가 올바르지 않습니다.";
            for (var i = 0; i < boxEntries.Count; i++)
            {
                if (!(boxEntries[i] is Dictionary<string, object> b)
                    || !GameSession.TryGetString(b, "id", out var id) || string.IsNullOrEmpty(id) || newBoxes.ContainsKey(id)
                    || !ItemPickupCoordinator.TryGetDouble(b, "x", out var x)
                    || !GameSession.TryGetString(b, "loot", out var loot)
                    || !ItemPickupCoordinator.TryGetDouble(b, "ready_in", out var readyIn) || readyIn < 0.0)
                    return "상자 항목이 올바르지 않습니다.";
                var queue = ParseStringList(b.TryGetValue("respawn_queue", out var rq) ? rq : null, out var qOk);
                if (!qOk) return "재생성 대기열이 올바르지 않습니다.";
                newBoxes[id] = new PickupBoxState { Id = id, X = x, Loot = loot, ReadyIn = readyIn, RespawnQueue = queue };
                newBoxOrder.Add(id);
            }

            var procList = ParseStringList(data.TryGetValue("processed_requests", out var rp) ? rp : null, out var pOk);
            if (!pOk) return "처리된 요청 목록이 올바르지 않습니다.";
            for (var i = 0; i < procList.Count; i++) newProcessed.Add(procList[i]);
            return string.Empty;
        }

        private static List<string> ParseStringList(object raw, out bool ok)
        {
            ok = true;
            var result = new List<string>();
            if (raw == null) return result;
            if (raw is List<string> sl) { result.AddRange(sl); return result; }
            if (raw is List<object> ol)
            {
                for (var i = 0; i < ol.Count; i++)
                {
                    if (!(ol[i] is string s)) { ok = false; return result; }
                    result.Add(s);
                }
                return result;
            }
            ok = false;
            return result;
        }
    }
}
