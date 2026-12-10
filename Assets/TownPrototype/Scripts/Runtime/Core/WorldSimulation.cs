using System;
using System.Collections.Generic;

namespace TownPrototype
{
    /// <summary>
    /// Advances the town. Time moves in minutes; every completed hour each resident applies the effects of
    /// what they were doing (practice raises skills, work uses resources, visits create memories).
    /// The same code runs whether or not the player is nearby, and sleeping fast-forwards through it.
    /// </summary>
    public static class WorldSimulation
    {
        static readonly ScheduleEntry HomeFallback = new ScheduleEntry(0, 24, null, "home_inside");

        /// <summary>
        /// What a resident is doing at a given minute: their handcrafted story schedule during the prototype days
        /// (first matching entry wins), otherwise their life routine (Routines.cs).
        /// </summary>
        public static ScheduleEntry Resolve(NpcDefinition npc, WorldState w, int minute)
        {
            if (w.day <= npc.handcraftedUntilDay && npc.schedule.Count > 0)
            {
                int hour = minute / 60;
                foreach (var e in npc.schedule)
                {
                    if (hour < e.fromHour || hour >= e.toHour) continue;
                    if (!Conditions.Evaluate(e.condition, w, npc.id)) continue;
                    return e;
                }
                return HomeFallback;
            }
            return Routines.Resolve(npc, w, minute);
        }

        public static string ResolveLocation(NpcDefinition npc, WorldState w, int minute)
        {
            var e = Resolve(npc, w, minute);
            return e.location ?? npc.homeLocation;
        }

        /// <summary>Moves the clock forward (clamped to the end of the day). Returns the number of hours ticked.</summary>
        public static int Advance(WorldState w, int minutes)
        {
            if (minutes <= 0) return 0;
            int target = Math.Min(w.minute + minutes, GameClock.DayEndMinute);
            int ticks = 0;
            while (w.minute < target)
            {
                int nextHour = (w.minute / 60 + 1) * 60;
                if (nextHour <= target)
                {
                    w.minute = nextHour;
                    TickHour(w, nextHour / 60 - 1);
                    ticks++;
                }
                else
                {
                    w.minute = target;
                }
            }
            return ticks;
        }

        static readonly List<KeyValuePair<NpcDefinition, ScheduleEntry>> Doing = new List<KeyValuePair<NpcDefinition, ScheduleEntry>>();

        static void TickHour(WorldState w, int hour)
        {
            Doing.Clear();
            foreach (var def in TownDatabase.Npcs.ToArray())
            {
                if (w.GetNpc(def.id) == null) continue;
                // Resolve and apply in turn, as before: a resident can react to what another did this hour.
                var entry = Resolve(def, w, hour * 60);
                if (entry.hourEffects.Length > 0) Effects.ApplyAll(w, entry.hourEffects);
                Doing.Add(new KeyValuePair<NpcDefinition, ScheduleEntry>(def, entry));
            }
            LifeSimulation.OnHour(w, hour, Doing);
        }

        public static void FinishDay(WorldState w) => Advance(w, GameClock.DayEndMinute - w.minute);

        /// <summary>Overnight: rules that turn what residents did today into tomorrow's changes.</summary>
        public static void RunOvernight(WorldState w)
        {
            foreach (var rule in TownDatabase.OvernightRules)
            {
                if (!Conditions.Evaluate(rule.condition, w)) continue;
                Effects.ApplyAll(w, rule.effects);
                w.Log($"Overnight rule fired: {rule.condition}");
            }
        }

        /// <summary>
        /// Finishes today, resolves overdue requests (residents fall back on substitutes), runs the night's rules
        /// (which can react to those substitutes) and starts the next morning.
        /// </summary>
        public static void AdvanceToNextDay(WorldState w)
        {
            FinishDay(w);
            QuestSystem.ExpireOverdue(w, w.day + 1);
            RunOvernight(w);
            LifeSimulation.RunNight(w);
            w.AdvanceFarmsOvernight();
            w.day += 1;
            w.minute = GameClock.DayStartMinute;
            WorldDao.OnNewDay(w);
            w.Log("A new day begins.");
        }
    }
}
