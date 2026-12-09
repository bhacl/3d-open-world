using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Stages of life, from the age in life-years (see GameCalendar.LifeDaysPerYear).</summary>
    public enum LifeStage { Baby, Child, Teen, Adult, Elder }

    /// <summary>How two people know each other. Ordered: later stages are closer (Separated is set apart).</summary>
    public enum BondStage { Strangers, Acquainted, Friends, Close, Dating, Engaged, Married, Separated }

    /// <summary>
    /// The relationship between two people, stored once per pair (a &lt; b). Each side has their own feelings
    /// (romanceA is a's feelings for b), so both have a say in every step. Friendship is the existing per-person
    /// relationship value (NpcState.relationships).
    /// </summary>
    [Serializable]
    public class Bond
    {
        public string a;
        public string b;
        public BondStage stage;
        public int stageDay;
        public float romanceA;
        public float romanceB;
        public int metDay = -1;
        public int moments;
        public int lastMomentDay = -1;
        public float hoursToday;
        public int friendToday;
        public int cooldownUntilDay;
        public int declined;
        public int weddingDay = -1;
        public int expectingSinceDay = -1;
        public int separations;

        public bool Involves(string id) => a == id || b == id;
        public string Other(string id) => a == id ? b : a;
        public float RomanceOf(string id) => a == id ? romanceA : romanceB;

        public void AddRomance(string id, float delta)
        {
            if (a == id) romanceA = Mathf.Clamp(romanceA + delta, 0f, 100f);
            else romanceB = Mathf.Clamp(romanceB + delta, 0f, 100f);
        }

        public bool IsRomantic => stage == BondStage.Dating || stage == BondStage.Engaged || stage == BondStage.Married;
    }

    /// <summary>A household. The home's id is also the location the residents go to at night.</summary>
    [Serializable]
    public class HomeState
    {
        public string id;
        public List<string> residents = new List<string>();
        public bool Vacant => residents.Count == 0;
    }

    /// <summary>A place of work that can pass from one owner to the next (forge, shop, inn, garden, ranger station).</summary>
    [Serializable]
    public class BusinessState
    {
        public string id;
        public string ownerId;
        public string apprenticeId;
        public bool closed;
        public List<string> pastOwners = new List<string>();
        public int ownerSinceDay;
    }

    /// <summary>Something that happened in someone's life. Feeds news, diaries, dialogue and AI context.</summary>
    [Serializable]
    public class LifeEvent
    {
        public int day;
        public string kind;
        public string a;
        public string b;
        public string c;
        public string text;
        /// <summary>Births, weddings, retirements, deaths: kept in the town chronicle for good.</summary>
        public bool milestone;
    }

    /// <summary>A named moment in time ("wedding_hugo_wren" on day 35) that conditions can measure from (ago:key&lt;=3).</summary>
    [Serializable]
    public class MarkEntry
    {
        public string key;
        public int day;
    }

    /// <summary>Someone born during the game. Static residents are defined in TownDatabase; these are saved.</summary>
    [Serializable]
    public class ResidentRecord
    {
        public string id;
        public string displayName;
        public string role;
    }

    public partial class WorldState
    {
        public void Touch() => lifeVersion++;

        // ------------------------------------------------------------------ bonds

        public Bond GetBond(string x, string y, bool create = false)
        {
            if (string.IsNullOrEmpty(x) || string.IsNullOrEmpty(y) || x == y) return null;
            string a = string.CompareOrdinal(x, y) < 0 ? x : y;
            string b = a == x ? y : x;
            foreach (var bond in bonds) if (bond.a == a && bond.b == b) return bond;
            if (!create) return null;
            var made = new Bond { a = a, b = b, stage = BondStage.Strangers, stageDay = day };
            bonds.Add(made);
            return made;
        }

        public BondStage StageBetween(string x, string y)
        {
            var bond = GetBond(x, y);
            return bond != null ? bond.stage : BondStage.Strangers;
        }

        /// <summary>The bond with someone's current partner (dating, engaged or married), or null.</summary>
        public Bond PartnerBond(string id)
        {
            var npc = GetNpc(id);
            if (npc == null || string.IsNullOrEmpty(npc.partnerId)) return null;
            return GetBond(id, npc.partnerId);
        }

        // ------------------------------------------------------------------ homes and businesses

        public HomeState GetHome(string id)
        {
            foreach (var h in homes) if (h.id == id) return h;
            return null;
        }

        public BusinessState GetBusiness(string id)
        {
            foreach (var b in businesses) if (b.id == id) return b;
            return null;
        }

        public BusinessState BusinessOwnedBy(string personId)
        {
            foreach (var b in businesses) if (!b.closed && b.ownerId == personId) return b;
            return null;
        }

        public BusinessState BusinessApprenticing(string personId)
        {
            foreach (var b in businesses) if (!b.closed && b.apprenticeId == personId) return b;
            return null;
        }

        public void MoveHome(string personId, string homeId)
        {
            var npc = GetNpc(personId);
            if (npc == null) return;
            foreach (var h in homes) h.residents.Remove(personId);
            var home = GetHome(homeId);
            if (home == null)
            {
                home = new HomeState { id = homeId };
                homes.Add(home);
            }
            if (!home.residents.Contains(personId)) home.residents.Add(personId);
            npc.homeId = homeId;
            Touch();
        }

        // ------------------------------------------------------------------ events and marks

        public LifeEvent AddLifeEvent(string kind, string text, string a = null, string b = null, string c = null, bool milestone = false)
        {
            var e = new LifeEvent { day = day, kind = kind, a = a, b = b, c = c, text = text, milestone = milestone };
            lifeEvents.Add(e);
            // Keep every milestone, and the last 150 everyday events.
            int everyday = 0;
            for (int i = lifeEvents.Count - 1; i >= 0; i--)
            {
                if (lifeEvents[i].milestone) continue;
                if (++everyday > 150) { lifeEvents.RemoveAt(i); }
            }
            return e;
        }

        public void SetMark(string key, int onDay)
        {
            foreach (var m in marks)
            {
                if (m.key == key) { m.day = onDay; return; }
            }
            marks.Add(new MarkEntry { key = key, day = onDay });
        }

        public bool TryGetMark(string key, out int onDay)
        {
            foreach (var m in marks)
            {
                if (m.key == key) { onDay = m.day; return true; }
            }
            onDay = 0;
            return false;
        }

        public void TrimNews(int keep = 60)
        {
            while (news.Count > keep) news.RemoveAt(0);
        }

        // ------------------------------------------------------------------ deterministic randomness (saved, so loads replay the same)

        public float NextRandom()
        {
            if (rngState == 0) rngState = (uint)(seed == 0 ? 1 : seed);
            uint x = rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x == 0 ? 1u : x;
            return (rngState & 0xFFFFFF) / (float)0x1000000;
        }

        public int NextRandom(int maxExclusive) => Mathf.Clamp((int)(NextRandom() * maxExclusive), 0, Math.Max(0, maxExclusive - 1));
    }
}
