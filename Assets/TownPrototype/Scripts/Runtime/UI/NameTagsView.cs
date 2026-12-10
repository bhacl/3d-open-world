using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Floating name tags over the residents: name, role and what they are doing right now ("Rowan · Blacksmith's
    /// apprentice / Practising repairs at the anvil"). Tags fade out with distance in the 3D view and are always shown
    /// in the top-down view. H toggles them. Prefab: Prefabs/UI/UI_NameTags (edit "TagTemplate" to restyle).
    /// </summary>
    public class NameTagsView : MonoBehaviour
    {
        [Tooltip("Inactive child that is copied once per resident.")]
        public RectTransform tagTemplate;
        public bool visible = true;
        public bool showActivity = true;
        [Tooltip("Metres above a resident's feet.")]
        public float heightAboveFeet = 1.55f;
        [Tooltip("3D view: fully visible up to this distance from the player, then fades out.")]
        public float fullyVisibleDistance = 14f;
        public float fadeOutDistance = 6f;

        sealed class Tag
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Text title;
            public Text activity;
        }

        readonly Dictionary<NpcAgent, Tag> tags = new Dictionary<NpcAgent, Tag>();
        RectTransform area;
        Canvas canvas;

        void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            if (tagTemplate != null) tagTemplate.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var gm = GameManager.Instance;
            bool hideAll = !visible || cam == null || tagTemplate == null || gm == null || !gm.IsReady ||
                           gm.IsPausedOrMenu || (gm.Dialogue != null && gm.Dialogue.IsOpen) || gm.IsBusy;
            bool topDown = gm != null && gm.cameraRig != null && gm.cameraRig.IsTopDown;
            Vector3 viewer = gm != null && gm.Player != null ? gm.Player.transform.position : (cam != null ? cam.transform.position : Vector3.zero);

            foreach (var agent in NpcAgent.All)
            {
                if (agent == null) continue;
                var tag = Get(agent);
                if (tag == null) continue;
                float alpha = 0f;
                if (!hideAll && !agent.IsHidden && agent.CanTalk)
                {
                    Vector3 head = agent.transform.position + Vector3.up * heightAboveFeet;
                    Vector3 screen = cam.WorldToScreenPoint(head);
                    if (screen.z > 0.1f)
                    {
                        float d = Vector3.Distance(viewer, agent.transform.position);
                        alpha = topDown ? 1f : 1f - Mathf.Clamp01((d - fullyVisibleDistance) / Mathf.Max(0.01f, fadeOutDistance));
                        var uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, uiCam, out var local))
                            tag.rect.anchoredPosition = local;
                        // Nearer tags draw on top.
                        tag.rect.SetSiblingIndex(Mathf.Clamp(Mathf.RoundToInt(100f - d), 0, area.childCount - 1));
                    }
                }
                if (tag.group != null) tag.group.alpha = alpha;
                bool on = alpha > 0.01f;
                if (tag.rect.gameObject.activeSelf != on) tag.rect.gameObject.SetActive(on);
                if (!on) continue;

                var def = TownDatabase.GetNpc(agent.npcId);
                if (tag.title != null) tag.title.text = def != null ? $"<b>{TownDatabase.NpcName(def.id)}</b>  ·  {GameManager.RoleOf(def.id)}" : agent.npcId;
                if (tag.activity != null)
                {
                    tag.activity.gameObject.SetActive(showActivity);
                    tag.activity.text = agent.IsMoving && agent.CurrentLocation != null
                        ? (GameLocalization.IsChinese
                            ? $"前往{TownDatabase.LocationName(agent.CurrentLocation)}"
                            : $"On the way to {TownDatabase.LocationName(agent.CurrentLocation)}")
                        : ActivityCatalog.Label(agent.CurrentActivity);
                }
            }
        }

        Tag Get(NpcAgent agent)
        {
            if (tags.TryGetValue(agent, out var tag) && tag.rect != null) return tag;
            if (tagTemplate == null) return null;
            var copy = Instantiate(tagTemplate, area);
            copy.name = "Tag_" + agent.npcId;
            GameLocalization.ApplyFontToHierarchy(copy);
            tag = new Tag
            {
                rect = copy,
                group = copy.GetComponent<CanvasGroup>(),
                title = FindText(copy, "Title"),
                activity = FindText(copy, "Activity"),
            };
            tags[agent] = tag;
            return tag;
        }

        static Text FindText(Transform root, string name)
        {
            var t = CharacterVisual.FindDeep(root, name);
            return t != null ? t.GetComponent<Text>() : null;
        }
    }
}
