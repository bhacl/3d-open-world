using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Runs conversations and message windows on top of DialogueWindowView.</summary>
    public class DialogueController : MonoBehaviour
    {
        enum Mode { Closed, Loading, Lines, Choices }

        const float AutoCloseRange = 4.6f;

        Mode mode = Mode.Closed;
        GameManager manager;
        DialogueWindowView window;
        readonly List<string> lines = new List<string>();
        int lineIndex;
        string speaker;
        string role;
        DialogueModel model;
        bool choicesAtEnd;
        NpcAgent npc;
        int openedFrame = -1;

        public bool IsOpen => mode != Mode.Closed;
        internal bool CanDismiss => mode == Mode.Lines || mode == Mode.Choices;
        internal bool CanAdvance => mode == Mode.Lines;
        /// <summary>Frame on which the window last closed (so the same key press can't reopen it).</summary>
        public int ClosedFrame { get; private set; } = -1;

        public void Bind(GameManager gm, DialogueWindowView view)
        {
            manager = gm;
            window = view;
            if (window != null) window.SetTapAdvance(AdvanceOrClose);
        }

        public void AdvanceOrClose()
        {
            if (mode != Mode.Lines || Time.frameCount == openedFrame) return;
            if (lineIndex < lines.Count - 1)
            {
                lineIndex++;
                TownAudioManager.PlayDialogueBlip(lineIndex);
                ShowCurrentLine();
            }
            else
            {
                Close();
            }
        }

        public async void StartConversation(NpcAgent agent)
        {
            if (IsOpen || agent == null || manager == null || manager.Session == null) return;
            mode = Mode.Loading;
            openedFrame = Time.frameCount;
            npc = agent;
            var playerTransform = manager.Player != null ? manager.Player.transform : null;
            agent.BeginTalk(playerTransform);
            TownAudioManager.PlayDialogueOpen();
            if (manager.cameraRig != null) manager.cameraRig.BeginConversation(agent.transform);
            if (manager.Player != null) manager.Player.FaceTowards(agent.transform.position);

            var def = TownDatabase.GetNpc(agent.npcId);
            speaker = def != null ? TownDatabase.NpcName(def.id) : agent.npcId;
            role = def != null ? GameManager.RoleOf(def.id) : string.Empty;
            if (window != null)
            {
                window.Show(speaker, role, "…", string.Empty);
                window.SetChoices(null, null);
                string npcId = agent.npcId;
                bool canShop = TownEconomy.IsVendor(npcId);
                window.SetQuickActions(
                    canShop, () => { Close(); manager.OpenShop(npcId); },
                    true, () => { Close(); manager.OpenInventory(npcId); });
            }

            var preWorld = manager.Session.World;
            int metBefore = preWorld != null ? QuestLogFormatter.CountMetVillagers(preWorld) : 0;

            DialogueModel result = null;
            try { result = await manager.Session.BeginDialogueAsync(agent.npcId); }
            catch (Exception ex) { Debug.LogException(ex); }

            if (mode != Mode.Loading || npc != agent) return;
            if (result == null) { Close(); return; }
            if (result.usedFallback && result.rejectedReasons.Count > 0)
                Debug.LogWarning($"[TownPrototype] Dialogue suggestion rejected, used fallback: {string.Join("; ", result.rejectedReasons)}");

            model = result;
            var world = manager.Session.World;
            if (TownEconomy.TryAdvanceMeetTown(world, out var mainToast))
            {
                manager.Session.RaiseChanged();
                manager.ShowToast(mainToast);
                TownAudioManager.PlayFanfare();
            }
            else if (world != null && !world.HasFlag("main_met_town"))
            {
                int metAfter = QuestLogFormatter.CountMetVillagers(world);
                if (metAfter > metBefore)
                {
                    manager.ShowToast(GameLocalization.IsChinese
                        ? $"已与{speaker}打招呼！（认识村民 {metAfter}/3）"
                        : $"Greeted {speaker}! (Meet villagers {metAfter}/3)");
                    TownAudioManager.PlayQuestProgress();
                }
            }
            BeginLines(result.lines, result.choices.Count > 0);
        }

        public void ShowMessage(string title, string subtitle, IList<string> messageLines)
        {
            if (IsOpen) return;
            model = null;
            npc = null;
            speaker = title;
            role = subtitle;
            openedFrame = Time.frameCount;
            if (window != null) window.SetQuickActions(false, null, false, null);
            BeginLines(messageLines, false);
        }

        void BeginLines(IList<string> newLines, bool showChoices)
        {
            lines.Clear();
            if (newLines != null) lines.AddRange(newLines);
            if (lines.Count == 0) lines.Add("…");
            lineIndex = 0;
            choicesAtEnd = showChoices;
            ShowCurrentLine();
        }

        void ShowCurrentLine()
        {
            bool last = lineIndex >= lines.Count - 1;
            if (last && choicesAtEnd && model != null && model.choices.Count > 0)
            {
                mode = Mode.Choices;
                var labels = new List<string>();
                foreach (var c in model.choices) labels.Add(c.label);
                if (window != null)
                {
                    bool isTouch = manager != null && manager.TouchControls != null;
                    string hint = isTouch
                        ? GameLocalization.T("Tap an option · Move away to leave", "轻点选项 · 移开自动关闭")
                        : GameLocalization.IsChinese
                            ? $"[1-{labels.Count}] 或点击选择 · 走开或按 Esc 离开"
                            : $"[1-{labels.Count}] or click · Walk away or Esc";
                    window.Show(speaker, role, lines[lineIndex], hint);
                    window.SetChoices(labels, OnChoice);
                }
            }
            else
            {
                mode = Mode.Lines;
                if (window != null)
                {
                    bool isTouch = manager != null && manager.TouchControls != null;
                    string hint = isTouch
                        ? (last
                            ? GameLocalization.T("Tap dialogue box to close · Move away to leave", "轻点对话框关闭 · 移动离开自动关闭")
                            : GameLocalization.T("Tap dialogue box to continue · Move away to leave", "轻点对话框继续 · 移动离开自动关闭"))
                        : (last
                            ? GameLocalization.T("[Space / Click box] Close · Walk away to close", "[空格/点击对话框] 关闭 · 走开自动关闭")
                            : GameLocalization.T("[Space / Click box] Continue · Walk away to close", "[空格/点击对话框] 继续 · 走开自动关闭"));
                    window.Show(speaker, role, lines[lineIndex], hint);
                    window.SetChoices(null, null);
                }
            }
        }

        void Update()
        {
            if (mode == Mode.Closed) return;

            // Walk / joystick away past conversation radius -> smoothly auto-close dialogue!
            if (npc != null && manager != null && manager.Player != null)
            {
                Vector3 diff = manager.Player.transform.position - npc.transform.position;
                diff.y = 0f;
                if (diff.sqrMagnitude > AutoCloseRange * AutoCloseRange)
                {
                    Close();
                    return;
                }
            }

            if (mode == Mode.Loading) return;
            if (Time.frameCount == openedFrame) return;

            if (InputReader.CancelPressed()) { Close(); return; }

            if (mode == Mode.Lines)
            {
                if (!InputReader.AdvancePressed()) return;
                AdvanceOrClose();
            }
            else if (mode == Mode.Choices)
            {
                int pick = InputReader.ChoicePressed();
                if (pick >= 0 && model != null && pick < model.choices.Count) OnChoice(pick);
            }
        }

        void OnChoice(int index)
        {
            if (mode != Mode.Choices || model == null || manager == null) return;
            TownAudioManager.PlayUiClick();
            var response = manager.Session.Choose(model, index);
            model = null;
            if (response.Count > 0)
            {
                openedFrame = Time.frameCount;
                TownAudioManager.PlayDialogueBlip(1);
                BeginLines(response, false);
            }
            else Close();
        }

        public void Close()
        {
            if (mode == Mode.Closed) return;
            mode = Mode.Closed;
            ClosedFrame = Time.frameCount;
            TownAudioManager.PlayDialogueClose();
            if (window != null) window.Hide();
            if (npc != null) npc.EndTalk();
            if (manager != null && manager.cameraRig != null) manager.cameraRig.EndConversation();
            npc = null;
            model = null;
            lines.Clear();
        }
    }
}
