using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TownPrototype
{
    internal enum TouchAction { Interact, Attack, Dodge, Inventory, Pause, Advance, Cancel, Mount, QuestLog, ToggleView }

    public enum TouchModePreference
    {
        Auto = 0,
        ForceOn = 1,
        ForceOff = 2,
    }

    /// <summary>
    /// Mobile &amp; touch-screen HUD:
    ///  - Dynamic floating circular joystick on the left (pushing outer ring auto-sprints)
    ///  - Right-side swipe camera rotation + two-finger pinch zoom
    ///  - Ergonomic circular thumb-arc action cluster (dynamic Interact label + Attack, Dodge, Mount)
    ///  - Compact top-center utility pill bar (Bag, Quests, View 3D/Top, Fullscreen/Landscape, Menu) avoiding QuestLog overlap
    ///  - Tap-to-advance dialogue overlay + real WebGL CSS safe-area inset support
    /// </summary>
    public sealed class TouchControlsView : MonoBehaviour
    {
        static readonly Color CircleIdleBg = new Color(0.15f, 0.11f, 0.08f, 0.52f);
        static readonly Color CircleAccentBg = new Color(0.24f, 0.49f, 0.30f, 0.90f);
        static readonly Color CircleAttackBg = new Color(0.66f, 0.26f, 0.18f, 0.85f);
        static readonly Color CircleSecondaryBg = new Color(0.23f, 0.17f, 0.12f, 0.78f);
        static readonly Color PillBg = new Color(0.16f, 0.12f, 0.09f, 0.76f);
        static readonly Color StickKnobIdle = new Color(0.96f, 0.92f, 0.84f, 0.85f);
        static readonly Color StickKnobSprint = new Color(0.98f, 0.84f, 0.45f, 0.96f);

        readonly int[] pressFrames = new int[(int)TouchAction.ToggleView + 1];
        RectTransform safeArea, stickZone, stickBase, thumb, topBar, actionCluster;
        Image stickBaseImg, thumbImg, interactBg, mountBg;
        Text interactLabel, mountLabel;
        GameObject gameplay, dialogue, continueButton, reportClose, tapAdvanceOverlay;
        Button interactButton, fullscreenButton;

        Vector2 move, lookDelta, stickRestPos;
        float zoomDelta;
        bool isRunning;
        Vector2Int lastResolution;
        Vector4 lastInsets;
        bool lastPortrait;
        bool lastStickInDialogue;
        float nextInsetPollTime;

        public const string PrefTouchModeKey = "TownPrototype.TouchMode";
        static TouchModePreference touchMode = TouchModePreference.Auto;
        static bool touchModeLoaded;

        public static event Action<TouchModePreference> TouchModeChanged;

        public static TouchModePreference TouchMode
        {
            get
            {
                if (!touchModeLoaded)
                {
                    touchModeLoaded = true;
                    touchMode = (TouchModePreference)Mathf.Clamp(PlayerPrefs.GetInt(PrefTouchModeKey, 0), 0, 2);
                }
                return touchMode;
            }
        }

        public static void SetTouchMode(TouchModePreference mode, bool save = true)
        {
            touchModeLoaded = true;
            touchMode = mode;
            if (save)
            {
                PlayerPrefs.SetInt(PrefTouchModeKey, (int)mode);
                PlayerPrefs.Save();
            }
            TouchModeChanged?.Invoke(mode);
        }

        public static TouchModePreference CycleTouchMode(bool save = true)
        {
            var next = (TouchModePreference)(((int)TouchMode + 1) % 3);
            SetTouchMode(next, save);
            return next;
        }

        public static string TouchModeButtonLabel()
        {
            switch (TouchMode)
            {
                case TouchModePreference.ForceOn: return GameLocalization.T("Touch Controls: Always On (Tap)", "触屏摇杆：强制开启（点击切换）");
                case TouchModePreference.ForceOff: return GameLocalization.T("Touch Controls: Off (Tap)", "触屏摇杆：关闭（点击切换）");
                default: return GameLocalization.T("Touch Controls: Auto (Tap)", "触屏摇杆：自动识别（点击切换）");
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int TownPrototype_EnableTouchCanvas();
        [DllImport("__Internal")] static extern int TownPrototype_HasTouchOccurred();
#endif

        public static bool IsTouchDevice()
        {
            if (TouchMode == TouchModePreference.ForceOn) return true;
            if (TouchMode == TouchModePreference.ForceOff) return false;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return TownPrototype_EnableTouchCanvas() != 0; }
            catch (Exception) { return Application.isMobilePlatform; }
#else
            return Application.isMobilePlatform;
#endif
        }

        public static bool HasRuntimeTouchOccurred()
        {
            if (TouchMode == TouchModePreference.ForceOn) return true;
            if (TouchMode == TouchModePreference.ForceOff) return false;
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (TownPrototype_HasTouchOccurred() != 0) return true;
            }
            catch (Exception) { }
#endif
            if (UnityEngine.InputSystem.Touchscreen.current != null &&
                UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed)
                return true;
            return false;
        }

        internal Vector2 Move => move;
        internal bool IsRunning => isRunning;

        internal Vector2 ConsumeLook()
        {
            var delta = lookDelta;
            lookDelta = Vector2.zero;
            return delta;
        }

        internal float ConsumeZoom()
        {
            float z = zoomDelta;
            zoomDelta = 0f;
            return z;
        }

        internal void TriggerAction(TouchAction action)
        {
            pressFrames[(int)action] = Time.frameCount + 1;
        }

        internal bool Pressed(TouchAction action) =>
            isActiveAndEnabled && pressFrames[(int)action] > 0 && pressFrames[(int)action] == Time.frameCount;

        public static TouchControlsView Create(Transform canvas)
        {
            var root = RuntimeUiFactory.Node("UI_TouchControls", canvas);
            RuntimeUiFactory.Stretch(root, Vector2.zero, Vector2.zero);
            var view = root.AddComponent<TouchControlsView>();
            view.Build();
            return view;
        }

        void Build()
        {
            safeArea = (RectTransform)RuntimeUiFactory.Node("SafeArea", transform).transform;
            RuntimeUiFactory.Stretch(safeArea.gameObject, Vector2.zero, Vector2.zero);

            gameplay = RuntimeUiFactory.Node("Gameplay", safeArea);
            RuntimeUiFactory.Stretch(gameplay, Vector2.zero, Vector2.zero);

            // Right half: camera look drag + two-finger pinch zoom (placed first so buttons stay on top)
            var lookArea = RuntimeUiFactory.Node("LookArea", gameplay.transform);
            var lookRect = (RectTransform)lookArea.transform;
            lookRect.anchorMin = new Vector2(0.42f, 0f);
            lookRect.anchorMax = new Vector2(1f, 1f);
            lookRect.offsetMin = lookRect.offsetMax = Vector2.zero;
            RuntimeUiFactory.Panel(lookArea, Color.clear, shadow: false);
            lookArea.AddComponent<TouchLookAndZoomSurface>().Bind(
                delta => lookDelta += delta,
                zoom => zoomDelta += zoom);

            // Left floating joystick lives directly under safeArea so it remains usable during dialogue to walk away & auto-close!
            var zoneGo = RuntimeUiFactory.Node("MoveStickZone", safeArea);
            stickZone = (RectTransform)zoneGo.transform;
            stickZone.anchorMin = new Vector2(0f, 0f);
            stickZone.anchorMax = new Vector2(0.45f, 0.70f);
            stickZone.offsetMin = stickZone.offsetMax = Vector2.zero;
            RuntimeUiFactory.Panel(zoneGo, Color.clear, shadow: false);

            stickRestPos = new Vector2(168f, 162f);
            var baseGo = RuntimeUiFactory.Node("MoveStick", stickZone);
            stickBase = (RectTransform)baseGo.transform;
            RuntimeUiFactory.Place(baseGo, Vector2.zero, new Vector2(0.5f, 0.5f), stickRestPos, new Vector2(228f, 228f));
            stickBaseImg = MakeCircleGraphic(baseGo, CircleIdleBg, raycast: false);

            var innerRing = RuntimeUiFactory.Node("InnerRing", stickBase);
            RuntimeUiFactory.Place(innerRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            MakeCircleGraphic(innerRing, new Color(1f, 0.96f, 0.88f, 0.12f), raycast: false);

            var thumbGo = RuntimeUiFactory.Node("Thumb", stickBase);
            thumb = (RectTransform)thumbGo.transform;
            RuntimeUiFactory.Place(thumbGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));
            thumbImg = MakeCircleGraphic(thumbGo, StickKnobIdle, raycast: false);

            zoneGo.AddComponent<TouchDragSurface>().Bind(BeginFloatingStick, (pt, _) => UpdateFloatingStick(pt), EndFloatingStick);

            // Compact top-center utility bar (completely clear of DateDisplay on top-left & QuestLog on top-right)
            var barGo = RuntimeUiFactory.Node("TopUtilityBar", gameplay.transform);
            topBar = (RectTransform)barGo.transform;
            RuntimeUiFactory.Place(barGo, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(640f, 58f));
            var hlg = barGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            AddTopPill(topBar, "Bag", "背包", TouchAction.Inventory);
            AddTopPill(topBar, "Quests", "任务", TouchAction.QuestLog);
            AddTopPill(topBar, "View", "视角", TouchAction.ToggleView);
            AddTopPill(topBar, "Menu", "设置", TouchAction.Pause);
#if UNITY_WEBGL || UNITY_EDITOR
            fullscreenButton = AddTopCustomPill(topBar, "Landscape", "横屏", () => GraphicsQualityManager.RequestLandscapeFullscreen());
            fullscreenButton.gameObject.SetActive(Application.platform == RuntimePlatform.WebGLPlayer);
#endif

            // Bottom-right ergonomic thumb arc cluster
            var clusterGo = RuntimeUiFactory.Node("ActionCluster", gameplay.transform);
            actionCluster = (RectTransform)clusterGo.transform;
            RuntimeUiFactory.Place(clusterGo, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 34f), new Vector2(360f, 340f));

            // Main interact circle (bottom-right sweet spot)
            (interactButton, interactLabel, interactBg) = AddCircleButton(actionCluster, "Interact", "交互",
                new Vector2(-92f, 96f), 146f, 28, CircleSecondaryBg, TouchAction.Interact);
            // Attack (left of interact)
            AddCircleButton(actionCluster, "Attack", "攻击",
                new Vector2(-246f, 68f), 112f, 24, CircleAttackBg, TouchAction.Attack);
            // Dodge (upper-left arc)
            AddCircleButton(actionCluster, "Dodge", "闪避",
                new Vector2(-218f, 206f), 104f, 23, CircleSecondaryBg, TouchAction.Dodge);
            // Mount (above interact)
            (_, mountLabel, mountBg) = AddCircleButton(actionCluster, "Mount", "坐骑",
                new Vector2(-84f, 250f), 104f, 23, CircleSecondaryBg, TouchAction.Mount);

            // Dialogue touch overlay: keep clean (dialogue card itself is tappable to advance; left joystick moves away to close).
            dialogue = RuntimeUiFactory.Node("Dialogue", safeArea);
            RuntimeUiFactory.Stretch(dialogue, Vector2.zero, Vector2.zero);
            tapAdvanceOverlay = null;
            continueButton = null;

            reportClose = AddTopCustomPill(safeArea, "Close", "关闭晨报", () => TriggerAction(TouchAction.Cancel), CircleAttackBg).gameObject;
            RuntimeUiFactory.Place(reportClose, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(170f, 64f));

            Show(false, false, false, false, false);
        }

        static Image MakeCircleGraphic(GameObject go, Color color, bool raycast)
        {
            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.sprite = ResponsiveViewportAdapter.CircleSprite;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        (Button btn, Text label, Image bg) AddCircleButton(Transform parent, string english, string chinese,
            Vector2 anchoredPos, float diameter, int fontSize, Color color, TouchAction action)
        {
            var go = RuntimeUiFactory.Node("Btn_" + english, parent);
            RuntimeUiFactory.Place(go, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(diameter, diameter));
            var bg = MakeCircleGraphic(go, color, raycast: true);
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
            sh.effectDistance = new Vector2(0f, -4f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
            btn.colors = colors;
            btn.onClick.AddListener(() => TriggerAction(action));

            var lbl = RuntimeUiFactory.Label(go.transform, "Label", GameLocalization.T(english, chinese), fontSize, RuntimeUiFactory.Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(lbl.gameObject, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            lbl.gameObject.AddComponent<TouchControlLabel>().Bind(lbl, english, chinese);
            return (btn, lbl, bg);
        }

        Button AddTopPill(Transform parent, string english, string chinese, TouchAction action, Color? bgColor = null) =>
            AddTopCustomPill(parent, english, chinese, () => TriggerAction(action), bgColor);

        Button AddTopCustomPill(Transform parent, string english, string chinese, Action onClick, Color? bgColor = null)
        {
            var (button, label, _) = RuntimeUiFactory.MakeButton(parent, "Pill_" + english, GameLocalization.T(english, chinese),
                bgColor ?? PillBg, RuntimeUiFactory.Cream, 56f, 22, onClick);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            label.gameObject.AddComponent<TouchControlLabel>().Bind(label, english, chinese);
            return button;
        }

        internal void Show(bool inGame, bool inDialogue, bool canAdvance, bool canInteract, bool reportOpen,
            Interactable currentTarget = null, bool isMounted = false)
        {
            bool show = inGame || inDialogue || reportOpen;
            if (gameObject.activeSelf != show)
            {
                gameObject.SetActive(show);
                if (show) transform.SetAsLastSibling();
            }
            bool allowMoveStick = inGame || inDialogue;
            if (!inGame)
            {
                lookDelta = Vector2.zero;
                zoomDelta = 0f;
            }
            if (!allowMoveStick)
            {
                EndFloatingStick();
            }
            if (!show) return;

            gameplay.SetActive(inGame);
            dialogue.SetActive(inDialogue);
            if (stickZone != null)
            {
                stickZone.gameObject.SetActive(allowMoveStick);
                // During dialogue, keep the left joystick cleanly ABOVE the bottom dialogue card so tapping the box & walking away never clash!
                Vector2 targetMin = inDialogue ? new Vector2(0f, 0.34f) : new Vector2(0f, 0f);
                Vector2 targetMax = inDialogue ? new Vector2(0.36f, 0.78f) : new Vector2(0.45f, 0.70f);
                if (stickZone.anchorMin != targetMin || stickZone.anchorMax != targetMax)
                {
                    stickZone.anchorMin = targetMin;
                    stickZone.anchorMax = targetMax;
                    lastStickInDialogue = inDialogue;
                    stickRestPos = inDialogue ? new Vector2(148f, 140f) : (lastPortrait ? new Vector2(138f, 152f) : new Vector2(168f, 162f));
                    if (stickBase != null && move.sqrMagnitude < 0.001f) stickBase.anchoredPosition = stickRestPos;
                }
            }
            if (reportClose != null) reportClose.SetActive(reportOpen);

            if (interactButton != null)
            {
                interactButton.interactable = canInteract;
                if (interactBg != null) interactBg.color = canInteract ? CircleAccentBg : CircleIdleBg;
                if (interactLabel != null) interactLabel.text = DynamicInteractShortLabel(currentTarget);
            }
            if (mountBg != null && mountLabel != null)
            {
                mountBg.color = isMounted ? CircleAccentBg : CircleSecondaryBg;
                mountLabel.text = isMounted
                    ? GameLocalization.T("Dismount", "下马")
                    : GameLocalization.T("Mount", "坐骑");
            }

            FitSafeAreaAndOrientation();
        }

        static string DynamicInteractShortLabel(Interactable target)
        {
            if (target == null) return GameLocalization.T("Act", "交互");
            switch (target.kind)
            {
                case InteractionKind.Talk: return GameLocalization.T("Talk", "交谈");
                case InteractionKind.Gather: return GameLocalization.T("Gather", "采集");
                case InteractionKind.Pickup: return GameLocalization.T("Take", "拾取");
                case InteractionKind.NoticeBoard: return GameLocalization.T("Board", "公告");
                case InteractionKind.Craft: return GameLocalization.T("Craft", "制作");
                case InteractionKind.FarmPlot: return GameLocalization.T("Farm", "农田");
                case InteractionKind.Sleep: return GameLocalization.T("Sleep", "睡觉");
                case InteractionKind.Mount: return GameLocalization.T("Ride", "骑马");
                case InteractionKind.BridgeRepair: return GameLocalization.T("Mend", "修桥");
                default: return GameLocalization.T("Check", "查看");
            }
        }

        void FitSafeAreaAndOrientation()
        {
            var resolution = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            bool pollInsets = resolution != lastResolution || Time.unscaledTime >= nextInsetPollTime;
            var insets = pollInsets ? GraphicsQualityManager.GetCombinedSafeAreaInsets(resolution.x, resolution.y) : lastInsets;
            if (pollInsets) nextInsetPollTime = Time.unscaledTime + 0.5f;
            bool portrait = resolution.y > resolution.x;
            if (resolution == lastResolution && insets == lastInsets && portrait == lastPortrait) return;

            lastResolution = resolution;
            lastInsets = insets;
            lastPortrait = portrait;

            safeArea.anchorMin = new Vector2(insets.x / resolution.x, insets.w / resolution.y);
            safeArea.anchorMax = new Vector2(1f - insets.y / resolution.x, 1f - insets.z / resolution.y);

            if (topBar != null)
            {
                if (portrait)
                {
                    // Place utility bar cleanly below top-left/top-right HUD cards in narrow portrait screens
                    topBar.anchoredPosition = new Vector2(0f, -260f);
                    topBar.sizeDelta = new Vector2(680f, 56f);
                }
                else
                {
                    topBar.anchoredPosition = new Vector2(0f, -20f);
                    topBar.sizeDelta = new Vector2(620f, 56f);
                }
            }

            if (actionCluster != null)
            {
                actionCluster.localScale = Vector3.one * (portrait ? 0.88f : 1f);
                actionCluster.anchoredPosition = portrait ? new Vector2(-18f, 38f) : new Vector2(-36f, 34f);
            }
            if (stickBase != null)
            {
                stickBase.localScale = Vector3.one * (portrait ? 0.88f : 1f);
                stickRestPos = lastStickInDialogue ? new Vector2(148f, 140f) : (portrait ? new Vector2(138f, 152f) : new Vector2(168f, 162f));
                if (move == Vector2.zero) stickBase.anchoredPosition = stickRestPos;
            }
        }

        void BeginFloatingStick(Vector2 localPointInZone)
        {
            // Convert TouchDragSurface local point (centered in stickZone) to bottom-left anchoredPosition inside stickZone.
            Vector2 halfSize = stickZone.rect.size * 0.5f;
            Vector2 pos = localPointInZone + halfSize;
            float margin = 122f;
            pos.x = Mathf.Clamp(pos.x, margin, Mathf.Max(margin, stickZone.rect.width - margin));
            pos.y = Mathf.Clamp(pos.y, margin, Mathf.Max(margin, stickZone.rect.height - margin));
            stickBase.anchoredPosition = pos;
            if (stickBaseImg != null) stickBaseImg.color = new Color(0.15f, 0.11f, 0.08f, 0.68f);
            UpdateFloatingStick(localPointInZone);
        }

        void UpdateFloatingStick(Vector2 localPointInZone)
        {
            Vector2 halfSize = stickZone.rect.size * 0.5f;
            Vector2 stickCenter = stickBase.anchoredPosition - halfSize;
            float radius = Mathf.Max(30f, (stickBase.rect.width - thumb.rect.width) * 0.5f);
            Vector2 offset = localPointInZone - stickCenter;
            move = Vector2.ClampMagnitude(offset / radius, 1f);
            isRunning = move.magnitude > 0.82f;
            thumb.anchoredPosition = move * radius;
            if (thumbImg != null) thumbImg.color = isRunning ? StickKnobSprint : StickKnobIdle;
        }

        void EndFloatingStick()
        {
            move = Vector2.zero;
            isRunning = false;
            if (thumb != null) thumb.anchoredPosition = Vector2.zero;
            if (thumbImg != null) thumbImg.color = StickKnobIdle;
            if (stickBase != null) stickBase.anchoredPosition = stickRestPos;
            if (stickBaseImg != null) stickBaseImg.color = CircleIdleBg;
        }
    }

    internal sealed class TouchControlLabel : MonoBehaviour
    {
        Text label;
        string english, chinese;

        internal void Bind(Text target, string en, string zh)
        {
            label = target;
            english = en;
            chinese = zh;
        }

        void OnEnable()
        {
            GameLocalization.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => GameLocalization.Changed -= Refresh;

        void Refresh()
        {
            if (label == null) return;
            label.font = GameLocalization.GetUiFont(label.fontSize);
            label.text = GameLocalization.T(english, chinese);
        }
    }

    internal sealed class TouchDragSurface : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IDragHandler, IInitializePotentialDragHandler, IEndDragHandler
    {
        int? pointer;
        Vector2 previous;
        Action<Vector2> down;
        Action<Vector2, Vector2> drag;
        Action release;

        internal void Bind(Action<Vector2> onDown, Action<Vector2, Vector2> onDrag, Action onRelease)
        {
            down = onDown;
            drag = onDrag;
            release = onRelease;
        }

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue || data.button != PointerEventData.InputButton.Left) return;
            if (!TryGetPoint(data, out previous)) return;
            pointer = data.pointerId;
            down?.Invoke(previous);
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId || !TryGetPoint(data, out var point)) return;
            drag?.Invoke(point, point - previous);
            previous = point;
        }

        public void OnPointerUp(PointerEventData data) { if (pointer == data.pointerId) ResetPointer(); }
        public void OnEndDrag(PointerEventData data) { if (pointer == data.pointerId) ResetPointer(); }
        void OnDisable() => ResetPointer();

        bool TryGetPoint(PointerEventData data, out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, data.position, data.pressEventCamera, out point);

        void ResetPointer()
        {
            if (!pointer.HasValue) return;
            pointer = null;
            release?.Invoke();
        }
    }

    /// <summary>Handles single-finger camera swipe rotation AND two-finger pinch zoom cleanly using screen coordinates.</summary>
    internal sealed class TouchLookAndZoomSurface : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IDragHandler, IInitializePotentialDragHandler, IEndDragHandler
    {
        readonly Dictionary<int, Vector2> activePointers = new Dictionary<int, Vector2>();
        float lastPinchDistance;
        Action<Vector2> onLookDelta;
        Action<float> onZoomDelta;

        internal void Bind(Action<Vector2> lookCallback, Action<float> zoomCallback)
        {
            onLookDelta = lookCallback;
            onZoomDelta = zoomCallback;
        }

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            activePointers[data.pointerId] = data.position;
            if (activePointers.Count == 2) lastPinchDistance = CurrentPinchDistance();
        }

        public void OnDrag(PointerEventData data)
        {
            if (!activePointers.TryGetValue(data.pointerId, out var prev)) return;
            activePointers[data.pointerId] = data.position;

            if (activePointers.Count == 1)
            {
                onLookDelta?.Invoke(data.position - prev);
            }
            else if (activePointers.Count >= 2)
            {
                float dist = CurrentPinchDistance();
                if (lastPinchDistance > 0f)
                {
                    float normDelta = (dist - lastPinchDistance) / Mathf.Max(300f, Mathf.Min(Screen.width, Screen.height));
                    onZoomDelta?.Invoke(normDelta);
                }
                lastPinchDistance = dist;
            }
        }

        public void OnPointerUp(PointerEventData data) => RemovePointer(data.pointerId);
        public void OnEndDrag(PointerEventData data) => RemovePointer(data.pointerId);
        void OnDisable() { activePointers.Clear(); lastPinchDistance = 0f; }

        void RemovePointer(int id)
        {
            activePointers.Remove(id);
            if (activePointers.Count < 2) lastPinchDistance = 0f;
        }

        float CurrentPinchDistance()
        {
            Vector2 a = Vector2.zero, b = Vector2.zero;
            int idx = 0;
            foreach (var p in activePointers.Values)
            {
                if (idx == 0) a = p;
                else if (idx == 1) { b = p; break; }
                idx++;
            }
            return Vector2.Distance(a, b);
        }
    }
}
