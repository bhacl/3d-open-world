using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Heavenly Dao (天道): follows the game clock, triggers seasonal/resource/village world events with clear
    /// cause, duration and outcome, records LifeSimulation milestones (engagements, weddings, handovers, retirements),
    /// powers the Notice Board &amp; "天道纪事", and guarantees one-time quest issuance &amp; reward settlement.
    /// Completely deterministic pure C#: runs identically during play, sleep, fast-forward, off-screen and tests.
    /// </summary>
    public static class WorldDao
    {
        public const string HerbShortageEventId = "dao_herb_shortage";
        public const string HerbShortageQuestId = "side_clara_restock_herbs";
        public const int HerbShortageStartDay = 3;
        public const int HerbShortageDurationDays = 3;

        /// <summary>Ensures Dao structures and day counters exist on fresh or upgraded saves.</summary>
        public static void EnsureInitialized(WorldState w)
        {
            if (w == null) return;
            if (w.daoEvents == null) w.daoEvents = new List<DaoEventRecord>();
            if (w.aiUsage == null) w.aiUsage = new AiUsageState { currentDay = w.day };
            if (w.weddingNotifiedNpcs == null) w.weddingNotifiedNpcs = new List<string>();
            w.aiUsage.EnsureDay(w.day);
            SyncFromLifeEvents(w);
        }

        /// <summary>Runs at the start of every new day (inside WorldSimulation.AdvanceToNextDay).</summary>
        public static void OnNewDay(WorldState w)
        {
            if (w == null) return;
            EnsureInitialized(w);
            w.aiUsage.EnsureDay(w.day);

            // Event Line 1: Western Herb Shortage (starts Day 3 morning, lasts 3 days: Day 3..5; settles Day 6 if unhelped).
            UpdateHerbShortage(w);

            // Saturday Market world event.
            if (GameCalendar.IsMarketDay(w.day))
                EnsureMarketEvent(w);

            // Sync LifeSimulation events (Event Line 2: Engagements & Weddings, plus Shop Handovers / Retirements).
            SyncFromLifeEvents(w);
        }

        // ------------------------------------------------------------------ Event Line 1: Herb Shortage

        static void UpdateHerbShortage(WorldState w)
        {
            var evt = w.GetDaoEvent(HerbShortageEventId);
            if (evt == null && w.day >= HerbShortageStartDay && !w.HasFlag("herb_shortage_helped") && !w.HasFlag("herb_shortage_self_solved"))
            {
                StartHerbShortage(w);
                return;
            }
            if (evt == null || evt.status != DaoEventStatus.Active) return;

            // Player delivered ridge herbs!
            if (w.HasFlag("herb_shortage_helped") || w.HasFlag("ridge_herbs_delivered"))
            {
                ResolveHerbShortageByPlayer(w, evt);
                return;
            }

            // Duration expired without player help -> Clara solves it herself with Mabel's dried garden mint!
            if (w.day > evt.endDay || w.HasFlag("herb_shortage_self_solved") || w.HasFlag("herbs_substitute"))
            {
                ResolveHerbShortageByTown(w, evt);
            }
        }

        public static DaoEventRecord StartHerbShortage(WorldState w)
        {
            var existing = w.GetDaoEvent(HerbShortageEventId);
            if (existing != null) return existing;

            int start = w.day;
            int end = start + HerbShortageDurationDays - 1;
            var evt = new DaoEventRecord
            {
                id = HerbShortageEventId,
                kind = "herb_shortage",
                titleEn = "Western Wilds Herb Shortage",
                titleZh = "西部野地药草短缺",
                causeEn = "A late spring cold snap swept the West Wilds, cutting wild herb yields in half.",
                causeZh = "初春倒春寒掠过西林野地，西侧野生草药产量骤降一半。",
                startDay = start,
                durationDays = HerbShortageDurationDays,
                endDay = end,
                status = DaoEventStatus.Active,
                postedToBoard = true,
                questId = HerbShortageQuestId,
                locationId = "west_wilds",
                relatedNpcIds = new List<string> { "clara", "mabel", "otto" },
            };
            evt.AddNote(start,
                "West Wilds herb yields dropped. Clara adjusted her morning rounds to ask Mabel and Otto for help, while sunlit ridge herbs still grow on the northwest hill.",
                "西林荒野药草减产。克拉拉调整了上午日程，前往花园与杂货铺打听备选草药；镇西北高坡上仍有向阳高地草药生长。");
            w.daoEvents.Add(evt);

            w.SetFlag("herb_shortage_active");
            LifeSimulation.RaiseGoal(w, "clara", "restock_herbs");
            AddUniqueNews(w, "clara",
                "Notice: Cold snap hit the West Wilds—herb yields are low. Seeking sunlit ridge herbs from the northwest slope. ({npc:clara})");
            w.AddDiary("clara", "West Wilds herbs fell short after the cold snap. Asked neighbours for leads.");
            w.Log($"[WorldDao] Started {evt.id} (Days {start}-{end}).");
            return evt;
        }

        public static void ResolveHerbShortageByPlayer(WorldState w, DaoEventRecord evt = null)
        {
            evt = evt ?? w.GetDaoEvent(HerbShortageEventId);
            if (evt == null || evt.status != DaoEventStatus.Active) return;

            evt.status = DaoEventStatus.ResolvedByPlayer;
            evt.outcomeEn = "You gathered sunlit ridge herbs from the northwest hill and delivered them to Clara. Her drying rack is full again and the apothecary returned to normal.";
            evt.outcomeZh = "你从西北高坡采集了向阳高地草药交给克拉拉。她的草药架重新补满，草药铺恢复正常营业。";
            evt.discoveredByPlayer = true;
            evt.AddNote(w.day, evt.outcomeEn, evt.outcomeZh);

            w.ClearFlag("herb_shortage_active");
            w.SetFlag("herb_shortage_helped");
            var clara = w.GetNpc("clara");
            if (clara != null)
            {
                var g = clara.GetGoal("restock_herbs");
                if (g != null) g.status = GoalStatus.Completed;
            }
            AddUniqueNews(w, "clara",
                "Thanks to our new neighbour's sunlit ridge herbs, the herb rack is restocked and salves are plentiful again!");
            w.AddDiary("clara", "Restocked the herb rack with the ridge herbs the neighbour brought.");
            w.Log("[WorldDao] Resolved herb shortage (player helped).");
        }

        public static void ResolveHerbShortageByTown(WorldState w, DaoEventRecord evt = null)
        {
            evt = evt ?? w.GetDaoEvent(HerbShortageEventId);
            if (evt == null || evt.status != DaoEventStatus.Active) return;

            evt.status = DaoEventStatus.ResolvedByTown;
            evt.outcomeEn = "Without outside ridge herbs, Clara teamed up with Mabel to blend dried garden mint and petals into a substitute herbal infusion until the wilds recover.";
            evt.outcomeZh = "无人送来高地草药，克拉拉向梅布尔借来花园干薄荷与花瓣，调配出替代草药茶渡过了短缺期，两人也因此成了更好的朋友。";
            evt.AddNote(w.day, evt.outcomeEn, evt.outcomeZh);

            w.ClearFlag("herb_shortage_active");
            w.SetFlag("herb_shortage_self_solved");
            var clara = w.GetNpc("clara");
            var mabel = w.GetNpc("mabel");
            bool alreadyGaveSubRel = w.HasFlag("herbs_substitute");
            if (clara != null)
            {
                var g = clara.GetGoal("restock_herbs");
                if (g != null) g.status = GoalStatus.Completed;
                if (!alreadyGaveSubRel) clara.AddRelationship("mabel", 5);
                clara.memories.Add(new MemoryEntry
                {
                    day = w.day, minute = w.minute, tag = "herb_shortage_mabel_help",
                    text = "Mabel shared her dried mint and garden petals when the West Wilds herbs ran dry. We blended a fine substitute tea."
                });
            }
            if (mabel != null)
            {
                if (!alreadyGaveSubRel) mabel.AddRelationship("clara", 5);
                mabel.memories.Add(new MemoryEntry
                {
                    day = w.day, minute = w.minute, tag = "helped_clara_herbs",
                    text = "Shared my garden mint with Clara so her herb stall could stay open through the shortage."
                });
            }
            AddUniqueNews(w, "clara",
                "With help from {npc:mabel}'s garden mint, the herb stall weathered the Western Wilds shortage!");
            w.AddDiary("clara", "Blended a substitute herbal tea with Mabel's garden mint to weather the shortage.");
            w.AddDiary("mabel", "Shared dried mint with Clara to tide the herb stall over.");
            w.Log("[WorldDao] Resolved herb shortage (town solved on its own).");
        }

        // ------------------------------------------------------------------ Event Line 2: Engagement & Wedding + Life Milestones

        public static void SyncFromLifeEvents(WorldState w)
        {
            if (w == null || w.lifeEvents == null) return;

            // Track engagements -> Event Line 2
            foreach (var le in w.lifeEvents)
            {
                if (le.kind == "engaged" && !string.IsNullOrEmpty(le.a) && !string.IsNullOrEmpty(le.b))
                {
                    string evtId = EngagementEventId(le.a, le.b);
                    if (w.GetDaoEvent(evtId) == null)
                    {
                        var bond = w.GetBond(le.a, le.b);
                        int wedDay = bond != null && bond.weddingDay > le.day ? bond.weddingDay : GameCalendar.NextRestDay(le.day + 7);
                        string nameAEn = RawNpcName(le.a), nameBEn = RawNpcName(le.b);
                        string nameAZh = GameLocalization.NpcName(le.a, nameAEn), nameBZh = GameLocalization.NpcName(le.b, nameBEn);
                        var evt = new DaoEventRecord
                        {
                            id = evtId,
                            kind = "engagement",
                            titleEn = $"{nameAEn} & {nameBEn}'s Engagement",
                            titleZh = $"{nameAZh}与{nameBZh}订婚筹备婚礼",
                            causeEn = $"{nameAEn} and {nameBEn} grew close through daily life in town and became engaged.",
                            causeZh = $"{nameAZh}与{nameBZh}在镇上日久生情，正式订婚并定于周日在广场举行婚礼。",
                            startDay = le.day,
                            endDay = wedDay,
                            durationDays = Math.Max(1, wedDay - le.day),
                            status = DaoEventStatus.Active,
                            postedToBoard = true,
                            questId = (le.a == "hugo" || le.b == "hugo") ? "side_hugo_wedding_flowers" : string.Empty,
                            locationId = "square_stage",
                            relatedNpcIds = new List<string> { le.a, le.b },
                        };
                        evt.AddNote(le.day,
                            $"Wedding preparations began in the square (set for Day {wedDay}). You can help gather wedding flowers or spread the invitation to neighbours.",
                            $"广场开始搭起婚礼拱门与彩旗（定于第 {wedDay} 天举行）。你可以帮忙准备婚礼野花，或通知镇上亲友。");
                        w.daoEvents.Add(evt);
                        w.Log($"[WorldDao] Recorded engagement event {evtId} (wedding Day {wedDay}).");
                    }
                }
                else if (le.kind == "wedding" && !string.IsNullOrEmpty(le.a) && !string.IsNullOrEmpty(le.b))
                {
                    string evtId = EngagementEventId(le.a, le.b);
                    var evt = w.GetDaoEvent(evtId);
                    if (evt != null && evt.status == DaoEventStatus.Active)
                    {
                        bool helpedFlowers = w.HasFlag("flowers_delivered");
                        bool helpedNotify = w.HasFlag("wedding_guests_notified");
                        bool playerHelped = helpedFlowers || helpedNotify;
                        evt.status = playerHelped ? DaoEventStatus.ResolvedByPlayer : DaoEventStatus.ResolvedByTown;
                        evt.endDay = le.day;

                        string homeNameEn = TownDatabase.GetHomeDefinition(LifeSimulation.HomeOf(w, w.GetNpc(le.a)))?.displayName ?? "their shared home";
                        string homeId = LifeSimulation.HomeOf(w, w.GetNpc(le.a));
                        string homeNameZh = GameLocalization.LocationName(homeId, homeNameEn);
                        string nameAEn = RawNpcName(le.a), nameBEn = RawNpcName(le.b);
                        string nameAZh = GameLocalization.NpcName(le.a, nameAEn), nameBZh = GameLocalization.NpcName(le.b, nameBEn);

                        if (playerHelped)
                        {
                            string helpDetailEn = helpedFlowers && helpedNotify
                                ? "Your wildflowers adorned the arch and every neighbour arrived after your invitations."
                                : helpedFlowers
                                    ? "Your wildflowers adorned the wedding arch in the square."
                                    : "Your warm invitations brought the whole street together in time.";
                            string helpDetailZh = helpedFlowers && helpedNotify
                                ? "你采来的林间野花装点了婚礼拱门，街坊们也在你的通知下齐聚广场。"
                                : helpedFlowers
                                    ? "你采来的林间野花装点了广场上的婚礼拱门。"
                                    : "在你的热情通知下，街坊亲友们早早齐聚广场送上祝福。";
                            evt.outcomeEn = $"{nameAEn} and {nameBEn} married in the square and moved in together at {homeNameEn}. {helpDetailEn}";
                            evt.outcomeZh = $"{nameAZh}与{nameBZh}在广场顺利完婚，并搬到{homeNameZh}一起生活。{helpDetailZh}";
                        }
                        else
                        {
                            evt.outcomeEn = $"{nameAEn} and {nameBEn} carried out their wedding on schedule with Mabel's garden flowers and moved in together at {homeNameEn}.";
                            evt.outcomeZh = $"{nameAZh}与{nameBZh}按计划在广场完婚（梅布尔献上了花园鲜花），婚后搬到{homeNameZh}同住并调整了日常起居。";
                        }
                        evt.AddNote(le.day, evt.outcomeEn, evt.outcomeZh);
                    }
                }
                else if (le.kind == "handover" && !string.IsNullOrEmpty(le.a))
                {
                    string evtId = $"dao_handover_{le.day}_{le.a}";
                    if (w.GetDaoEvent(evtId) == null)
                    {
                        string text = TextTokens.Render(le.text, w);
                        var evt = new DaoEventRecord
                        {
                            id = evtId,
                            kind = "shop_handover",
                            titleEn = "Shop Handover",
                            titleZh = "店铺传承换人",
                            causeEn = "A veteran craftsperson retired or passed the torch to the next generation.",
                            causeZh = "老一辈匠人退休或离世，镇上店铺迎来了新的接班人。",
                            startDay = le.day,
                            durationDays = 1,
                            endDay = le.day,
                            status = w.HasFlag("hammer_delivered") ? DaoEventStatus.ResolvedByPlayer : DaoEventStatus.ResolvedByTown,
                            outcomeEn = text,
                            outcomeZh = text,
                            postedToBoard = true,
                        };
                        if (!string.IsNullOrEmpty(le.a)) evt.relatedNpcIds.Add(le.a);
                        if (!string.IsNullOrEmpty(le.b)) evt.relatedNpcIds.Add(le.b);
                        evt.AddNote(le.day, text, text);
                        w.daoEvents.Add(evt);
                    }
                }
            }
        }

        /// <summary>
        /// Engagement helper path #2: while an engagement is active, talking to other townsfolk notifies them
        /// of the wedding. After notifying 2 neighbours, grants a one-time reward (settled once per event).
        /// </summary>
        public static bool TryNotifyWeddingGuest(WorldState w, string talkedNpcId, out string toast)
        {
            toast = null;
            if (w == null || string.IsNullOrEmpty(talkedNpcId)) return false;
            var activeEng = FindActiveEngagement(w);
            if (activeEng == null) return false;
            if (activeEng.relatedNpcIds.Contains(talkedNpcId)) return false;
            if (w.HasFlag("wedding_guests_notified")) return false;
            if (w.weddingNotifiedNpcs.Contains(talkedNpcId)) return false;

            w.weddingNotifiedNpcs.Add(talkedNpcId);
            activeEng.discoveredByPlayer = true;
            string talkedName = TownDatabase.NpcName(talkedNpcId);
            int count = w.weddingNotifiedNpcs.Count;
            if (count >= 2)
            {
                w.SetFlag("wedding_guests_notified");
                int reward = TrySettleEventRewardOnce(w, activeEng.id, 15) ? 15 : 0;
                foreach (var partnerId in activeEng.relatedNpcIds)
                    w.GetNpc(partnerId)?.AddRelationship(TownDatabase.PlayerId, 5);
                activeEng.AddNote(w.day,
                    $"You notified neighbours across town (including {RawNpcName(talkedNpcId)}) about the wedding.",
                    $"你热心地把婚讯通知给了{talkedName}等镇上亲友。");
                toast = GameLocalization.IsChinese
                    ? $"已帮准新人通知了镇上亲友！（{(reward > 0 ? $"+{reward} 金币，" : "")}好感提升）"
                    : $"You spread the wedding invitation to town neighbours! ({(reward > 0 ? $"+{reward} coins, " : "")}friendship up)";
                return true;
            }
            toast = GameLocalization.IsChinese
                ? $"已把婚讯告诉了{talkedName}（通知亲友进度 {count}/2）"
                : $"Told {talkedName} about the upcoming wedding ({count}/2 neighbours notified)";
            return true;
        }

        public static DaoEventRecord FindActiveEngagement(WorldState w)
        {
            if (w == null) return null;
            foreach (var e in w.daoEvents)
                if (e.kind == "engagement" && e.status == DaoEventStatus.Active) return e;
            return null;
        }

        static void EnsureMarketEvent(WorldState w)
        {
            string id = $"dao_market_d{w.day}";
            if (w.GetDaoEvent(id) != null) return;
            var evt = new DaoEventRecord
            {
                id = id,
                kind = "market",
                titleEn = $"Saturday Market (Day {w.day})",
                titleZh = $"周六广场集市（第 {w.day} 天）",
                causeEn = "Saturday morning brings stalls, fresh bread and neighbours gathering in the town square.",
                causeZh = "周六清晨，镇中心广场搭起集市摊位，村民们相约赶集采买。",
                startDay = w.day,
                durationDays = 1,
                endDay = w.day,
                status = DaoEventStatus.ResolvedByTown,
                outcomeEn = "Villagers browsed stalls in the square and chatted over fresh bread and pies.",
                outcomeZh = "村民们在广场逛集市、买食材、聊近况，热闹了一整个上午。",
                postedToBoard = true,
                locationId = "square_market",
                relatedNpcIds = new List<string> { "otto", "hugo", "wren" },
            };
            evt.AddNote(w.day, evt.outcomeEn, evt.outcomeZh);
            w.daoEvents.Add(evt);
        }

        // ------------------------------------------------------------------ Idempotency, Quest Hook & Discovery

        public static string EngagementEventId(string a, string b)
        {
            return string.CompareOrdinal(a, b) <= 0 ? $"dao_engagement_{a}_{b}" : $"dao_engagement_{b}_{a}";
        }

        public static string ResolveEventIdForQuest(WorldState w, string questId, string sourceGoal, string sourceEvent = null)
        {
            if (questId == HerbShortageQuestId || sourceGoal == "clara.restock_herbs")
                return HerbShortageEventId;
            if (questId == "side_hugo_wedding_flowers" || sourceGoal == "hugo.wedding_flowers")
            {
                var active = FindActiveEngagement(w);
                if (active != null) return active.id;
                if (w?.daoEvents != null)
                {
                    foreach (var e in w.daoEvents)
                        if (e.kind == "engagement" && e.questId == "side_hugo_wedding_flowers") return e.id;
                }
            }
            if (!string.IsNullOrEmpty(sourceEvent) && w?.GetDaoEvent(sourceEvent) != null)
                return sourceEvent;
            return null;
        }

        public static bool CanIssueQuestForEvent(WorldState w, string eventId)
        {
            var evt = w?.GetDaoEvent(eventId);
            return evt == null || !evt.questIssued;
        }

        public static void MarkQuestIssuedForEvent(WorldState w, string eventId, string questId)
        {
            var evt = w?.GetDaoEvent(eventId);
            if (evt == null) return;
            evt.questIssued = true;
            if (!string.IsNullOrEmpty(questId)) evt.questId = questId;
        }

        public static bool TrySettleEventRewardOnce(WorldState w, string eventId, int coins)
        {
            var evt = w?.GetDaoEvent(eventId);
            if (evt == null || evt.rewardSettled) return false;
            evt.rewardSettled = true;
            if (coins > 0) w.coins += coins;
            return true;
        }

        public static void OnQuestAdded(WorldState w, QuestInstance q)
        {
            if (w == null || q == null) return;
            if (q.id == HerbShortageQuestId)
                MarkQuestIssuedForEvent(w, HerbShortageEventId, q.id);
            else if (q.id == "side_hugo_wedding_flowers")
            {
                var eng = FindActiveEngagement(w);
                if (eng != null) MarkQuestIssuedForEvent(w, eng.id, q.id);
            }
        }

        public static void OnQuestCompleted(WorldState w, QuestInstance q)
        {
            if (w == null || q == null) return;
            if (q.id == HerbShortageQuestId)
            {
                var evt = w.GetDaoEvent(HerbShortageEventId);
                if (evt != null) evt.rewardSettled = true;
                ResolveHerbShortageByPlayer(w, evt);
            }
            else if (q.id == "side_hugo_wedding_flowers")
            {
                var eng = FindActiveEngagement(w);
                if (eng != null)
                {
                    eng.rewardSettled = true;
                    eng.discoveredByPlayer = true;
                    eng.AddNote(w.day, "You gathered wildflowers from the west trail for the wedding arch.", "你从西林小径采来了野花装点婚礼拱门。");
                }
            }
        }

        /// <summary>Called when the player reads the Notice Board: public posted events become known in 天道纪事.</summary>
        public static void MarkPublicBoardEventsDiscovered(WorldState w)
        {
            if (w == null) return;
            EnsureInitialized(w);
            foreach (var e in w.daoEvents)
                if (e.postedToBoard) e.discoveredByPlayer = true;
        }

        /// <summary>Called when the player speaks with a resident: events involving that resident become known.</summary>
        public static void MarkNpcEventsDiscovered(WorldState w, string npcId)
        {
            if (w == null || string.IsNullOrEmpty(npcId)) return;
            EnsureInitialized(w);
            foreach (var e in w.daoEvents)
            {
                if (e.relatedNpcIds.Contains(npcId) || (e.postedToBoard && e.status == DaoEventStatus.Active))
                    e.discoveredByPlayer = true;
            }
        }

        public static List<DaoEventRecord> GetDiscoveredEvents(WorldState w)
        {
            var list = new List<DaoEventRecord>();
            if (w == null || w.daoEvents == null) return list;
            for (int i = w.daoEvents.Count - 1; i >= 0; i--)
                if (w.daoEvents[i].discoveredByPlayer) list.Add(w.daoEvents[i]);
            return list;
        }

        /// <summary>Returns the current primary active Dao event key for an NPC (used for AI cache keys &amp; context).</summary>
        public static string ActiveEventKeyForNpc(WorldState w, string npcId)
        {
            if (w == null || w.daoEvents == null) return "everyday";
            for (int i = w.daoEvents.Count - 1; i >= 0; i--)
            {
                var e = w.daoEvents[i];
                if (e.relatedNpcIds.Contains(npcId))
                    return $"{e.id}_{e.status}";
            }
            return "everyday";
        }

        static void AddUniqueNews(WorldState w, string sourceNpcId, string text)
        {
            foreach (var n in w.news)
                if (n.text == text) return;
            w.news.Add(new NewsEntry { day = w.day, sourceNpcId = sourceNpcId, text = text });
            if (w.news.Count > 24) w.news.RemoveAt(0);
        }

        static string RawNpcName(string id)
        {
            var def = TownDatabase.GetNpc(id);
            return def != null ? def.displayName : id;
        }
    }
}
