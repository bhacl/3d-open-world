using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Puts the people born in the game into the scene. Each one is a copy of a template resident for their stage of
    /// life (child, teenager, grown-up), dressed in their own colours (AppearanceTint). When someone grows into the
    /// next stage they get the next template, where they stand. Babies stay indoors; people who have passed away are
    /// removed. GameManager calls Sync before it places the residents, so the copies walk their routines like
    /// everyone else.
    /// The templates are inactive children of this object, made by the scene generator / updater; replace their
    /// Visual with your own models if you like (keep the NpcAgent, Interactable and HeldProps).
    /// </summary>
    public class ResidentDirector : MonoBehaviour
    {
        public static ResidentDirector Instance { get; private set; }

        public GameObject childTemplate;
        public GameObject teenTemplate;
        public GameObject adultTemplate;
        [Tooltip("Optional. Grown-ups' template is used if empty.")]
        public GameObject elderTemplate;

        sealed class Spawned
        {
            public GameObject go;
            public LifeStage stage;
        }

        readonly Dictionary<string, Spawned> spawned = new Dictionary<string, Spawned>();
        readonly List<string> scratch = new List<string>();

        void Awake()
        {
            Instance = this;
            foreach (var t in new[] { childTemplate, teenTemplate, adultTemplate, elderTemplate })
                if (t != null && t.activeSelf) t.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        GameObject TemplateFor(LifeStage stage)
        {
            switch (stage)
            {
                case LifeStage.Child: return childTemplate;
                case LifeStage.Teen: return teenTemplate != null ? teenTemplate : childTemplate;
                case LifeStage.Adult: return adultTemplate;
                case LifeStage.Elder: return elderTemplate != null ? elderTemplate : adultTemplate;
                default: return null; // babies are indoors
            }
        }

        /// <summary>Spawns, re-dresses or removes the copies so they match the world.</summary>
        public void Sync(WorldState w)
        {
            if (w == null) return;
            scratch.Clear();
            foreach (var r in w.residents)
            {
                var p = w.GetNpc(r.id);
                if (p == null || p.deceased) continue;
                var stage = LifeSimulation.StageOf(w, p);
                var template = TemplateFor(stage);
                if (template == null) continue;
                scratch.Add(r.id);
                if (spawned.TryGetValue(r.id, out var existing) && existing.go != null && existing.stage == stage) continue;
                Spawn(w, r, p, stage, template, existing);
            }
            // Gone: passed away, a new game, or still a baby.
            var remove = new List<string>();
            foreach (var pair in spawned) if (!scratch.Contains(pair.Key)) remove.Add(pair.Key);
            foreach (var id in remove)
            {
                if (spawned[id].go != null) Destroy(spawned[id].go);
                spawned.Remove(id);
            }
        }

        void Spawn(WorldState w, ResidentRecord record, NpcState p, LifeStage stage, GameObject template, Spawned previous)
        {
            bool had = previous != null && previous.go != null;
            Vector3 position = had ? previous.go.transform.position : transform.position;
            Quaternion rotation = had ? previous.go.transform.rotation : Quaternion.identity;
            if (had) Destroy(previous.go);

            // The template is inactive, so the copy is too: set it up before its Awake runs.
            var go = Instantiate(template, transform);
            go.name = "NPC_" + record.displayName;
            go.transform.SetPositionAndRotation(position, rotation);
            var agent = go.GetComponent<NpcAgent>();
            if (agent != null) agent.npcId = record.id;
            var interactable = go.GetComponent<Interactable>();
            if (interactable != null) interactable.targetId = record.id;
            foreach (var tint in go.GetComponentsInChildren<AppearanceTint>(true)) tint.Apply(p.outfitColor, p.hairColor);
            go.SetActive(true);
            // Someone new appears where they're meant to be; someone growing up carries on from where they stood.
            if (!had && agent != null) agent.RefreshSchedule(w, true);
            spawned[record.id] = new Spawned { go = go, stage = stage };
        }
    }
}
