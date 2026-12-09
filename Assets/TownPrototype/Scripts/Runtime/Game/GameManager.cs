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
        public bool IsReady { get; private set; }
        public bool IsBusy { get; private set; }
        public float MinuteFraction => minuteAccumulator;
        public PlayerController Player => player;
        public DialogueController Dialogue => dialogue;
        public InteractionPromptView Prompt => interactionPrompt;

        float minuteAccumulator;
        bool worldDirty;
        bool endOfDayWarned;
        bool showDebug;
        Vector3 startPosition;
        float startYaw;
        bool cursorLocked;
        GUIStyle debugStyle;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TownPrototype] More than one GameManager in the scene; disabling the extra one.");
                enabled = false;
                return;
            }
            Instance = this;
            Session = GameSession.CreateDefault();
            Session.Changed += () => worldDirty = true;
            Session.Notify += ShowToast;
            FindReferences();
            EnsureUiInputActions();
            if (dialogue == null) dialogue = gameObject.AddComponent<DialogueController>();
            dialogue.Bind(this, dialogueWindow);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            foreach (var e in Session.Local.Templates.ValidateAll())
                Debug.LogWarning("[TownPrototype] Dialogue template problem: " + e);

            try { await Session.StartNewGameAsync(); }
            catch (Exception ex) { Debug.LogException(ex); }

            IsReady = true;
            SnapWorld();
            ShowToast("Day 1, morning. Rowan is outside the smithy.  (F1: controls, H: name tags, B: town book, F6: let a week pass)");
        }

        void Update()
        {
            if (!IsReady) return;
            HandleHotkeys();

            bool inDialogue = dialogue != null && dialogue.IsOpen;
            if (player != null) player.InputEnabled = !IsBusy && !inDialogue;
            UpdateCursorAndLook(inDialogue);

            bool paused = IsBusy || pauseForCapture || (pauseTimeDuringDialogue && inDialogue);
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
                    ShowToast("It's late. Head home to sleep (or press N).");
                }
            }

            if (worldDirty)
            {
                worldDirty = false;
                ApplyWorld(false);
            }
        }

        /// <summary>Third-person view: mouse looks around with a hidden cursor; the cursor comes back for UI.</summary>
        void UpdateCursorAndLook(bool inDialogue)
        {
            bool uiOpen = IsBusy || inDialogue || (questLog != null && questLog.IsOpen) || (controlsHelp != null && controlsHelp.IsOpen);
            if (cameraRig != null) cameraRig.LookEnabled = !uiOpen;
            bool wantLock = cameraRig != null && !cameraRig.IsTopDown && cameraRig.lockCursor &&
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
            if (dateDisplay != null)
                dateDisplay.Set(GameClock.DateLabel(w.day), $"{GameClock.FormatTime(w.minute)}  ·  {GameClock.PhaseName(w.minute)}", $"Coins: {w.coins}");
            if (questLog != null)
                questLog.SetContent(QuestLogFormatter.BuildTracker(w), QuestLogFormatter.BuildLog(w));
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
            if (InputReader.HelpPressed() && controlsHelp != null) controlsHelp.Toggle();
            if (InputReader.ToggleViewPressed() && cameraRig != null)
            {
                cameraRig.ToggleMode();
                ShowToast(cameraRig.IsTopDown ? "Top-down view  (V to switch back)" : "3D view  (V for top-down)");
            }
            if (Input_DebugPressed()) showDebug = !showDebug;
            if (InputReader.YesterdayPressed())
            {
                if (morningReport != null && morningReport.IsOpen) morningReport.Hide();
                else if (Session.World.day > 1) ShowMorningReport();
                else ShowToast("Nothing to report yet: it's your first day.");
            }
            if (InputReader.TownBookPressed() && morningReport != null)
            {
                if (morningReport.IsOpen) morningReport.Hide();
                else morningReport.Show($"Town book  ·  {GameClock.DateLabel(Session.World.day)}", QuestLogFormatter.BuildTownBook(Session.World), stayOpen: true);
            }
            if (InputReader.NameTagsPressed() && nameTags != null)
            {
                nameTags.visible = !nameTags.visible;
                ShowToast(nameTags.visible ? "Name tags on  (H)" : "Name tags off  (H)");
            }

            bool inDialogue = dialogue != null && dialogue.IsOpen;
            if (inDialogue || IsBusy) return;

            if (InputReader.QuestLogPressed() && questLog != null) questLog.Toggle();
            if (InputReader.CancelPressed() && questLog != null && questLog.IsOpen) questLog.SetOpen(false);
            if (InputReader.SavePressed()) SaveGame();
            if (InputReader.LoadPressed()) LoadGame();
            if (InputReader.SleepPressed()) RequestSleep();
            int fastForward = InputReader.FastForwardDaysPressed();
            if (fastForward > 0) StartCoroutine(FastForwardRoutine(fastForward));
            if (InputReader.RestartPressed()) StartCoroutine(RestartRoutine());
            if (InputReader.SkipHourPressed() && !Session.IsEndOfDay)
            {
                Session.AdvanceMinutes(60);
                ShowToast($"An hour passes. {GameClock.FormatTime(Session.World.minute)}");
            }
        }

        static bool Input_DebugPressed()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f3Key.wasPressedThisFrame;
        }

        public void Interact(Interactable target)
        {
            if (target == null || IsBusy || (dialogue != null && dialogue.IsOpen)) return;
            switch (target.kind)
            {
                case InteractionKind.Talk:
                    if (target.Agent != null && dialogue != null) dialogue.StartConversation(target.Agent);
                    break;
                case InteractionKind.Pickup:
                    Session.TryPickUp(target.targetId);
                    break;
                case InteractionKind.Sleep:
                    RequestSleep();
                    break;
                case InteractionKind.NoticeBoard:
                    if (dialogue != null)
                        dialogue.ShowMessage(string.IsNullOrEmpty(target.title) ? "Notice Board" : target.title, "Town news", Session.GetNoticeBoardLines());
                    break;
                case InteractionKind.Inspect:
                    if (!string.IsNullOrEmpty(target.targetId)) Session.MarkDiscovered(target.targetId);
                    if (dialogue != null)
                        dialogue.ShowMessage(target.title, string.Empty, (target.inspectText ?? string.Empty).Split('\n'));
                    break;
            }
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
                dayTransition.SetText($"Day {w.day}", $"{GameCalendar.LongLabel(w.day)}  ·  Morning");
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
                dayTransition.SetText($"{days} days pass...", GameCalendar.LongLabel(fromDay + days));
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
                morningReport.Show($"While you were away  ·  Days {fromDay}-{Session.World.day - 1}", QuestLogFormatter.BuildAwayLines(Session.World, fromDay), stayOpen: true);
        }

        /// <summary>"Yesterday in town": what each resident did yesterday and what changed (see QuestLogFormatter).</summary>
        public void ShowMorningReport()
        {
            if (morningReport == null || Session == null) return;
            var lines = QuestLogFormatter.BuildYesterdayLines(Session.World);
            if (lines.Count == 0) return;
            morningReport.Show($"Yesterday in town  ·  Day {Session.World.day - 1}", lines);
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
                ShowToast($"Saved  ·  Day {Session.World.day}, {GameClock.FormatTime(Session.World.minute)}");
            else
                ShowToast("Save failed: " + error);
        }

        public void LoadGame()
        {
            if (IsBusy) return;
            if (dialogue != null && dialogue.IsOpen) dialogue.Close();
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
            ShowToast($"Loaded  ·  Day {Session.World.day}, {GameClock.FormatTime(Session.World.minute)}");
        }

        IEnumerator RestartRoutine()
        {
            IsBusy = true;
            if (dayTransition != null)
            {
                dayTransition.SetText("New game", "Day 1");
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
            ShowToast("New game started (save slot unchanged).");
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
