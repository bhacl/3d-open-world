using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Runs conversations and message windows on top of DialogueWindowView.</summary>
    public class DialogueController : MonoBehaviour
    {
        enum Mode { Closed, Loading, Lines, Choices }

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
        }

        public async void StartConversation(NpcAgent agent)
        {
            if (IsOpen || agent == null || manager == null || manager.Session == null) return;
            mode = Mode.Loading;
            openedFrame = Time.frameCount;
            npc = agent;
            var playerTransform = manager.Player != null ? manager.Player.transform : null;
            agent.BeginTalk(playerTransform);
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

            DialogueModel result = null;
            try { result = await manager.Session.BeginDialogueAsync(agent.npcId); }
            catch (Exception ex) { Debug.LogException(ex); }

            if (mode != Mode.Loading || npc != agent) return;
            if (result == null) { Close(); return; }
            if (result.usedFallback && result.rejectedReasons.Count > 0)
                Debug.LogWarning($"[TownPrototype] Dialogue suggestion rejected, used fallback: {string.Join("; ", result.rejectedReasons)}");

            model = result;
            if (TownEconomy.TryAdvanceMeetTown(manager.Session.World, out var mainToast))
            {
                manager.Session.RaiseChanged();
                manager.ShowToast(mainToast);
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
                    string hint = GameLocalization.IsChinese
                        ? $"[1-{labels.Count}] 或点击选择     [Esc] 离开"
                        : $"[1-{labels.Count}] or click to choose     [Esc] Walk away";
                    if (manager != null && manager.TouchControls != null) hint = GameLocalization.T("Tap an option", "轻点选项");
                    window.Show(speaker, role, lines[lineIndex], hint);
                    window.SetChoices(labels, OnChoice);
                }
            }
            else
            {
                mode = Mode.Lines;
                if (window != null)
                {
                    string hint = last
                        ? GameLocalization.T("[Space] Close", "[空格] 关闭")
                        : GameLocalization.T("[Space] Continue", "[空格] 继续");
                    if (manager != null && manager.TouchControls != null) hint = string.Empty;
                    window.Show(speaker, role, lines[lineIndex], hint);
                    window.SetChoices(null, null);
                }
            }
        }

        void Update()
        {
            if (mode == Mode.Closed || mode == Mode.Loading) return;
            if (Time.frameCount == openedFrame) return;

            if (InputReader.CancelPressed()) { Close(); return; }

            if (mode == Mode.Lines)
            {
                if (!InputReader.AdvancePressed()) return;
                if (lineIndex < lines.Count - 1)
                {
                    lineIndex++;
                    ShowCurrentLine();
                }
                else Close();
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
            var response = manager.Session.Choose(model, index);
            model = null;
            if (response.Count > 0)
            {
                openedFrame = Time.frameCount;
                BeginLines(response, false);
            }
            else Close();
        }

        public void Close()
        {
            if (mode == Mode.Closed) return;
            mode = Mode.Closed;
            ClosedFrame = Time.frameCount;
            if (window != null) window.Hide();
            if (npc != null) npc.EndTalk();
            if (manager != null && manager.cameraRig != null) manager.cameraRig.EndConversation();
            npc = null;
            model = null;
            lines.Clear();
        }
    }
}
