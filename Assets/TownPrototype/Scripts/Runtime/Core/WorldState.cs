using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Dormant goals exist but aren't being pursued yet (life events wake them up). Keep the order: saves store the number.</summary>
    public enum GoalStatus { Active, Blocked, InProgress, Completed, Abandoned, Dormant }

    public enum QuestState { Available, Offered, Accepted, Declined, Completed, Expired }

    public enum QuestKind { Main, Side }

    [Serializable]
    public class SkillValue
    {
        public string id;
        public float level;
    }

    [Serializable]
    public class RelationshipValue
    {
        public string targetId;
        public int value;
    }

    [Serializable]
    public class MemoryEntry
    {
        public int day;
        public int minute;
        public string tag;
        public string text;
    }

    [Serializable]
    public class GoalState
    {
        public string id;
        public string description;
        public GoalStatus status;
        public string needTag;
        // Optional: goals created by life events carry their own request text (static goals use TownDatabase.Goals).
        public string questTitle;
        public string questDescription;
        public string suppliedFlag;
        public string substituteFlag;
        /// <summary>Extra days the player has to help (0 = until tonight).</summary>
        public int deadlineDays;
        public int raisedDay;
    }

    /// <summary>Dynamic, saved state of one resident. Static data (name, handcrafted schedule) lives in TownDatabase.</summary>
    [Serializable]
    public class NpcState
    {
        public string id;
        public List<SkillValue> skills = new List<SkillValue>();
        public List<RelationshipValue> relationships = new List<RelationshipValue>();
        public List<MemoryEntry> memories = new List<MemoryEntry>();
        public List<GoalState> goals = new List<GoalState>();

        // ---- life (see LifeSimulation). Ages are counted in life-years: GameCalendar.LifeDaysPerYear days each.
        public bool lifeTracked;
        public int birthDay;
        public int lifespan = 85;
        public bool deceased;
        public int diedOnDay;
        /// <summary>Out of town until this day (e.g. Master Bram at the city fair).</summary>
        public int awayUntilDay;
        public string homeId;
        public string partnerId;
        public List<string> parents = new List<string>();
        public List<string> children = new List<string>();
        public string godparentId;
        public bool retired;
        public int retiredOnDay;
        /// <summary>0 = not looking for romance, 1 = very open. Both people's openness matters.</summary>
        public float openness;
        public bool wantsChildren;
        public int maxChildren;
        public List<string> interests = new List<string>();
        public string hairColor;
        public string outfitColor;

        public float GetSkill(string skillId)
        {
            foreach (var s in skills) if (s.id == skillId) return s.level;
            return 0f;
        }

        public void AddSkill(string skillId, float delta)
        {
            foreach (var s in skills)
            {
                if (s.id == skillId) { s.level = Mathf.Max(0f, s.level + delta); return; }
            }
            skills.Add(new SkillValue { id = skillId, level = Mathf.Max(0f, delta) });
        }

        public int GetRelationship(string targetId)
        {
            foreach (var r in relationships) if (r.targetId == targetId) return r.value;
            return 0;
        }

        public void AddRelationship(string targetId, int delta)
        {
            foreach (var r in relationships)
            {
                if (r.targetId == targetId) { r.value = Mathf.Clamp(r.value + delta, -100, 100); return; }
            }
            relationships.Add(new RelationshipValue { targetId = targetId, value = Mathf.Clamp(delta, -100, 100) });
        }

        public GoalState GetGoal(string goalId)
        {
            foreach (var g in goals) if (g.id == goalId) return g;
            return null;
        }

        public bool HasMemory(string tag)
        {
            foreach (var m in memories) if (m.tag == tag) return true;
            return false;
        }
    }

    [Serializable]
    public class QuestObjective
    {
        /// <summary>deliver_item, visit_location or talk_to.</summary>
        public string type;
        public string itemId;
        public string targetNpcId;
        public string locationId;
        public int count = 1;
    }

    /// <summary>A quest the game has accepted into the world. Saved in full so it survives reloads even if generators change.</summary>
    [Serializable]
    public class QuestInstance
    {
        public string id;
        public QuestKind kind = QuestKind.Side;
        public string title;
        public string description;
        public string giverNpcId;
        public string sourceGoal;
        public string sourceEvent;
        public string origin;
        public List<QuestObjective> objectives = new List<QuestObjective>();
        public int createdDay;
        public int deadlineDay;
        public int rewardTier;
        public string hint;
        public string hintFlag;
        public List<string> onCompleteEffects = new List<string>();
        public List<string> onExpireEffects = new List<string>();
        public string completeOutcome;
        public string expireOutcome;
        public string expireNote;
        public QuestState state;
        public string outcome;
        public int resolvedDay;
        public int rewardCoins;
    }

    [Serializable]
    public class ItemStack
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public class CounterValue
    {
        public string key;
        public int value;
    }

    [Serializable]
    public class NewsEntry
    {
        public int day;
        public string sourceNpcId;
        public string text;
    }

    /// <summary>What a resident did on a given day, in one line. Feeds "Yesterday in town".</summary>
    [Serializable]
    public class DiaryEntry
    {
        public int day;
        public string npcId;
        public string text;
        /// <summary>Everyday routine; only shown when nothing more interesting happened.</summary>
        public bool routine;
    }

    [Serializable]
    public class DialogueSeen
    {
        public string templateId;
        public string speakerId;
        public int day;
    }

    [Serializable]
    public class FarmPlotState
    {
        public string plotId;
        public string seedItemId;
        public int plantedDay;
        public bool wateredToday;
        public int growthDays;
    }

    [Serializable]
    public class GatherCooldownState
    {
        public string nodeId;
        public int lastGatheredDay;
    }

    /// <summary>
    /// The complete simulation state. Everything the game needs to resume is in here,
    /// so a save file is just this object serialized with JsonUtility.
    /// </summary>
    [Serializable]
    public partial class WorldState
    {
        public const int CurrentVersion = 3;
        public int version = CurrentVersion;
        public int day = 1;
        public int minute = GameClock.DayStartMinute;
        public int coins;
        public int playerHp = 100;
        public int playerMaxHp = 100;
        public float playerStamina = 100f;
        public float playerMaxStamina = 100f;
        public string equippedWeaponId = "wood_sword";
        public List<NpcState> npcs = new List<NpcState>();
        public List<string> flags = new List<string>();
        public List<CounterValue> counters = new List<CounterValue>();
        public List<ItemStack> inventory = new List<ItemStack>();
        public List<QuestInstance> quests = new List<QuestInstance>();
        public List<NewsEntry> news = new List<NewsEntry>();
        public List<DialogueSeen> dialogueSeen = new List<DialogueSeen>();
        public List<DiaryEntry> diary = new List<DiaryEntry>();
        public List<string> eventLog = new List<string>();
        public List<FarmPlotState> farmPlots = new List<FarmPlotState>();
        public List<GatherCooldownState> gatherCooldowns = new List<GatherCooldownState>();

        // ---- life simulation (LifeState.cs, LifeSimulation.cs)
        public int seed = 20261209;
        /// <summary>Days per life-year (how fast people age). Default: one season.</summary>
        public int lifeDaysPerYear = GameCalendar.LifeDaysPerYear;
        public uint rngState;
        /// <summary>Changes whenever someone's life changes (home, job, partner, stage); routines cache on it.</summary>
        public int lifeVersion;
        public List<ResidentRecord> residents = new List<ResidentRecord>();
        public List<Bond> bonds = new List<Bond>();
        public List<HomeState> homes = new List<HomeState>();
        public List<BusinessState> businesses = new List<BusinessState>();
        public List<LifeEvent> lifeEvents = new List<LifeEvent>();
        public List<MarkEntry> marks = new List<MarkEntry>();

        public NpcState GetNpc(string id)
        {
            foreach (var n in npcs) if (n.id == id) return n;
            return null;
        }

        public bool HasFlag(string key) => flags.Contains(key);

        public void SetFlag(string key)
        {
            if (!flags.Contains(key)) flags.Add(key);
        }

        public void ClearFlag(string key) => flags.Remove(key);

        public int GetCounter(string key)
        {
            foreach (var c in counters) if (c.key == key) return c.value;
            return 0;
        }

        public void SetCounter(string key, int value)
        {
            foreach (var c in counters)
            {
                if (c.key == key) { c.value = Math.Max(0, value); return; }
            }
            counters.Add(new CounterValue { key = key, value = Math.Max(0, value) });
        }

        public void AddCounter(string key, int delta) => SetCounter(key, GetCounter(key) + delta);

        public int GetItemCount(string itemId)
        {
            foreach (var i in inventory) if (i.itemId == itemId) return i.count;
            return 0;
        }

        public bool HasItem(string itemId, int count = 1) => GetItemCount(itemId) >= count;

        public void AddItem(string itemId, int count = 1)
        {
            foreach (var i in inventory)
            {
                if (i.itemId == itemId) { i.count += count; return; }
            }
            inventory.Add(new ItemStack { itemId = itemId, count = count });
        }

        public bool RemoveItem(string itemId, int count = 1)
        {
            for (int k = 0; k < inventory.Count; k++)
            {
                var i = inventory[k];
                if (i.itemId != itemId) continue;
                if (i.count < count) return false;
                i.count -= count;
                if (i.count <= 0) inventory.RemoveAt(k);
                return true;
            }
            return false;
        }

        public QuestInstance GetQuest(string id)
        {
            foreach (var q in quests) if (q.id == id) return q;
            return null;
        }

        public bool WasSeen(string templateId)
        {
            foreach (var s in dialogueSeen) if (s.templateId == templateId) return true;
            return false;
        }

        public bool WasSeenToday(string templateId)
        {
            foreach (var s in dialogueSeen) if (s.templateId == templateId && s.day == day) return true;
            return false;
        }

        /// <summary>Whether this person has said this (shared) template before, optionally today.</summary>
        public bool WasSeenBy(string templateId, string speakerId, bool todayOnly)
        {
            foreach (var s in dialogueSeen)
                if (s.templateId == templateId && s.speakerId == speakerId && (!todayOnly || s.day == day)) return true;
            return false;
        }

        public bool TalkedToday(string speakerId)
        {
            foreach (var s in dialogueSeen) if (s.speakerId == speakerId && s.day == day) return true;
            return false;
        }

        /// <summary>Adds a diary line for today (once per resident, day and text).</summary>
        public void AddDiary(string npcId, string text, bool routine = false)
        {
            foreach (var d in diary)
                if (d.day == day && d.npcId == npcId && d.text == text) return;
            diary.Add(new DiaryEntry { day = day, npcId = npcId, text = text, routine = routine });
            if (diary.Count > 120) diary.RemoveAt(0);
        }

        public void Log(string message)
        {
            eventLog.Add($"D{day} {GameClock.FormatTime(minute)} {message}");
            if (eventLog.Count > 200) eventLog.RemoveAt(0);
        }

        public FarmPlotState GetFarmPlot(string plotId, bool create = false)
        {
            foreach (var p in farmPlots) if (p.plotId == plotId) return p;
            if (!create) return null;
            var created = new FarmPlotState { plotId = plotId };
            farmPlots.Add(created);
            return created;
        }

        public bool CanGatherToday(string nodeId)
        {
            foreach (var g in gatherCooldowns)
                if (g.nodeId == nodeId) return g.lastGatheredDay < day;
            return true;
        }

        public void MarkGatheredToday(string nodeId)
        {
            foreach (var g in gatherCooldowns)
            {
                if (g.nodeId == nodeId) { g.lastGatheredDay = day; return; }
            }
            gatherCooldowns.Add(new GatherCooldownState { nodeId = nodeId, lastGatheredDay = day });
        }

        public void AdvanceFarmsOvernight()
        {
            foreach (var p in farmPlots)
            {
                if (string.IsNullOrEmpty(p.seedItemId)) { p.wateredToday = false; continue; }
                if (p.wateredToday) p.growthDays++;
                p.wateredToday = false;
            }
            if (playerMaxHp <= 0) playerMaxHp = 100;
            if (playerMaxStamina <= 0f) playerMaxStamina = 100f;
            playerHp = playerMaxHp;
            playerStamina = playerMaxStamina;
        }

        public WorldState Clone() => JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(this));
    }

    public static class GameClock
    {
        public const int DayStartMinute = 7 * 60;
        public const int DayEndMinute = 23 * 60;
        /// <summary>The handcrafted prototype days (the two side quests). From Day 4 everyone follows their life routine.</summary>
        public const int PrototypeDays = 3;

        public static string FormatTime(int minute)
        {
            int h = Mathf.Clamp(minute / 60, 0, 23);
            int m = Mathf.Clamp(minute % 60, 0, 59);
            return $"{h:00}:{m:00}";
        }

        public static string PhaseName(int minute)
        {
            string en = minute < 12 * 60 ? "Morning" : minute < 17 * 60 ? "Afternoon" : minute < 21 * 60 ? "Evening" : "Night";
            return GameLocalization.PhaseName(en);
        }

        public static string DateLabel(int day) => GameLocalization.IsChinese
            ? $"第 {day} 天  ·  {GameCalendar.ShortLabel(day)}"
            : $"Day {day}  ·  {GameCalendar.ShortLabel(day)}";
    }
}
