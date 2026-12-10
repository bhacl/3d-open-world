using System.Collections.Generic;

namespace TownPrototype
{
    public enum WaypointTargetKind
    {
        Npc,
        Pickup,
        Location,
        Workbench,
        BridgeRepair,
        GatherTimber,
    }

    public sealed class QuestWaypointTarget
    {
        public string id;
        public bool isMainQuest;
        public WaypointTargetKind kind;
        public string targetId;
        public string fallbackLocationId;
        public string title;
        public string actionHint;
    }

    /// <summary>
    /// Pure C# quest guidance resolver: maps active side quests, Heavenly Dao world events,
    /// and main quests to exact live NPCs, pickups, gather spots, crafting workbench, or locations.
    /// </summary>
    public static class QuestWaypointResolver
    {
        static readonly string[] GreetOrder = { "rowan", "otto", "mabel", "clara", "theo", "hugo", "wren", "bram" };

        public static List<QuestWaypointTarget> GetAllActiveTargets(WorldState w)
        {
            var list = new List<QuestWaypointTarget>();
            if (w == null) return list;

            // 1. Accepted side quests come first (highest player intent)
            foreach (var q in w.quests)
            {
                if (q.state != QuestState.Accepted) continue;
                var target = BuildSideQuestTarget(w, q);
                if (target != null) list.Add(target);
            }

            // 2. Active engagement guest-notification path (Event Line 2)
            var activeEng = WorldDao.FindActiveEngagement(w);
            if (activeEng != null && !w.HasFlag("wedding_guests_notified"))
            {
                string guestId = FindNextUnnotifiedGuest(w, activeEng);
                if (!string.IsNullOrEmpty(guestId))
                {
                    int done = w.weddingNotifiedNpcs != null ? w.weddingNotifiedNpcs.Count : 0;
                    list.Add(new QuestWaypointTarget
                    {
                        id = "dao:wedding_notify",
                        isMainQuest = false,
                        kind = WaypointTargetKind.Npc,
                        targetId = guestId,
                        fallbackLocationId = "square",
                        title = GameLocalization.T("Wedding Invitations", "通知婚礼亲友"),
                        actionHint = GameLocalization.IsChinese
                            ? $"找{TownDatabase.NpcName(guestId)}转达婚讯 ({done}/2)"
                            : $"Tell {TownDatabase.NpcName(guestId)} about wedding ({done}/2)",
                    });
                }
            }

            // 3. Available / Offered side quests waiting to be picked up
            foreach (var q in w.quests)
            {
                if (q.state != QuestState.Available && q.state != QuestState.Offered) continue;
                var giver = w.GetNpc(q.giverNpcId);
                if (giver == null || giver.deceased || !LifeSimulation.IsPresent(w, q.giverNpcId)) continue;
                string qTitle = GameLocalization.QuestTitle(q.id, q.title);
                list.Add(new QuestWaypointTarget
                {
                    id = "quest:" + q.id,
                    isMainQuest = false,
                    kind = WaypointTargetKind.Npc,
                    targetId = q.giverNpcId,
                    fallbackLocationId = TownDatabase.GetNpc(q.giverNpcId)?.jobLocation ?? "square",
                    title = qTitle,
                    actionHint = GameLocalization.IsChinese
                        ? $"找{TownDatabase.NpcName(q.giverNpcId)}接取委托"
                        : $"Talk to {TownDatabase.NpcName(q.giverNpcId)}",
                });
            }

            // 4. Main quest progression
            var mainTarget = BuildMainQuestTarget(w);
            if (mainTarget != null) list.Add(mainTarget);

            return list;
        }

        public static QuestWaypointTarget PickActiveTarget(WorldState w, string preferredTargetId)
        {
            var all = GetAllActiveTargets(w);
            if (all.Count == 0) return null;
            if (!string.IsNullOrEmpty(preferredTargetId))
            {
                foreach (var t in all)
                    if (t.id == preferredTargetId) return t;
            }
            return all[0];
        }

        static QuestWaypointTarget BuildSideQuestTarget(WorldState w, QuestInstance q)
        {
            string qTitle = GameLocalization.QuestTitle(q.id, q.title);
            foreach (var o in q.objectives)
            {
                if (o.type == "deliver_item")
                {
                    int needCount = o.count > 0 ? o.count : 1;
                    if (w.HasItem(o.itemId, needCount))
                    {
                        string npcName = TownDatabase.NpcName(o.targetNpcId);
                        return new QuestWaypointTarget
                        {
                            id = "quest:" + q.id,
                            isMainQuest = false,
                            kind = WaypointTargetKind.Npc,
                            targetId = o.targetNpcId,
                            fallbackLocationId = TownDatabase.GetNpc(o.targetNpcId)?.jobLocation ?? "square",
                            title = qTitle,
                            actionHint = GameLocalization.IsChinese
                                ? $"交付{TownDatabase.ItemName(o.itemId)}给{npcName}"
                                : $"Deliver {TownDatabase.ItemName(o.itemId)} to {npcName}",
                        };
                    }
                    var pickup = TownDatabase.FindPickupForItem(o.itemId);
                    if (pickup != null && !w.HasFlag(pickup.takenFlag) &&
                        (string.IsNullOrEmpty(pickup.availableWhen) || Conditions.Evaluate(pickup.availableWhen, w)))
                    {
                        string locName = TownDatabase.LocationName(pickup.locationId);
                        return new QuestWaypointTarget
                        {
                            id = "quest:" + q.id,
                            isMainQuest = false,
                            kind = WaypointTargetKind.Pickup,
                            targetId = pickup.id,
                            fallbackLocationId = pickup.locationId,
                            title = qTitle,
                            actionHint = GameLocalization.IsChinese
                                ? $"前往{locName}获取{TownDatabase.ItemName(o.itemId)}"
                                : $"Get {TownDatabase.ItemName(o.itemId)} at {locName}",
                        };
                    }
                }
                else if (o.type == "visit_location" && !string.IsNullOrEmpty(o.locationId))
                {
                    string locName = TownDatabase.LocationName(o.locationId);
                    return new QuestWaypointTarget
                    {
                        id = "quest:" + q.id,
                        isMainQuest = false,
                        kind = WaypointTargetKind.Location,
                        targetId = o.locationId,
                        fallbackLocationId = o.locationId,
                        title = qTitle,
                        actionHint = GameLocalization.IsChinese ? $"前往{locName}" : $"Visit {locName}",
                    };
                }
                else if (o.type == "talk_to" && !string.IsNullOrEmpty(o.targetNpcId))
                {
                    string npcName = TownDatabase.NpcName(o.targetNpcId);
                    return new QuestWaypointTarget
                    {
                        id = "quest:" + q.id,
                        isMainQuest = false,
                        kind = WaypointTargetKind.Npc,
                        targetId = o.targetNpcId,
                        fallbackLocationId = "square",
                        title = qTitle,
                        actionHint = GameLocalization.IsChinese ? $"找{npcName}交谈" : $"Talk to {npcName}",
                    };
                }
            }

            return new QuestWaypointTarget
            {
                id = "quest:" + q.id,
                isMainQuest = false,
                kind = WaypointTargetKind.Npc,
                targetId = q.giverNpcId,
                fallbackLocationId = "square",
                title = qTitle,
                actionHint = GameLocalization.IsChinese
                    ? $"找{TownDatabase.NpcName(q.giverNpcId)}"
                    : $"Visit {TownDatabase.NpcName(q.giverNpcId)}",
            };
        }

        static QuestWaypointTarget BuildMainQuestTarget(WorldState w)
        {
            if (!w.HasFlag("main_met_town"))
            {
                int met = QuestLogFormatter.CountMetVillagers(w);
                string nextNpc = FindNextUnmetVillager(w);
                if (!string.IsNullOrEmpty(nextNpc))
                {
                    return new QuestWaypointTarget
                    {
                        id = "main:meet_town",
                        isMainQuest = true,
                        kind = WaypointTargetKind.Npc,
                        targetId = nextNpc,
                        fallbackLocationId = TownDatabase.GetNpc(nextNpc)?.jobLocation ?? "square",
                        title = GameLocalization.T("Main: Meet Villagers", "主线：认识小镇村民"),
                        actionHint = GameLocalization.IsChinese
                            ? $"与{TownDatabase.NpcName(nextNpc)}打招呼 ({met}/3)"
                            : $"Greet {TownDatabase.NpcName(nextNpc)} ({met}/3)",
                    };
                }
            }

            if (!w.HasFlag("east_bridge_repaired"))
            {
                if (w.HasItem("bridge_kit"))
                {
                    return new QuestWaypointTarget
                    {
                        id = "main:east_bridge",
                        isMainQuest = true,
                        kind = WaypointTargetKind.BridgeRepair,
                        targetId = "east_bridge",
                        fallbackLocationId = "east_bridge",
                        title = GameLocalization.T("Main: Mend East Bridge", "主线：修复东桥"),
                        actionHint = GameLocalization.T("Repair East Bridge", "前往东桥路障旁修复桥梁"),
                    };
                }
                bool enoughForBridge = w.GetItemCount("timber") >= 3 &&
                    (w.GetItemCount("iron_nails") >= 1 || (w.GetItemCount("timber") >= 4 && w.GetItemCount("slime_gel") >= 2));
                if (enoughForBridge)
                {
                    return new QuestWaypointTarget
                    {
                        id = "main:east_bridge",
                        isMainQuest = true,
                        kind = WaypointTargetKind.Workbench,
                        targetId = "player_home",
                        fallbackLocationId = "player_home",
                        title = GameLocalization.T("Main: Mend East Bridge", "主线：修复东桥"),
                        actionHint = GameLocalization.T("Craft Bridge Kit at workbench", "回小屋工作台制作修桥组件"),
                    };
                }
                return new QuestWaypointTarget
                {
                    id = "main:east_bridge",
                    isMainQuest = true,
                    kind = WaypointTargetKind.GatherTimber,
                    targetId = "west_wilds",
                    fallbackLocationId = "west_wilds",
                    title = GameLocalization.T("Main: Mend East Bridge", "主线：修复东桥"),
                    actionHint = GameLocalization.T("Gather timber in West Wilds", "前往西林荒野采集松木"),
                };
            }

            if (!w.HasFlag("explored_east_valley"))
            {
                return new QuestWaypointTarget
                {
                    id = "main:explore_east",
                    isMainQuest = true,
                    kind = WaypointTargetKind.Location,
                    targetId = "east_ruins",
                    fallbackLocationId = "east_ruins",
                    title = GameLocalization.T("Main: Explore East Valley", "主线：探索东岸翠谷"),
                    actionHint = GameLocalization.T("Cross bridge to Ancient Stones", "跨过东桥探索古石阵"),
                };
            }

            return null;
        }

        static string FindNextUnmetVillager(WorldState w)
        {
            foreach (var id in GreetOrder)
            {
                var n = w.GetNpc(id);
                if (n == null || n.deceased || !LifeSimulation.IsPresent(w, id)) continue;
                if (!n.HasMemory("met_player") && !w.TalkedToday(id)) return id;
            }
            foreach (var n in w.npcs)
            {
                if (n == null || n.deceased || !LifeSimulation.IsPresent(w, n.id)) continue;
                if (!n.HasMemory("met_player") && !w.TalkedToday(n.id)) return n.id;
            }
            return null;
        }

        static string FindNextUnnotifiedGuest(WorldState w, DaoEventRecord eng)
        {
            foreach (var id in GreetOrder)
            {
                if (eng.relatedNpcIds.Contains(id)) continue;
                if (w.weddingNotifiedNpcs != null && w.weddingNotifiedNpcs.Contains(id)) continue;
                var n = w.GetNpc(id);
                if (n == null || n.deceased || !LifeSimulation.IsPresent(w, id)) continue;
                return id;
            }
            return null;
        }
    }
}
