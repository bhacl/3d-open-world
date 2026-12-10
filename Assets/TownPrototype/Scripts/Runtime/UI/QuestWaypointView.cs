using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Triple-layer visual quest guidance cursor:
    ///  1. 3D floating glowing crystal beacon + soft vertical light pillar + pulsing ground ring at the live target
    ///  2. 3D glowing directional compass chevron around the player's feet pointing straight toward the target
    ///  3. Screen-space HUD waypoint marker (floats over on-screen target or clamps cleanly to screen edge with rotated arrow + live distance)
    /// Also provides a subtle clickable switch-target bar (or [G] key) when multiple quests are active.
    /// </summary>
    public sealed class QuestWaypointView : MonoBehaviour
    {
        static readonly Color MainGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        static readonly Color SideMint = new Color(0.20f, 0.88f, 0.66f, 1f);
        static readonly Color BeaconCore = new Color(1.00f, 0.98f, 0.86f, 1f);

        static Sprite cachedArrowSprite;

        RectTransform canvasRect;
        RectTransform markerRoot, markerArrowPivot;
        Image markerBadgeBg, markerArrowImg, barAccent;
        Text markerIconText, markerDistText, barText;
        GameObject markerGo, barGo;

        // World-space 3D visuals
        Transform worldBeaconRoot, beaconDiamond, beaconRing, beaconBeam;
        Transform footArrowRoot;
        Material beaconMat, beamMat, footArrowMat, footOutlineMat;
        bool footArrowWasActive;

        string preferredTargetId;
        bool visible = true;
        float animTime;
        bool lastIsMain = true;
        QuestWaypointTarget activeTarget;
        int activeCount;
        int lastDistRounded = -1;
        string lastBarText;

        static Sprite ArrowSprite
        {
            get
            {
                if (cachedArrowSprite != null) return cachedArrowSprite;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "RuntimeWaypointArrowSprite",
                };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (float)y / (size - 1); // 0 bottom .. 1 tip
                    float halfW = (1f - ny) * 0.44f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = Mathf.Abs((float)x / (size - 1) - 0.5f);
                        float edge = (halfW - nx) * size * 0.45f;
                        float notch = ny < 0.20f ? (ny - 0.12f) * size * 0.45f : 1f;
                        float a = Mathf.Clamp01(Mathf.Min(edge + 0.5f, notch + 0.5f));
                        px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                cachedArrowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return cachedArrowSprite;
            }
        }

        public static QuestWaypointView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_QuestWaypoint", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<QuestWaypointView>();
            view.canvasRect = canvasRoot as RectTransform;
            view.BuildUi();
            view.BuildWorldVisuals();
            return view;
        }

        void OnEnable()
        {
            GameLocalization.Changed += ApplyFonts;
        }

        void OnDisable()
        {
            GameLocalization.Changed -= ApplyFonts;
        }

        void ApplyFonts()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        void OnDestroy()
        {
            if (worldBeaconRoot != null) Destroy(worldBeaconRoot.gameObject);
            if (footArrowRoot != null) Destroy(footArrowRoot.gameObject);
        }

        void BuildUi()
        {
            // 1. Floating screen-space / edge-clamped waypoint marker
            markerGo = RuntimeUiFactory.Node("WaypointMarker", transform);
            markerRoot = (RectTransform)markerGo.transform;
            markerRoot.anchorMin = markerRoot.anchorMax = new Vector2(0.5f, 0.5f);
            markerRoot.pivot = new Vector2(0.5f, 0.5f);
            markerRoot.sizeDelta = new Vector2(180f, 84f);

            var badgeGo = RuntimeUiFactory.Node("Badge", markerRoot);
            RuntimeUiFactory.Place(badgeGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            markerBadgeBg = badgeGo.AddComponent<Image>();
            markerBadgeBg.sprite = ResponsiveViewportAdapter.CircleSprite;
            markerBadgeBg.color = MainGold;
            markerBadgeBg.raycastTarget = false;
            var bShadow = badgeGo.AddComponent<Shadow>();
            bShadow.effectColor = new Color(0f, 0f, 0f, 0.40f);
            bShadow.effectDistance = new Vector2(0f, -3f);

            var innerGo = RuntimeUiFactory.Node("InnerCircle", badgeGo.transform);
            RuntimeUiFactory.Place(innerGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = ResponsiveViewportAdapter.CircleSprite;
            innerImg.color = new Color(0.18f, 0.13f, 0.10f, 0.90f);
            innerImg.raycastTarget = false;

            markerIconText = RuntimeUiFactory.Label(innerGo.transform, "Icon", "★", 22, MainGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(markerIconText.gameObject, Vector2.zero, Vector2.zero);

            // Rotating edge directional arrow orbiting the circular badge
            var pivotGo = RuntimeUiFactory.Node("ArrowPivot", badgeGo.transform);
            markerArrowPivot = (RectTransform)pivotGo.transform;
            RuntimeUiFactory.Place(pivotGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
            var arrowGo = RuntimeUiFactory.Node("Arrow", markerArrowPivot);
            RuntimeUiFactory.Place(arrowGo, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(26f, 22f));
            markerArrowImg = arrowGo.AddComponent<Image>();
            markerArrowImg.sprite = ArrowSprite;
            markerArrowImg.color = MainGold;
            markerArrowImg.raycastTarget = false;

            // Crisp pill label under the badge showing distance & short name
            var pillGo = RuntimeUiFactory.Node("DistPill", markerRoot);
            RuntimeUiFactory.Place(pillGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 18f), new Vector2(200f, 30f));
            RuntimeUiFactory.Panel(pillGo, new Color(0.15f, 0.11f, 0.08f, 0.84f), raycast: false, shadow: false);
            markerDistText = RuntimeUiFactory.Label(pillGo.transform, "Text", "", 17, RuntimeUiFactory.Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            markerDistText.horizontalOverflow = HorizontalWrapMode.Overflow;
            RuntimeUiFactory.Stretch(markerDistText.gameObject, new Vector2(8f, 0f), new Vector2(-8f, 0f));

            // 2. Clickable tracking bar (bottom-center on desktop, or cleanly tucked under top-right Quest tracker so touch users can tap to switch quests!)
            barGo = RuntimeUiFactory.Node("WaypointTrackBar", transform);
            RuntimeUiFactory.Place(barGo, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -196f), new Vector2(440f, 46f));
            var barBg = RuntimeUiFactory.Panel(barGo, new Color(0.18f, 0.13f, 0.10f, 0.84f), raycast: true, shadow: true);
            var barBtn = barGo.AddComponent<Button>();
            barBtn.targetGraphic = barBg;
            barBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            barBtn.onClick.AddListener(CycleTarget);

            var dotGo = RuntimeUiFactory.Node("Dot", barGo.transform);
            RuntimeUiFactory.Place(dotGo, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(16f, 16f));
            barAccent = dotGo.AddComponent<Image>();
            barAccent.sprite = ResponsiveViewportAdapter.CircleSprite;
            barAccent.color = MainGold;
            barAccent.raycastTarget = false;

            barText = RuntimeUiFactory.Label(barGo.transform, "Label", "", 18, RuntimeUiFactory.Cream, TextAnchor.MiddleLeft, FontStyle.Bold);
            barText.resizeTextForBestFit = true;
            barText.resizeTextMinSize = 13;
            barText.resizeTextMaxSize = 18;
            RuntimeUiFactory.Stretch(barText.gameObject, new Vector2(40f, 4f), new Vector2(-12f, -4f));

            markerGo.SetActive(false);
            barGo.SetActive(false);
            ApplyFonts();
        }

        void BuildWorldVisuals()
        {
            beaconMat = MakeEmissiveMat(MainGold, 1.8f, transparent: false);
            beamMat = MakeEmissiveMat(new Color(MainGold.r, MainGold.g, MainGold.b, 0.22f), 1.3f, transparent: true);
            footArrowMat = MakeEmissiveMat(MainGold, 1.8f, transparent: false);
            footOutlineMat = MakeEmissiveMat(new Color(0.24f, 0.16f, 0.10f, 1f), 0.25f, transparent: false);

            // 1. World 3D floating sleek crystal pointer + pulsing ring + vertical light beam
            worldBeaconRoot = new GameObject("[QuestBeacon3D]").transform;

            // Vertical soft beacon beam
            var beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beamGo.name = "LightBeam";
            Destroy(beamGo.GetComponent<Collider>());
            beamGo.transform.SetParent(worldBeaconRoot, false);
            beamGo.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            beamGo.transform.localScale = new Vector3(0.18f, 3.8f, 0.18f);
            var beamRend = beamGo.GetComponent<MeshRenderer>();
            if (beamMat != null) beamRend.sharedMaterial = beamMat;
            beamRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamRend.receiveShadows = false;
            beaconBeam = beamGo.transform;

            // Floating rotating sleek vertical crystal gem (compact & graceful, never obscures NPCs)
            beaconDiamond = new GameObject("Diamond").transform;
            beaconDiamond.SetParent(worldBeaconRoot, false);
            var dCrystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(dCrystal.GetComponent<Collider>());
            dCrystal.transform.SetParent(beaconDiamond, false);
            dCrystal.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            dCrystal.transform.localScale = new Vector3(0.19f, 0.28f, 0.19f);
            var dRend = dCrystal.GetComponent<MeshRenderer>();
            if (beaconMat != null) dRend.sharedMaterial = beaconMat;
            dRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var innerStar = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(innerStar.GetComponent<Collider>());
            innerStar.transform.SetParent(beaconDiamond, false);
            innerStar.transform.localScale = Vector3.one * 0.16f;
            var starMat = MakeEmissiveMat(BeaconCore, 2.2f, false);
            if (starMat != null) innerStar.GetComponent<MeshRenderer>().sharedMaterial = starMat;

            // Ground pulsing ring (12 neat glowing dots)
            beaconRing = new GameObject("GroundRing").transform;
            beaconRing.SetParent(worldBeaconRoot, false);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(beaconRing, false);
                dot.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.72f, 0.08f, Mathf.Sin(a) * 0.72f);
                dot.transform.localScale = new Vector3(0.13f, 0.045f, 0.13f);
                var r = dot.GetComponent<MeshRenderer>();
                if (beaconMat != null) r.sharedMaterial = beaconMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 2. Player foot 3D directional compass arrow pointing cleanly forward along +Z
            footArrowRoot = new GameObject("[QuestFootArrow3D]").transform;
            var chevron = new GameObject("Chevron").transform;
            chevron.SetParent(footArrowRoot, false);
            chevron.localPosition = new Vector3(0f, 0.16f, 1.25f);
            // Crisp dark rim base underneath so the golden arrow pops vividly on bright cobbles
            MakeArrowPiece(chevron, "OutlineL", new Vector3(-0.14f, -0.025f, -0.04f), new Vector3(0.12f, 0.03f, 0.42f), new Vector3(0f, 38f, 0f), footOutlineMat);
            MakeArrowPiece(chevron, "OutlineR", new Vector3(0.14f, -0.025f, -0.04f), new Vector3(0.12f, 0.03f, 0.42f), new Vector3(0f, -38f, 0f), footOutlineMat);
            MakeArrowPiece(chevron, "OutlineShaft", new Vector3(0f, -0.025f, -0.22f), new Vector3(0.13f, 0.03f, 0.34f), Vector3.zero, footOutlineMat);
            // Bright glowing symmetric arrow head + shaft
            MakeArrowPiece(chevron, "WingL", new Vector3(-0.13f, 0.01f, -0.04f), new Vector3(0.085f, 0.045f, 0.36f), new Vector3(0f, 38f, 0f), footArrowMat);
            MakeArrowPiece(chevron, "WingR", new Vector3(0.13f, 0.01f, -0.04f), new Vector3(0.085f, 0.045f, 0.36f), new Vector3(0f, -38f, 0f), footArrowMat);
            MakeArrowPiece(chevron, "Shaft", new Vector3(0f, 0.01f, -0.20f), new Vector3(0.09f, 0.045f, 0.30f), Vector3.zero, footArrowMat);
            MakeArrowPiece(chevron, "Tip", new Vector3(0f, 0.015f, 0.10f), new Vector3(0.11f, 0.05f, 0.11f), new Vector3(0f, 45f, 0f), footArrowMat);

            worldBeaconRoot.gameObject.SetActive(false);
            footArrowRoot.gameObject.SetActive(false);
        }

        void MakeArrowPiece(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material MakeEmissiveMat(Color color, float emissionIntensity, bool transparent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("TownPrototype/ChibiToon")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("UI/Default")
                         ?? Shader.Find("Unlit/Color")
                         ?? Shader.Find("Standard");
            if (shader == null) return null;
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emissionIntensity);
            }
            if (transparent)
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
            }
            return m;
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (!show) HideAllVisuals();
        }

        public void CycleTarget()
        {
            var gm = GameManager.Instance;
            if (gm?.Session?.World == null) return;
            var all = QuestWaypointResolver.GetAllActiveTargets(gm.Session.World);
            if (all.Count <= 1) return;
            int curIdx = 0;
            for (int i = 0; i < all.Count; i++)
                if (activeTarget != null && all[i].id == activeTarget.id) { curIdx = i; break; }
            var next = all[(curIdx + 1) % all.Count];
            preferredTargetId = next.id;
            activeTarget = next;
            gm.ShowToast(GameLocalization.IsChinese
                ? $"任务指引已切换：{next.actionHint}"
                : $"Tracking: {next.actionHint}");
        }

        void HideAllVisuals()
        {
            if (markerGo != null && markerGo.activeSelf) markerGo.SetActive(false);
            if (barGo != null && barGo.activeSelf) barGo.SetActive(false);
            if (worldBeaconRoot != null && worldBeaconRoot.gameObject.activeSelf) worldBeaconRoot.gameObject.SetActive(false);
            if (footArrowRoot != null && footArrowRoot.gameObject.activeSelf) footArrowRoot.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (!visible || gm == null || !gm.IsReady || gm.Session == null || gm.InHomeScreen || gm.IsPausedOrMenu ||
                (gm.Dialogue != null && gm.Dialogue.IsOpen))
            {
                HideAllVisuals();
                return;
            }

            var w = gm.Session.World;
            var all = QuestWaypointResolver.GetAllActiveTargets(w);
            activeCount = all.Count;
            activeTarget = QuestWaypointResolver.PickActiveTarget(w, preferredTargetId);
            if (activeTarget == null || !TryResolveWorldPosition(activeTarget, gm.Player != null ? gm.Player.transform.position : Vector3.zero, out Vector3 worldPos, out bool isNpc))
            {
                HideAllVisuals();
                return;
            }

            animTime += Time.deltaTime;
            UpdateAccentColors(activeTarget.isMainQuest);

            Vector3 playerPos = gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            Vector3 toTarget = worldPos - playerPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            // 1. Update 3D floating crystal beacon + beam + pulsing ground ring
            if (worldBeaconRoot != null)
            {
                worldBeaconRoot.gameObject.SetActive(true);
                worldBeaconRoot.position = worldPos;
                float bobY = (isNpc ? 3.05f : 1.85f) + Mathf.Sin(animTime * 3.4f) * 0.14f;
                beaconDiamond.localPosition = new Vector3(0f, bobY, 0f);
                beaconDiamond.localRotation = Quaternion.Euler(0f, animTime * 95f, 0f);
                float pulse = 1f + Mathf.Sin(animTime * 4f) * 0.12f;
                beaconRing.localScale = new Vector3(pulse, 1f, pulse);
                beaconRing.localRotation = Quaternion.Euler(0f, -animTime * 35f, 0f);
                // Show light pillar when target is further than 5m so it's easy to spot from across town
                beaconBeam.gameObject.SetActive(dist > 5.0f);
            }

            // 2. Update 3D player foot directional compass arrow
            if (footArrowRoot != null && gm.Player != null)
            {
                bool showArrow = dist > 2.4f;
                footArrowRoot.gameObject.SetActive(showArrow);
                if (showArrow)
                {
                    bool jumped = (footArrowRoot.position - playerPos).sqrMagnitude > 6f;
                    footArrowRoot.position = playerPos;
                    var lookRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    if (!footArrowWasActive || jumped || Quaternion.Angle(footArrowRoot.rotation, lookRot) > 95f)
                        footArrowRoot.rotation = lookRot;
                    else
                        footArrowRoot.rotation = Quaternion.Slerp(footArrowRoot.rotation, lookRot, 1f - Mathf.Exp(-18f * Time.deltaTime));
                    float bounce = 1f + Mathf.Sin(animTime * 5.2f) * 0.08f;
                    footArrowRoot.localScale = new Vector3(bounce, 1f, bounce);
                }
                footArrowWasActive = showArrow;
            }

            // 3. Update screen-space / edge-clamped HUD waypoint cursor (comfortably above NPC name tags)
            UpdateScreenMarker(worldPos + Vector3.up * (isNpc ? 3.25f : 2.10f), dist);

            // 4. Update clickable tracking bar under top-right quest card
            if (barGo != null)
            {
                barGo.SetActive(true);
                bool isTouch = gm.TouchControls != null;
                string switchHint = activeCount > 1
                    ? (isTouch ? GameLocalization.T(" · Tap to switch", " · 点按切换") : GameLocalization.T(" · [G] Next", " · [G] 切换"))
                    : string.Empty;
                string nextBarText = $"{activeTarget.actionHint} ({Mathf.RoundToInt(dist)}m){switchHint}";
                if (nextBarText != lastBarText)
                {
                    barText.text = nextBarText;
                    lastBarText = nextBarText;
                }
            }
        }

        void UpdateAccentColors(bool isMain)
        {
            if (isMain == lastIsMain && beaconMat != null) return;
            lastIsMain = isMain;
            Color c = isMain ? MainGold : SideMint;
            if (markerBadgeBg != null) markerBadgeBg.color = c;
            if (markerArrowImg != null) markerArrowImg.color = c;
            if (markerIconText != null)
            {
                markerIconText.color = c;
                markerIconText.text = isMain ? "★" : "◆";
            }
            if (barAccent != null) barAccent.color = c;
            if (beaconMat != null)
            {
                if (beaconMat.HasProperty("_BaseColor")) beaconMat.SetColor("_BaseColor", c);
                if (beaconMat.HasProperty("_EmissionColor")) beaconMat.SetColor("_EmissionColor", c * 2.2f);
            }
            if (beamMat != null)
            {
                var bc = new Color(c.r, c.g, c.b, 0.24f);
                if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", bc);
                if (beamMat.HasProperty("_EmissionColor")) beamMat.SetColor("_EmissionColor", c * 1.4f);
            }
            if (footArrowMat != null)
            {
                if (footArrowMat.HasProperty("_BaseColor")) footArrowMat.SetColor("_BaseColor", c);
                if (footArrowMat.HasProperty("_EmissionColor")) footArrowMat.SetColor("_EmissionColor", c * 2.0f);
            }
        }

        void UpdateScreenMarker(Vector3 worldAnchor, float distMeters)
        {
            var cam = NpcVisibilityChecker.ActiveGameplayCamera();
            if (cam == null || canvasRect == null)
            {
                markerGo.SetActive(false);
                return;
            }

            markerGo.SetActive(true);
            Vector3 sp = cam.WorldToScreenPoint(worldAnchor);
            bool behind = sp.z < 0f;
            if (behind)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 fromCenter = new Vector2(sp.x, sp.y) - screenCenter;
            float marginX = Screen.width * 0.08f;
            float marginY = Screen.height * 0.14f;
            float maxX = Screen.width * 0.5f - marginX;
            float maxY = Screen.height * 0.5f - marginY;

            bool offScreen = behind || Mathf.Abs(fromCenter.x) > maxX || Mathf.Abs(fromCenter.y) > maxY;
            Vector2 clampedScreenPos;
            if (offScreen)
            {
                if (fromCenter.sqrMagnitude < 0.01f) fromCenter = Vector2.up;
                float scaleX = maxX / Mathf.Max(0.001f, Mathf.Abs(fromCenter.x));
                float scaleY = maxY / Mathf.Max(0.001f, Mathf.Abs(fromCenter.y));
                float t = Mathf.Min(scaleX, scaleY);
                clampedScreenPos = screenCenter + fromCenter * t;
                float angleDeg = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg - 90f;
                markerArrowPivot.gameObject.SetActive(true);
                markerArrowPivot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }
            else
            {
                clampedScreenPos = new Vector2(sp.x, sp.y);
                markerArrowPivot.gameObject.SetActive(false);
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, clampedScreenPos, null, out var localPt);
            markerRoot.anchoredPosition = localPt;
            int rounded = Mathf.RoundToInt(distMeters);
            if (rounded != lastDistRounded)
            {
                markerDistText.text = $"{rounded}m";
                lastDistRounded = rounded;
            }
        }

        static bool TryResolveWorldPosition(QuestWaypointTarget t, Vector3 playerPos, out Vector3 worldPos, out bool isNpc)
        {
            worldPos = Vector3.zero;
            isNpc = false;

            if (t.kind == WaypointTargetKind.Npc)
            {
                var agent = NpcAgent.Find(t.targetId);
                if (agent != null && !agent.IsHidden && agent.gameObject.activeInHierarchy)
                {
                    worldPos = agent.transform.position;
                    isNpc = true;
                    return true;
                }
            }
            else if (t.kind == WaypointTargetKind.Pickup)
            {
                foreach (var inter in Interactable.All)
                {
                    if (inter != null && inter.kind == InteractionKind.Pickup && inter.targetId == t.targetId && inter.gameObject.activeInHierarchy)
                    {
                        worldPos = inter.Position;
                        return true;
                    }
                }
            }
            else if (t.kind == WaypointTargetKind.Workbench)
            {
                foreach (var inter in Interactable.All)
                {
                    if (inter != null && inter.kind == InteractionKind.Craft && inter.gameObject.activeInHierarchy)
                    {
                        worldPos = inter.Position;
                        return true;
                    }
                }
            }
            else if (t.kind == WaypointTargetKind.BridgeRepair)
            {
                foreach (var inter in Interactable.All)
                {
                    if (inter != null && inter.kind == InteractionKind.BridgeRepair && inter.gameObject.activeInHierarchy)
                    {
                        worldPos = inter.Position;
                        return true;
                    }
                }
            }
            else if (t.kind == WaypointTargetKind.GatherTimber)
            {
                float bestDist = float.MaxValue;
                bool found = false;
                foreach (var inter in Interactable.All)
                {
                    if (inter == null || inter.kind != InteractionKind.Gather || inter.GatherNode == null) continue;
                    if (inter.GatherNode.itemId != "timber" || !inter.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(playerPos, inter.Position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        worldPos = inter.Position;
                        found = true;
                    }
                }
                if (found) return true;
            }

            // Fallback to LocationAnchor by targetId or fallbackLocationId
            string locId = t.kind == WaypointTargetKind.Location ? t.targetId : t.fallbackLocationId;
            if (!string.IsNullOrEmpty(locId))
            {
                var anchor = LocationAnchor.Find(locId);
                if (anchor != null)
                {
                    worldPos = anchor.transform.position;
                    return true;
                }
            }
            return false;
        }
    }
}
