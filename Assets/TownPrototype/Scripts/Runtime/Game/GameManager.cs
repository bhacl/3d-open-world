using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Scene entry point. Owns the GameSession, advances in-game time, routes interactions and hotkeys,
    /// saves and loads, and keeps the HUD and residents in sync with the world.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Time")]
        [Tooltip("In-game minutes that pass per real second (2 = one in-game day of 07:00-23:00 takes 8 real minutes).")]
        public float gameMinutesPerRealSecond = 2f;
        public bool pauseTimeDuringDialogue = true;

        [Header("Saving")]
        public int saveSlot = 1;

        [Header("Scene references (found automatically when empty)")]
        public PlayerController player;
        public GameCameraRig cameraRig;
        public DialogueController dialogue;
        public DateDisplayView dateDisplay;
        public InteractionPromptView interactionPrompt;
        public DialogueWindowView dialogueWindow;
        public QuestLogView questLog;
        public ToastView toast;
        public DayTransitionView dayTransition;
        public ControlsHelpView controlsHelp;
        public MorningReportView morningReport;
        public NameTagsView nameTags;

        /// <summary>Set by ReviewCapture while it takes pictures: the clock stops so the light stays the same.</summary>
        [System.NonSerialized] public bool pauseForCapture;

        public GameSession Session { get; private set; }
        public AiContentConfig AiConfig { get; private set; }
        public bool IsReady { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsIndoors { get; private set; }
        internal TouchControlsView TouchControls { get; private set; }
        public bool InHomeScreen => homeScreen != null && homeScreen.IsOpen;
        public bool AnyGameplayOverlayOpen =>
            (inventoryView != null && inventoryView.IsOpen) ||
            (shopView != null && shopView.IsOpen) ||
            (craftingView != null && craftingView.IsOpen) ||
            (daoChronicleView != null && daoChronicleView.IsOpen);
        public bool IsPausedOrMenu =>
            InHomeScreen ||
            (pauseMenu != null && pauseMenu.IsOpen) ||
            (aiSettingsView != null && aiSettingsView.IsOpen) ||
            (aiCallLogView != null && aiCallLogView.IsOpen) ||
            AnyGameplayOverlayOpen;

        public float MinuteFraction => minuteAccumulator;
        public PlayerController Player => player;
        public DialogueController Dialogue => dialogue;
        public InteractionPromptView Prompt => interactionPrompt;

        HomeScreenView homeScreen;
        PauseMenuView pauseMenu;
        AiSettingsView aiSettingsView;
        AiCallLogView aiCallLogView;
        DaoChronicleView daoChronicleView;
        InventoryView inventoryView;
        ShopView shopView;
        CraftingView craftingView;
        PlayerVitalsView vitalsView;
        QuestWaypointView waypointView;
        FpsCounterView fpsCounterView;
        Canvas hudCanvas;
        ResponsiveViewportAdapter viewportAdapter;
        PlayerInteractor touchInteractor;

        float minuteAccumulator;
        float nextTouchPollTime;
        bool worldDirty;
        bool endOfDayWarned;
        bool showDebug;
        Vector3 startPosition;
        float startYaw;
        bool cursorLocked;
        GUIStyle debugStyle;
        bool hasStartedGameplay;
        string currentInteriorId;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TownPrototype] More than one GameManager in the scene; disabling the extra one.");
                enabled = false;
                return;
            }
            Instance = this;
            GameLocalization.LoadPreference();
            GraphicsQualityManager.Initialize();
            TownAudioManager.EnsureInScene();
            AiConfig = AiContentConfig.Load();
            Session = GameSession.CreateDefault();
            ApplyAiProvider(AiConfig);
            Session.Changed += () => worldDirty = true;
            Session.Notify += ShowToast;
            FindReferences();
            EnsureUiInputActions();
            EnsureRuntimeOverlays();
            try { BatchStaticEnvironment(); } catch (Exception ex) { Debug.LogWarning("[TownPrototype] Static batching skipped: " + ex.Message); }
            if (dialogue == null) dialogue = gameObject.AddComponent<DialogueController>();
            dialogue.Bind(this, dialogueWindow);
            if (player != null && player.GetComponent<PlayerCombat>() == null)
                player.gameObject.AddComponent<PlayerCombat>();
            GameLocalization.Changed += OnLanguageChanged;
        }

        void OnDestroy()
        {
            GameLocalization.Changed -= OnLanguageChanged;
            if (Instance == this) Instance = null;
        }

        void ApplyAiProvider(AiContentConfig cfg)
        {
            AiConfig = cfg ?? new AiContentConfig();
            if (Session == null) return;
            // Always route player conversations through the unified gateway so fallback/invisible/budget stats are tracked accurately.
            Session.Primary = new OpenAiCompatibleContentProvider(AiConfig);
        }

        void OnLanguageChanged()
        {
            if (hudCanvas != null) GameLocalization.ApplyFontToHierarchy(hudCanvas.transform);
            if (IsReady && Session != null) ApplyWorld(false);
            if (homeScreen != null && homeScreen.IsOpen) homeScreen.Refresh();
            if (pauseMenu != null && pauseMenu.IsOpen) pauseMenu.Refresh();
            if (aiCallLogView != null && aiCallLogView.IsOpen) aiCallLogView.Refresh();
            if (daoChronicleView != null && daoChronicleView.IsOpen) daoChronicleView.Refresh();
            if (inventoryView != null && inventoryView.IsOpen) inventoryView.Refresh();
            if (shopView != null && shopView.IsOpen) shopView.Refresh();
            if (craftingView != null && craftingView.IsOpen) craftingView.Refresh();
        }

        void EnsureRuntimeOverlays()
        {
            hudCanvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
            if (hudCanvas == null) return;
            GameLocalization.ApplyFontToHierarchy(hudCanvas.transform);

            vitalsView = PlayerVitalsView.Create(hudCanvas.transform);
            try { fpsCounterView = FpsCounterView.Create(hudCanvas.transform); } catch (Exception ex) { Debug.LogException(ex); }
            try { waypointView = QuestWaypointView.Create(hudCanvas.transform); } catch (Exception ex) { Debug.LogException(ex); }
            inventoryView = InventoryView.Create(hudCanvas.transform);
            inventoryView.Bind(() => { Session.RaiseChanged(); ApplyWorld(false); });
            shopView = ShopView.Create(hudCanvas.transform);
            shopView.Bind(() => { Session.RaiseChanged(); ApplyWorld(false); });
            craftingView = CraftingView.Create(hudCanvas.transform);
            craftingView.Bind(() => { Session.RaiseChanged(); ApplyWorld(false); });
            daoChronicleView = DaoChronicleView.Create(hudCanvas.transform);
            aiCallLogView = AiCallLogView.Create(hudCanvas.transform);
            aiCallLogView.Bind(() => aiSettingsView.Show(AiConfig));
            aiSettingsView = AiSettingsView.Create(hudCanvas.transform);
            aiSettingsView.Bind(cfg =>
            {
                ApplyAiProvider(cfg);
                if (homeScreen != null) homeScreen.Refresh();
            }, () => aiCallLogView.Show());
            pauseMenu = PauseMenuView.Create(hudCanvas.transform);
            pauseMenu.Bind(
                () => pauseMenu.Hide(),
                () => { SaveGame(); pauseMenu.Hide(); },
                () => { LoadGame(); pauseMenu.Hide(); },
                () => aiSettingsView.Show(AiConfig),
                () => aiCallLogView.Show(),
                ReturnToHomeScreen);
            homeScreen = HomeScreenView.Create(hudCanvas.transform);
            homeScreen.Bind(
                OnHomeContinue,
                OnHomeNewGame,
                () => aiSettingsView.Show(AiConfig),
                OnHomeQuit);
            if (TouchControlsView.IsTouchDevice())
                ActivateTouchControls();
            viewportAdapter = ResponsiveViewportAdapter.Attach(hudCanvas);
            viewportAdapter?.BindHudElements(dateDisplay, vitalsView, questLog, controlsHelp);
        }

        public void ApplyTouchModePreference()
        {
            bool wantTouch = TouchControlsView.IsTouchDevice();
            if (wantTouch)
            {
                ActivateTouchControls();
            }
            else if (TouchControls != null)
            {
                Destroy(TouchControls.gameObject);
                TouchControls = null;
                if (controlsHelp != null && !InHomeScreen) controlsHelp.gameObject.SetActive(true);
                if (questLog != null) questLog.RefreshLabels();
                viewportAdapter?.Refresh(force: true);
            }
        }

        void ActivateTouchControls()
        {
            if (TouchControls != null || hudCanvas == null) return;
            TouchControls = TouchControlsView.Create(hudCanvas.transform);
            touchInteractor = player != null ? player.GetComponent<PlayerInteractor>() : null;
            if (dialogueWindow != null) dialogueWindow.FitTouchWidth();
            if (questLog != null) questLog.RefreshLabels();
            if (controlsHelp != null) controlsHelp.gameObject.SetActive(false);
            if (dialogueWindow != null) dialogueWindow.transform.SetAsLastSibling();
            if (homeScreen != null && homeScreen.IsOpen) homeScreen.transform.SetAsLastSibling();
            if (pauseMenu != null && pauseMenu.IsOpen) pauseMenu.transform.SetAsLastSibling();
            viewportAdapter?.Refresh(force: true);
        }

        void BatchStaticEnvironment()
        {
            var dynamicRenderers = new System.Collections.Generic.HashSet<Renderer>();
            foreach (var el in FindObjectsByType<EveningLight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (el != null && el.renderers != null)
                    foreach (var r in el.renderers) if (r != null) dynamicRenderers.Add(r);

            string[] sectionNames = { "[Environment]", "[Life]", "[OpenWorld]" };
            var batchTargets = new System.Collections.Generic.List<GameObject>(512);
            for (int i = 0; i < sectionNames.Length; i++)
            {
                var root = GameObject.Find(sectionNames[i]);
                if (root == null) continue;
                batchTargets.Clear();
                var renderers = root.GetComponentsInChildren<MeshRenderer>(false);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var mr = renderers[r];
                    if (mr == null || mr.isPartOfStaticBatch || dynamicRenderers.Contains(mr)) continue;
                    if (HasDynamicAncestor(mr.transform, root.transform)) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    batchTargets.Add(mr.gameObject);
                }
                if (batchTargets.Count > 1)
                    StaticBatchingUtility.Combine(batchTargets.ToArray(), root);
            }
        }

        static bool HasDynamicAncestor(Transform t, Transform stopAt)
        {
            var cur = t;
            while (cur != null && cur != stopAt)
            {
                if (cur.GetComponent<WorldStateVisibility>() != null ||
                    cur.GetComponent<FarmPlot>() != null ||
                    cur.GetComponent<GatherNode>() != null ||
                    cur.GetComponent<WildMonster>() != null ||
                    cur.GetComponent<NpcAgent>() != null ||
                    cur.GetComponent<PlayerController>() != null ||
                    cur.GetComponent<MountController>() != null ||
                    cur.GetComponent<Interactable>() != null ||
                    cur.GetComponent<EveningLight>() != null)
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        void SetHudVisible(bool visible)
        {
            if (dateDisplay != null) dateDisplay.gameObject.SetActive(visible);
            if (questLog != null) questLog.gameObject.SetActive(visible);
            if (controlsHelp != null) controlsHelp.gameObject.SetActive(visible && TouchControls == null);
            if (interactionPrompt != null) interactionPrompt.gameObject.SetActive(visible);
            if (vitalsView != null) vitalsView.SetVisible(visible);
            if (fpsCounterView != null) fpsCounterView.SetVisible(visible);
            if (waypointView != null) waypointView.SetVisible(visible);
        }

        void FindReferences()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (cameraRig == null) cameraRig = FindAnyObjectByType<GameCameraRig>();
            if (dialogue == null) dialogue = FindAnyObjectByType<DialogueController>();
            if (dateDisplay == null) dateDisplay = FindAnyObjectByType<DateDisplayView>(FindObjectsInactive.Include);
            if (interactionPrompt == null) interactionPrompt = FindAnyObjectByType<InteractionPromptView>(FindObjectsInactive.Include);
            if (dialogueWindow == null) dialogueWindow = FindAnyObjectByType<DialogueWindowView>(FindObjectsInactive.Include);
            if (questLog == null) questLog = FindAnyObjectByType<QuestLogView>(FindObjectsInactive.Include);
            if (toast == null) toast = FindAnyObjectByType<ToastView>(FindObjectsInactive.Include);
            if (dayTransition == null) dayTransition = FindAnyObjectByType<DayTransitionView>(FindObjectsInactive.Include);
            if (controlsHelp == null) controlsHelp = FindAnyObjectByType<ControlsHelpView>(FindObjectsInactive.Include);
            if (morningReport == null) morningReport = FindAnyObjectByType<MorningReportView>(FindObjectsInactive.Include);
            if (nameTags == null) nameTags = FindAnyObjectByType<NameTagsView>(FindObjectsInactive.Include);
        }

        /// <summary>Makes sure the UI input module can receive clicks (Input System package only).</summary>
        static void EnsureUiInputActions()
        {
            var module = FindAnyObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (module != null && (module.actionsAsset == null || module.point == null || module.leftClick == null))
                module.AssignDefaultActions();
        }

        async void Start()
        {
            if (player != null)
            {
                startPosition = player.transform.position;
                startYaw = player.transform.eulerAngles.y;
            }
            MountController.EnsureInScene(new Vector3(-21.2f, 0f, 5.2f));
            foreach (var e in Session.Local.Templates.ValidateAll())
                Debug.LogWarning("[TownPrototype] Dialogue template problem: " + e);

            try { await Session.StartNewGameAsync(); }
            catch (Exception ex) { Debug.LogException(ex); }

            IsReady = true;
            SnapWorld();
            EnterHomeScreen();
        }

        void EnterHomeScreen()
        {
            if (MountController.Instance != null && MountController.Instance.IsMounted)
                MountController.Instance.Dismount(player);
            if (dialogue != null && dialogue.IsOpen) dialogue.Close();
            CloseGameplayOverlays();
            if (pauseMenu != null) pauseMenu.Hide();
            if (questLog != null) questLog.SetOpen(false);
            if (morningReport != null) morningReport.Hide();
            IsIndoors = false;
            currentInteriorId = null;
            if (cameraRig != null) cameraRig.HomeOrbitMode = true;
            SetHudVisible(false);
            if (homeScreen != null) homeScreen.Show();
        }

        void ReturnToHomeScreen()
        {
            EnterHomeScreen();
        }

        void OnHomeContinue()
        {
            if (!SaveSystem.Exists(saveSlot)) { OnHomeNewGame(); return; }
            if (homeScreen != null) homeScreen.Hide();
            if (cameraRig != null) cameraRig.HomeOrbitMode = false;
            SetHudVisible(true);
            hasStartedGameplay = true;
            LoadGame();
        }

        async void OnHomeNewGame()
        {
            if (homeScreen != null) homeScreen.Hide();
            if (cameraRig != null) cameraRig.HomeOrbitMode = false;
            SetHudVisible(true);
            if (hasStartedGameplay)
            {
                StartCoroutine(RestartRoutine());
                return;
            }
            hasStartedGameplay = true;
            if (Session == null) return;
            try { await Session.StartNewGameAsync(); }
            catch (Exception ex) { Debug.LogException(ex); }
            if (player != null) player.Teleport(startPosition, startYaw);
            if (cameraRig != null) cameraRig.ResetView();
            minuteAccumulator = 0f;
            endOfDayWarned = false;
            SnapWorld();
            ShowToast(GameLocalization.T(
                "Day 1, morning. Greet 3 villagers, press M for your pony, or I for Bag!",
                "第 1 天清晨。先认识 3 位村民吧！按 M 召唤坐骑，按 I 打开背包，按 Esc 打开菜单。"));
        }

        void OnHomeQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OpenShop(string vendorId)
        {
            CloseGameplayOverlays();
            if (shopView != null) shopView.Open(vendorId);
        }

        public void OpenInventory(string nearbyNpcId = null)
        {
            CloseGameplayOverlays();
            if (inventoryView != null) inventoryView.Open(nearbyNpcId);
        }

        public void OpenCrafting()
        {
            CloseGameplayOverlays();
            if (craftingView != null) craftingView.Open();
        }

        public void CycleWaypointFromUi()
        {
            if (waypointView != null) waypointView.CycleTarget();
        }

        public void OpenPauseMenuFromUi()
        {
            if (pauseMenu == null || IsBusy) return;
            if (pauseMenu.IsOpen) pauseMenu.Hide();
            else pauseMenu.Show();
        }

        public void OpenAiCallLogs()
        {
            if (aiCallLogView != null) aiCallLogView.Show();
        }

        public void OpenDaoChronicle(bool chronicleTab = false)
        {
            CloseGameplayOverlays();
            if (daoChronicleView != null) daoChronicleView.Open(chronicleTab);
        }

        void CloseGameplayOverlays()
        {
            if (inventoryView != null) inventoryView.Hide();
            if (shopView != null) shopView.Hide();
            if (craftingView != null) craftingView.Hide();
            if (daoChronicleView != null) daoChronicleView.Hide();
        }

        void Update()
        {
            if (!IsReady) return;
            // Fallback: if a mobile browser spoofed desktop UA, activate touch controls as soon as any real screen touch occurs.
            if (TouchControls == null && Time.unscaledTime >= nextTouchPollTime)
            {
                nextTouchPollTime = Time.unscaledTime + 0.25f;
                if (TouchControlsView.HasRuntimeTouchOccurred())
                    ActivateTouchControls();
            }
            if (InHomeScreen)
            {
                if (TouchControls != null) TouchControls.Show(false, false, false, false, false);
                if (player != null) player.InputEnabled = false;
                UpdateCursorAndLook(false);
                if (InputReader.CancelPressed())
                {
                    if (aiCallLogView != null && aiCallLogView.IsOpen) aiCallLogView.Hide();
                    else if (aiSettingsView != null && aiSettingsView.IsOpen) aiSettingsView.Hide();
                }
                return;
            }

            HandleHotkeys();

            bool inDialogue = dialogue != null && dialogue.IsOpen;
            bool menuOpen = IsPausedOrMenu || (questLog != null && questLog.IsOpen);
            bool touchReport = TouchControls != null && morningReport != null && morningReport.IsOpen && !menuOpen && !inDialogue;
            if (TouchControls != null)
            {
                var target = touchInteractor != null ? touchInteractor.Current : null;
                bool mounted = MountController.Instance != null && MountController.Instance.IsMounted;
                TouchControls.Show(!IsBusy && !menuOpen && !inDialogue && !touchReport,
                    !menuOpen && inDialogue && dialogue.CanDismiss, inDialogue && dialogue.CanAdvance,
                    target != null, touchReport, target, mounted);
            }
            // Allow walking (WASD or mobile left joystick) even during dialogue so walking out of range auto-closes the dialogue box!
            if (player != null) player.InputEnabled = !IsBusy && !menuOpen && !touchReport;
            UpdateCursorAndLook(inDialogue || menuOpen || touchReport);

            bool paused = IsBusy || pauseForCapture || menuOpen || (pauseTimeDuringDialogue && inDialogue);
            if (!paused && !Session.IsEndOfDay)
            {
                minuteAccumulator += Time.deltaTime * gameMinutesPerRealSecond;
                if (minuteAccumulator >= 1f)
                {
                    int whole = (int)minuteAccumulator;
                    minuteAccumulator -= whole;
                    Session.AdvanceMinutes(whole);
                }
            }
            if (Session.IsEndOfDay)
            {
                minuteAccumulator = 0f;
                if (!endOfDayWarned)
                {
                    endOfDayWarned = true;
                    ShowToast(GameLocalization.T("It's late. Head home to sleep (or press N).", "天色已晚，回小屋休息吧（或按 N 键睡到明早）。"));
                }
            }

            // Main quest milestone: crossing the repaired East Bridge into East Valley.
            if (player != null && Session.World.HasFlag("east_bridge_repaired") &&
                !Session.World.HasFlag("explored_east_valley") && player.transform.position.x > 37f)
            {
                Session.World.SetFlag("explored_east_valley");
                Session.World.coins += 30;
                Session.RaiseChanged();
                ShowToast(GameLocalization.T(
                    "Discovered East Valley & Ancient Stones! (+30 coins) Watch out for Wild Boars & Stone Golems!",
                    "发现新区域：东岸翠谷与古石阵！（+30 金币）小心森林野猪和古石傀儡，快去采铁矿吧！"));
            }

            if (vitalsView != null)
                vitalsView.UpdateVitals(Session.World, MountController.Instance != null && MountController.Instance.IsMounted);

            if (worldDirty)
            {
                worldDirty = false;
                ApplyWorld(false);
            }
        }

        /// <summary>Third-person view: mouse looks around with a hidden cursor; the cursor comes back for UI.</summary>
        void UpdateCursorAndLook(bool uiOpenOrDialogue)
        {
            bool uiOpen = IsBusy || uiOpenOrDialogue || InHomeScreen || IsPausedOrMenu ||
                          (questLog != null && questLog.IsOpen) || (controlsHelp != null && controlsHelp.IsOpen);
            if (cameraRig != null) cameraRig.LookEnabled = !uiOpen;
            bool wantLock = TouchControls == null && cameraRig != null && !cameraRig.IsTopDown && cameraRig.lockCursor &&
                            cameraRig.mouseLook == MouseLookMode.Always && !uiOpen && !InputReader.FreeCursorHeld();
            if (wantLock != cursorLocked)
            {
                cursorLocked = wantLock;
                Cursor.lockState = wantLock ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !wantLock;
            }
            else if (cursorLocked && Cursor.lockState != CursorLockMode.Locked && InputReader.LeftClickPressed())
            {
                // The editor releases the cursor on Esc; a click in the Game view takes it back.
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void OnDisable()
        {
            if (!cursorLocked) return;
            cursorLocked = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ------------------------------------------------------------------ world sync

        void ApplyWorld(bool snap)
        {
            var w = Session.World;
            if (ResidentDirector.Instance != null) ResidentDirector.Instance.Sync(w);
            foreach (var a in NpcAgent.All) if (a != null) a.RefreshSchedule(w, snap);
            WorldStateVisibility.RefreshAll(w);
            foreach (var plot in FindObjectsByType<FarmPlot>(FindObjectsSortMode.None)) plot.Sync(w);
            foreach (var node in FindObjectsByType<GatherNode>(FindObjectsSortMode.None)) node.Sync(w);
            if (snap)
                foreach (var m in WildMonster.All) if (m != null) m.ResetDaily();
            if (dateDisplay != null)
            {
                string coinsLabel = GameLocalization.IsChinese ? $"金币：{w.coins}" : $"Coins: {w.coins}";
                dateDisplay.Set(GameClock.DateLabel(w.day), $"{GameClock.FormatTime(w.minute)}  ·  {GameClock.PhaseName(w.minute)}", coinsLabel);
            }
            if (questLog != null)
                questLog.SetContent(QuestLogFormatter.BuildTracker(w), QuestLogFormatter.BuildLog(w));
            if (vitalsView != null)
                vitalsView.UpdateVitals(w, MountController.Instance != null && MountController.Instance.IsMounted);
        }

        /// <summary>Places every resident and prop exactly where the world says (after loading or a new day).</summary>
        public void SnapWorld()
        {
            worldDirty = false;
            ApplyWorld(true);
        }

        // ------------------------------------------------------------------ input

        void HandleHotkeys()
        {
            // Close modal layers in priority order on Esc, or open Pause Menu.
            if (InputReader.CancelPressed())
            {
                if (aiCallLogView != null && aiCallLogView.IsOpen) { aiCallLogView.Hide(); return; }
                if (aiSettingsView != null && aiSettingsView.IsOpen) { aiSettingsView.Hide(); return; }
                if (AnyGameplayOverlayOpen) { CloseGameplayOverlays(); return; }
                if (pauseMenu != null && pauseMenu.IsOpen) { pauseMenu.Hide(); return; }
                if (questLog != null && questLog.IsOpen) { questLog.SetOpen(false); return; }
                if (dialogue != null && dialogue.IsOpen) return;
                if (morningReport != null && morningReport.IsOpen) return;
                if (pauseMenu != null && !IsBusy) { pauseMenu.Show(); return; }
            }

            if (aiCallLogView != null && aiCallLogView.IsOpen) return;
            if (aiSettingsView != null && aiSettingsView.IsOpen) return;
            if (pauseMenu != null && pauseMenu.IsOpen) return;

            if (InputReader.InventoryPressed() && !IsBusy && (dialogue == null || !dialogue.IsOpen))
            {
                if (inventoryView != null) inventoryView.Toggle(FindNearestTalkableNpcId(3.5f));
                return;
            }
            if (AnyGameplayOverlayOpen) return;

            if (InputReader.HelpPressed() && controlsHelp != null) controlsHelp.Toggle();
            if (InputReader.ToggleViewPressed() && cameraRig != null)
            {
                cameraRig.ToggleMode();
                ShowToast(cameraRig.IsTopDown
                    ? GameLocalization.T("Top-down view  (V to switch back)", "俯视视角  （按 V 切回第三人称）")
                    : GameLocalization.T("3D view  (V for top-down)", "第三人称 3D 视角  （按 V 切换俯视）"));
            }
            if (InputReader.WaypointCyclePressed() && waypointView != null)
                waypointView.CycleTarget();
            if (Input_DebugPressed()) showDebug = !showDebug;
            if (InputReader.YesterdayPressed())
            {
                if (morningReport != null && morningReport.IsOpen) morningReport.Hide();
                else if (Session.World.day > 1) ShowMorningReport();
                else ShowToast(GameLocalization.T("Nothing to report yet: it's your first day.", "今天才第 1 天，还没有昨日晨报哦。"));
            }
            if (InputReader.TownBookPressed() && morningReport != null)
            {
                if (morningReport.IsOpen) morningReport.Hide();
                else
                {
                    string bookTitle = GameLocalization.IsChinese
                        ? $"小镇志  ·  {GameClock.DateLabel(Session.World.day)}"
                        : $"Town book  ·  {GameClock.DateLabel(Session.World.day)}";
                    morningReport.Show(bookTitle, QuestLogFormatter.BuildTownBook(Session.World), stayOpen: true);
                }
            }
            if (InputReader.NameTagsPressed() && nameTags != null)
            {
                nameTags.visible = !nameTags.visible;
                ShowToast(nameTags.visible
                    ? GameLocalization.T("Name tags on  (H)", "头顶名牌：开  (H)")
                    : GameLocalization.T("Name tags off  (H)", "头顶名牌：关  (H)"));
            }

            bool inDialogue = dialogue != null && dialogue.IsOpen;
            if (inDialogue || IsBusy) return;

            if (InputReader.MountPressed() && MountController.Instance != null && player != null)
                MountController.Instance.ToggleMount(player);
            if (InputReader.QuestLogPressed() && questLog != null) questLog.Toggle();
            if (InputReader.SavePressed()) SaveGame();
            if (InputReader.LoadPressed()) LoadGame();
            if (InputReader.SleepPressed()) RequestSleep();
            int fastForward = InputReader.FastForwardDaysPressed();
            if (fastForward > 0) StartCoroutine(FastForwardRoutine(fastForward));
            if (InputReader.RestartPressed()) StartCoroutine(RestartRoutine());
            if (InputReader.SkipHourPressed() && !Session.IsEndOfDay)
            {
                Session.AdvanceMinutes(60);
                ShowToast(GameLocalization.IsChinese
                    ? $"时间过了一小时，现在 {GameClock.FormatTime(Session.World.minute)}"
                    : $"An hour passes. {GameClock.FormatTime(Session.World.minute)}");
            }
        }

        string FindNearestTalkableNpcId(float maxDist)
        {
            if (player == null) return null;
            string best = null;
            float bestDist = maxDist;
            foreach (var a in NpcAgent.All)
            {
                if (a == null || a.IsHidden || !a.CanTalk) continue;
                float d = Vector3.Distance(player.transform.position, a.transform.position);
                if (d < bestDist) { bestDist = d; best = a.npcId; }
            }
            return best;
        }

        public void DamagePlayer(int amount, string attackerName)
        {
            if (!IsReady || IsBusy || IsPausedOrMenu || Session == null) return;
            var combat = player != null ? player.GetComponent<PlayerCombat>() : null;
            if (combat != null && combat.IsInvulnerable) return;

            var w = Session.World;
            w.playerHp = Mathf.Max(0, w.playerHp - Mathf.Max(1, amount));
            ShowToast(GameLocalization.IsChinese
                ? $"遭到{attackerName}攻击！生命 -{amount}（剩余 {w.playerHp}/{w.playerMaxHp}）"
                : $"Hit by {attackerName}! -{amount} HP ({w.playerHp}/{w.playerMaxHp})");
            if (w.playerHp <= 0) StartCoroutine(FaintRecoveryRoutine());
        }

        IEnumerator FaintRecoveryRoutine()
        {
            if (IsBusy) yield break;
            IsBusy = true;
            if (MountController.Instance != null && MountController.Instance.IsMounted)
                MountController.Instance.Dismount(player);
            if (dayTransition != null)
            {
                dayTransition.SetText(
                    GameLocalization.T("Knocked Out!", "体力耗尽晕倒了！"),
                    GameLocalization.T("Wren carried you safely back to your cottage...", "巡林员雷恩把你安全送回了小屋休养……"));
                yield return StartCoroutine(dayTransition.Fade(1f, 0.7f));
            }
            var task = Session.SleepAsync();
            while (!task.IsCompleted) yield return null;
            if (player != null) player.Teleport(new Vector3(-24f, 0f, 3.8f), 180f);
            minuteAccumulator = 0f;
            endOfDayWarned = false;
            SnapWorld();
            if (dayTransition != null)
            {
                yield return new WaitForSecondsRealtime(1.0f);
                yield return StartCoroutine(dayTransition.Fade(0f, 0.7f));
            }
            IsBusy = false;
            ShowToast(GameLocalization.T("You woke up rested at your cottage (full HP restored).", "你在小屋醒来，生命与体力已完全恢复。"));
        }

        static bool Input_DebugPressed()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f3Key.wasPressedThisFrame;
        }

        public void Interact(Interactable target)
        {
            if (target == null || IsBusy || IsPausedOrMenu || (dialogue != null && dialogue.IsOpen)) return;
            switch (target.kind)
            {
                case InteractionKind.Talk:
                    if (target.Agent != null && dialogue != null) dialogue.StartConversation(target.Agent);
                    break;
                case InteractionKind.Pickup:
                    if (Session.TryPickUp(target.targetId)) TownAudioManager.PlayPickup();
                    break;
                case InteractionKind.Sleep:
                    TownAudioManager.PlayUiClick();
                    RequestSleep();
                    break;
                case InteractionKind.NoticeBoard:
                    TownAudioManager.PlayUiClick();
                    OpenDaoChronicle(chronicleTab: false);
                    break;
                case InteractionKind.Inspect:
                    TownAudioManager.PlayUiClick();
                    if (!string.IsNullOrEmpty(target.targetId)) Session.MarkDiscovered(target.targetId);
                    if (dialogue != null)
                        dialogue.ShowMessage(target.title, string.Empty, (target.inspectText ?? string.Empty).Split('\n'));
                    break;
                case InteractionKind.Craft:
                    TownAudioManager.PlayUiClick();
                    OpenCrafting();
                    break;
                case InteractionKind.FarmPlot:
                    if (target.FarmPlot != null)
                    {
                        if (target.FarmPlot.Interact(Session.World, out var farmMsg))
                            TownAudioManager.PlayPickup();
                        Session.RaiseChanged();
                        ShowToast(farmMsg);
                    }
                    break;
                case InteractionKind.Gather:
                    if (target.GatherNode != null)
                    {
                        if (target.GatherNode.Gather(Session.World, out var gatherMsg))
                            TownAudioManager.PlayPickup();
                        Session.RaiseChanged();
                        ShowToast(gatherMsg);
                    }
                    break;
                case InteractionKind.Mount:
                    if (MountController.Instance != null && player != null)
                        MountController.Instance.ToggleMount(player);
                    break;
                case InteractionKind.BridgeRepair:
                    Session.MarkDiscovered("inspected_bridge");
                    if (TownEconomy.TryRepairEastBridge(Session.World, out var bridgeMsg))
                    {
                        TownAudioManager.PlayFanfare();
                        Session.RaiseChanged();
                        ApplyWorld(false);
                        ShowToast(bridgeMsg);
                    }
                    else
                    {
                        ShowToast(bridgeMsg);
                    }
                    break;
                case InteractionKind.EnterInterior:
                    StartCoroutine(InteriorTransitionRoutine(enter: true, interiorId: target.targetId));
                    break;
                case InteractionKind.ExitInterior:
                    StartCoroutine(InteriorTransitionRoutine(enter: false, interiorId: target.targetId));
                    break;
                case InteractionKind.ShopCounter:
                    TownAudioManager.PlayUiClick();
                    OpenShop(string.IsNullOrEmpty(target.targetId) ? "otto" : target.targetId);
                    break;
            }
        }

        IEnumerator InteriorTransitionRoutine(bool enter, string interiorId)
        {
            if (IsBusy || player == null) yield break;
            IsBusy = true;
            TownAudioManager.PlayDoor();
            if (enter && MountController.Instance != null && MountController.Instance.IsMounted)
                MountController.Instance.Dismount(player);
            if (dialogue != null && dialogue.IsOpen) dialogue.Close();
            CloseGameplayOverlays();

            if (dayTransition != null)
            {
                dayTransition.SetText(string.Empty, string.Empty);
                yield return StartCoroutine(dayTransition.Fade(1f, 0.18f));
            }

            Vector3 destPos;
            float destYaw;
            string toastMsg;
            if (enter)
            {
                IsIndoors = true;
                currentInteriorId = interiorId;
                switch (interiorId)
                {
                    case "otto_shop":
                        destPos = new Vector3(14f, 0f, -120.7f);
                        destYaw = 0f;
                        toastMsg = GameLocalization.T("Entered Otto's General Store", "进入了 奥托杂货铺");
                        break;
                    case "cozy_inn":
                        destPos = new Vector3(52f, 0f, -120.7f);
                        destYaw = 0f;
                        toastMsg = GameLocalization.T("Entered Antler & Hearth Inn", "进入了 暖阳旅店");
                        break;
                    default:
                        destPos = new Vector3(-24f, 0f, -120.7f);
                        destYaw = 0f;
                        toastMsg = GameLocalization.T("Entered Your Cozy Cottage (Bed & Workbench inside!)", "进入了 主角小屋（可以在小床睡觉或使用工作台！）");
                        break;
                }
            }
            else
            {
                string from = string.IsNullOrEmpty(interiorId) ? currentInteriorId : interiorId;
                IsIndoors = false;
                currentInteriorId = null;
                switch (from)
                {
                    case "otto_shop":
                        destPos = new Vector3(11.6f, 0f, 4.7f);
                        destYaw = 180f;
                        break;
                    case "cozy_inn":
                        destPos = new Vector3(22.6f, 0f, -6.2f);
                        destYaw = 0f;
                        break;
                    default:
                        destPos = new Vector3(-24f, 0f, 4.6f);
                        destYaw = 180f;
                        break;
                }
                toastMsg = GameLocalization.T("Stepped outside into Sunlit Hollow", "回到了 暖阳小镇");
            }

            player.Teleport(destPos, destYaw);
            if (cameraRig != null) cameraRig.ResetView();

            if (dayTransition != null)
                yield return StartCoroutine(dayTransition.Fade(0f, 0.20f));

            IsBusy = false;
            ShowToast(toastMsg);
        }

        /// <summary>A resident's role today ("Blacksmith" once Rowan takes over, "Hugo and Wren's child").</summary>
        public static string RoleOf(string npcId)
        {
            var w = Instance != null && Instance.Session != null ? Instance.Session.World : null;
            if (w != null) return LifeSimulation.RoleOf(w, npcId);
            var def = TownDatabase.GetNpc(npcId);
            return def != null ? def.role : string.Empty;
        }

        public void ShowToast(string message)
        {
            if (toast != null) toast.Show(message);
            else Debug.Log("[TownPrototype] " + message);
        }

        // ------------------------------------------------------------------ sleep, save, load

        public void RequestSleep()
        {
            if (!IsReady || IsBusy || (dialogue != null && dialogue.IsOpen)) return;
            StartCoroutine(SleepRoutine());
        }

        IEnumerator SleepRoutine()
        {
            IsBusy = true;
            if (questLog != null) questLog.SetOpen(false);
            if (dayTransition != null)
            {
                dayTransition.SetText(string.Empty, string.Empty);
                yield return StartCoroutine(dayTransition.Fade(1f, 0.7f));
            }

            var task = Session.SleepAsync();
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) Debug.LogException(task.Exception);

            minuteAccumulator = 0f;
            endOfDayWarned = false;
            SnapWorld();

            if (dayTransition != null)
            {
                var w = Session.World;
                string dayTitle = GameLocalization.IsChinese ? $"第 {w.day} 天" : $"Day {w.day}";
                string daySub = GameLocalization.IsChinese ? $"{GameCalendar.LongLabel(w.day)}  ·  清晨" : $"{GameCalendar.LongLabel(w.day)}  ·  Morning";
                dayTransition.SetText(dayTitle, daySub);
                yield return new WaitForSecondsRealtime(1.3f);
                yield return StartCoroutine(dayTransition.Fade(0f, 0.8f));
            }
            IsBusy = false;
            ShowMorningReport();
        }

        /// <summary>
        /// Lets days pass without playing them (F6: a week, Shift+F6: a season, Ctrl+F6: a year). The town lives every
        /// hour of them exactly as if you'd slept through: courtships, weddings, babies, birthdays, retirements, and
        /// the requests nobody helped with are settled by the town. Then "While you were away" lists what happened.
        /// </summary>
        IEnumerator FastForwardRoutine(int days)
        {
            if (!IsReady || IsBusy) yield break;
            IsBusy = true;
            if (questLog != null) questLog.SetOpen(false);
            if (morningReport != null && morningReport.IsOpen) morningReport.Hide();
            int fromDay = Session.World.day;
            if (dayTransition != null)
            {
                dayTransition.SetText(
                    GameLocalization.IsChinese ? $"时光流逝 {days} 天……" : $"{days} days pass...",
                    GameCalendar.LongLabel(fromDay + days));
                yield return StartCoroutine(dayTransition.Fade(1f, 0.5f));
            }
            yield return null;
            Session.FastForwardDays(days);
            minuteAccumulator = 0f;
            endOfDayWarned = false;
            SnapWorld();
            if (dayTransition != null)
            {
                yield return new WaitForSecondsRealtime(0.6f);
                yield return StartCoroutine(dayTransition.Fade(0f, 0.6f));
            }
            IsBusy = false;
            if (morningReport != null)
            {
                string awayTitle = GameLocalization.IsChinese
                    ? $"离开期间小镇动态  ·  第 {fromDay}-{Session.World.day - 1} 天"
                    : $"While you were away  ·  Days {fromDay}-{Session.World.day - 1}";
                morningReport.Show(awayTitle, QuestLogFormatter.BuildAwayLines(Session.World, fromDay), stayOpen: true);
            }
        }

        /// <summary>"Yesterday in town": what each resident did yesterday and what changed (see QuestLogFormatter).</summary>
        public void ShowMorningReport()
        {
            if (morningReport == null || Session == null) return;
            var lines = QuestLogFormatter.BuildYesterdayLines(Session.World);
            if (lines.Count == 0) return;
            string title = GameLocalization.IsChinese
                ? $"昨日小镇晨报  ·  第 {Session.World.day - 1} 天"
                : $"Yesterday in town  ·  Day {Session.World.day - 1}";
            morningReport.Show(title, lines);
        }

        public void SaveGame()
        {
            var data = new SaveData
            {
                world = Session.World,
                playerPosition = player != null ? player.transform.position : Vector3.zero,
                playerYaw = player != null ? player.transform.eulerAngles.y : 0f,
                cameraYaw = cameraRig != null ? cameraRig.Yaw : 0f,
                cameraDistance = cameraRig != null ? cameraRig.Distance : 5.5f,
                hasCameraView = cameraRig != null,
                cameraMode = cameraRig != null ? (int)cameraRig.mode : 0,
                cameraPitch = cameraRig != null ? cameraRig.Pitch : 18f,
            };
            if (SaveSystem.Save(data, saveSlot, out var error))
                ShowToast(GameLocalization.IsChinese
                    ? $"已保存进度  ·  第 {Session.World.day} 天 {GameClock.FormatTime(Session.World.minute)}"
                    : $"Saved  ·  Day {Session.World.day}, {GameClock.FormatTime(Session.World.minute)}");
            else
                ShowToast(GameLocalization.T("Save failed: ", "保存失败：") + error);
        }

        public void LoadGame()
        {
            if (IsBusy) return;
            if (dialogue != null && dialogue.IsOpen) dialogue.Close();
            if (MountController.Instance != null && MountController.Instance.IsMounted)
                MountController.Instance.Dismount(player);
            if (!SaveSystem.TryLoad(saveSlot, out var data, out var error))
            {
                ShowToast(error);
                return;
            }
            Session.LoadWorld(data.world);
            if (player != null) player.Teleport(data.playerPosition, data.playerYaw);
            if (cameraRig != null)
            {
                if (data.hasCameraView)
                    cameraRig.RestoreView((CameraViewMode)data.cameraMode, data.cameraYaw, data.cameraPitch, data.cameraDistance);
                else
                    cameraRig.RestoreView(cameraRig.mode, data.cameraYaw, cameraRig.Pitch, cameraRig.Distance);
            }
            minuteAccumulator = 0f;
            endOfDayWarned = Session.IsEndOfDay;
            SnapWorld();
            ShowToast(GameLocalization.IsChinese
                ? $"已读取存档  ·  第 {Session.World.day} 天 {GameClock.FormatTime(Session.World.minute)}"
                : $"Loaded  ·  Day {Session.World.day}, {GameClock.FormatTime(Session.World.minute)}");
        }

        IEnumerator RestartRoutine()
        {
            IsBusy = true;
            if (MountController.Instance != null && MountController.Instance.IsMounted)
                MountController.Instance.Dismount(player);
            if (dayTransition != null)
            {
                dayTransition.SetText(GameLocalization.T("New game", "开始新旅程"), GameLocalization.T("Day 1", "第 1 天"));
                yield return StartCoroutine(dayTransition.Fade(1f, 0.5f));
            }
            var task = Session.StartNewGameAsync();
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) Debug.LogException(task.Exception);
            if (player != null) player.Teleport(startPosition, startYaw);
            if (cameraRig != null) cameraRig.ResetView();
            minuteAccumulator = 0f;
            endOfDayWarned = false;
            SnapWorld();
            if (dayTransition != null) yield return StartCoroutine(dayTransition.Fade(0f, 0.6f));
            IsBusy = false;
            ShowToast(GameLocalization.T("New game started (save slot unchanged).", "已开启全新旅程（原存档不受影响）。"));
        }

        // ------------------------------------------------------------------ debug overlay (F3)

        void OnGUI()
        {
            if (!showDebug || Session == null) return;
            if (debugStyle == null)
            {
                debugStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, richText = true, wordWrap = true };
            }
            GUI.Box(new Rect(Screen.width * 0.5f - 330f, 20f, 660f, 470f), BuildDebugText(), debugStyle);
        }

        string BuildDebugText()
        {
            var w = Session.World;
            var sb = new StringBuilder();
            sb.AppendLine($"<b>DEBUG (F3)</b>  Day {w.day} {GameClock.FormatTime(w.minute)}  coins {w.coins}  provider: {Session.Primary.Name}");
            foreach (var def in TownDatabase.Npcs)
            {
                var npc = w.GetNpc(def.id);
                var entry = WorldSimulation.Resolve(def, w, w.minute);
                sb.Append($"<b>{def.displayName}</b>: {entry.activity} @ {entry.location}  | skills ");
                foreach (var s in npc.skills) sb.Append($"{s.id} {s.level:0.00}  ");
                sb.Append("| goals ");
                foreach (var g in npc.goals) sb.Append($"{g.id}={g.status}  ");
                sb.AppendLine();
                if (npc.memories.Count > 0) sb.AppendLine($"   last memory: {TextTokens.Render(npc.memories[npc.memories.Count - 1].text, w)}");
            }
            sb.Append("<b>Counters</b> ");
            foreach (var c in w.counters) sb.Append($"{c.key}={c.value}  ");
            sb.AppendLine();
            sb.AppendLine($"<b>Flags</b> {string.Join(", ", w.flags)}");
            foreach (var q in w.quests) sb.AppendLine($"<b>Quest</b> {q.id}: {q.state} outcome={q.outcome ?? "-"} (deadline Day {q.deadlineDay}, {q.origin})");
            if (Session.RejectionLog.Count > 0) sb.AppendLine($"<b>Last rejection</b> {Session.RejectionLog[Session.RejectionLog.Count - 1]}");
            return sb.ToString();
        }
    }
}
