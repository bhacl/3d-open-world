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
            public string lastTitle;
            public string lastActivity;
            public bool lastShowActivity;
            public int lastSiblingIndex = -1;
            public float lastAlpha = -1f;
        }

        readonly Dictionary<NpcAgent, Tag> tags = new Dictionary<NpcAgent, Tag>();
        RectTransform area;
        Canvas canvas;
        Camera cachedCam;
        bool languageDirty;

        void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            if (tagTemplate != null) tagTemplate.gameObject.SetActive(false);
        }

        void OnEnable() => GameLocalization.Changed += OnLanguageChanged;
        void OnDisable() => GameLocalization.Changed -= OnLanguageChanged;

        void OnLanguageChanged()
        {
            languageDirty = true;
            foreach (var kv in tags)
            {
                if (kv.Value?.rect != null)
                {
                    kv.Value.lastTitle = null;
                    kv.Value.lastActivity = null;
                    GameLocalization.ApplyFontToHierarchy(kv.Value.rect);
                }
            }
        }

        void LateUpdate()
        {
            if (cachedCam == null) cachedCam = Camera.main;
            var cam = cachedCam;
            var gm = GameManager.Instance;
            bool hideAll = !visible || cam == null || tagTemplate == null || gm == null || !gm.IsReady ||
                           gm.IsPausedOrMenu || (gm.Dialogue != null && gm.Dialogue.IsOpen) || gm.IsBusy;
            bool topDown = gm != null && gm.cameraRig != null && gm.cameraRig.IsTopDown;
            Vector3 viewer = gm != null && gm.Player != null ? gm.Player.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            var uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            foreach (var agent in NpcAgent.All)
            {
                if (agent == null) continue;
                var tag = Get(agent);
                if (tag == null) continue;
                float alpha = 0f;
                int desiredSibling = tag.lastSiblingIndex;
                if (!hideAll && !agent.IsHidden && agent.CanTalk)
                {
                    Vector3 head = agent.transform.position + Vector3.up * heightAboveFeet;
                    Vector3 screen = cam.WorldToScreenPoint(head);
                    if (screen.z > 0.1f)
                    {
                        float d = Vector3.Distance(viewer, agent.transform.position);
                        alpha = topDown ? 1f : 1f - Mathf.Clamp01((d - fullyVisibleDistance) / Mathf.Max(0.01f, fadeOutDistance));
                        if (alpha > 0.01f && RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, uiCam, out var local))
                            tag.rect.anchoredPosition = local;
                        desiredSibling = Mathf.Clamp(Mathf.RoundToInt(100f - d), 0, Mathf.Max(0, area.childCount - 1));
                    }
                }
                bool on = alpha > 0.01f;
                if (tag.rect.gameObject.activeSelf != on) tag.rect.gameObject.SetActive(on);
                if (!on) continue;

                if (tag.group != null && Mathf.Abs(tag.lastAlpha - alpha) > 0.01f)
                {
                    tag.group.alpha = alpha;
                    tag.lastAlpha = alpha;
                }
                if (desiredSibling >= 0 && desiredSibling != tag.lastSiblingIndex)
                {
                    tag.rect.SetSiblingIndex(desiredSibling);
                    tag.lastSiblingIndex = desiredSibling;
                }

                var def = TownDatabase.GetNpc(agent.npcId);
                string titleStr = def != null ? $"<b>{TownDatabase.NpcName(def.id)}</b>  ·  {GameManager.RoleOf(def.id)}" : agent.npcId;
                if (tag.title != null && (languageDirty || titleStr != tag.lastTitle))
                {
                    tag.title.text = titleStr;
                    tag.lastTitle = titleStr;
                }
                if (tag.activity != null)
                {
                    if (tag.lastShowActivity != showActivity)
                    {
                        tag.activity.gameObject.SetActive(showActivity);
                        tag.lastShowActivity = showActivity;
                    }
                    if (showActivity)
                    {
                        string actStr = agent.IsMoving && agent.CurrentLocation != null
                            ? (GameLocalization.IsChinese
                                ? $"前往{TownDatabase.LocationName(agent.CurrentLocation)}"
                                : $"On the way to {TownDatabase.LocationName(agent.CurrentLocation)}")
                            : ActivityCatalog.Label(agent.CurrentActivity);
                        if (languageDirty || actStr != tag.lastActivity)
                        {
                            tag.activity.text = actStr;
                            tag.lastActivity = actStr;
                        }
                    }
                }
            }
            languageDirty = false;
        }

        Tag Get(NpcAgent agent)
        {
            if (tags.TryGetValue(agent, out var tag) && tag.rect != null) return tag;
            if (tagTemplate == null) return null;
            var copy = Instantiate(tagTemplate, area);
            copy.name = "Tag_" + agent.npcId;
            copy.sizeDelta = new Vector2(310f, 54f);
            RuntimeUiFactory.Panel(copy.gameObject, RuntimeUiFactory.DarkGlass, raycast: false, shadow: true);
            GameLocalization.ApplyFontToHierarchy(copy);
            tag = new Tag
            {
                rect = copy,
                group = copy.GetComponent<CanvasGroup>(),
                title = FindText(copy, "Title"),
                activity = FindText(copy, "Activity"),
                lastShowActivity = !showActivity,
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
