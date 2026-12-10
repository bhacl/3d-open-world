using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TownPrototype
{
    public sealed class DialogueChoiceModel
    {
        public string label;
        public string action;
        public List<string> response = new List<string>();
    }

    /// <summary>A validated, rendered conversation ready for the UI.</summary>
    public sealed class DialogueModel
    {
        public string speakerId;
        public string speakerName;
        public string speakerRole;
        public string topic;
        public string sourceId;
        public string origin;
        public bool usedFallback;
        public List<string> lines = new List<string>();
        public List<DialogueChoiceModel> choices = new List<DialogueChoiceModel>();
        public List<string> rejectedReasons = new List<string>();
    }

    /// <summary>
    /// Engine-independent game facade. Owns the world, time, quests, rewards and saves; asks the content
    /// provider for suggestions and validates them. MonoBehaviours and EditMode tests both drive the game through this.
    /// </summary>
    public sealed class GameSession
    {
        public WorldState World { get; private set; }
        public LocalRuleContentProvider Local { get; }
        public IWorldContentProvider Primary { get; set; }
        public SuggestionValidator Validator { get; } = new SuggestionValidator();
        public List<string> RejectionLog { get; } = new List<string>();

        /// <summary>Raised after any change to the world.</summary>
        public event Action Changed;
        /// <summary>Short player-facing messages (toasts).</summary>
        public event Action<string> Notify;

        public GameSession(LocalRuleContentProvider local, IWorldContentProvider primary = null)
        {
            Local = local ?? new LocalRuleContentProvider(new DialogueTemplateSet());
            Primary = primary ?? Local;
            World = TownDatabase.CreateNewWorld();
        }

        public static GameSession CreateDefault() =>
            new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));

        /// <summary>The calendar is open-ended: the town keeps living for as long as you play.</summary>
        public bool CanSleep => true;
        public bool IsEndOfDay => World.minute >= GameClock.DayEndMinute;

        // ------------------------------------------------------------------ lifecycle

        public async Task StartNewGameAsync()
        {
            World = TownDatabase.CreateNewWorld();
            await RunMorningPassAsync();
            RaiseChanged();
        }

        public void LoadWorld(WorldState world)
        {
            World = world ?? TownDatabase.CreateNewWorld();
            // Older saves get the life simulation; people born in the game are registered again.
            LifeSimulation.EnsureLife(World);
            RaiseChanged();
        }

        /// <summary>
        /// Lets days pass without playing them: every hour and every night is simulated exactly as if you'd slept
        /// through them, and the local rules still raise (and resolve) requests. Used by the fast-forward keys, the
        /// life-simulation report and the tests. Returns the number of days simulated.
        /// </summary>
        public int FastForwardDays(int days)
        {
            int done = 0;
            for (int i = 0; i < days; i++)
            {
                WorldSimulation.AdvanceToNextDay(World);
                AcceptQuestSuggestions(Local.SuggestQuests(World));
                AcceptNewsSuggestions(Local.SuggestNews(World));
                done++;
            }
            if (done > 0) RaiseChanged();
            return done;
        }

        public int AdvanceMinutes(int minutes)
        {
            int before = World.minute;
            int ticks = WorldSimulation.Advance(World, minutes);
            if (World.minute != before) RaiseChanged();
            return ticks;
        }

        /// <summary>Sleep until the next morning. The town keeps living through the rest of the day and the night.</summary>
        public async Task<bool> SleepAsync()
        {
            WorldSimulation.AdvanceToNextDay(World);
            await RunMorningPassAsync();
            RaiseChanged();
            return true;
        }

        async Task RunMorningPassAsync()
        {
            List<QuestSuggestion> quests = null;
            try { quests = await Primary.SuggestQuestsAsync(World.Clone()); }
            catch (Exception ex) { RejectionLog.Add($"Quest provider failed: {ex.Message}"); }
            AcceptQuestSuggestions(quests);
            if (Primary != Local) AcceptQuestSuggestions(Local.SuggestQuests(World.Clone()));

            List<NewsSuggestion> news = null;
            try { news = await Primary.SuggestNewsAsync(World.Clone()); }
            catch (Exception ex) { RejectionLog.Add($"News provider failed: {ex.Message}"); }
            AcceptNewsSuggestions(news);
            if (Primary != Local) AcceptNewsSuggestions(Local.SuggestNews(World.Clone()));
        }

        int AcceptQuestSuggestions(List<QuestSuggestion> list)
        {
            if (list == null) return 0;
            int accepted = 0;
            foreach (var s in list)
            {
                var errors = new List<string>();
                if (Validator.ValidateQuest(s, World, errors))
                {
                    QuestSystem.AddFromSuggestion(World, s);
                    accepted++;
                }
                else Reject($"quest '{s?.id}'", errors);
            }
            return accepted;
        }

        void AcceptNewsSuggestions(List<NewsSuggestion> list)
        {
            if (list == null) return;
            foreach (var n in list)
            {
                var errors = new List<string>();
                if (Validator.ValidateNews(n, World, errors)) Effects.Apply(World, $"news:{n.sourceNpcId}:{n.text}");
                else Reject($"news '{n?.id}'", errors);
            }
        }

        void Reject(string what, List<string> errors)
        {
            string message = $"Rejected {what}: {string.Join("; ", errors)}";
            RejectionLog.Add(message);
            if (RejectionLog.Count > 100) RejectionLog.RemoveAt(0);
            World.Log(message);
        }

        // ------------------------------------------------------------------ dialogue

        public async Task<DialogueModel> BeginDialogueAsync(string npcId)
        {
            WorldDao.EnsureInitialized(World);
            WorldDao.MarkNpcEventsDiscovered(World, npcId);
            if (WorldDao.TryNotifyWeddingGuest(World, npcId, out var notifyToast))
                RaiseNotify(notifyToast);

            var request = new DialogueRequest { npcId = npcId, snapshot = World.Clone() };
            var rejected = new List<string>();
            DialogueSuggestion suggestion = null;
            try
            {
                if (Primary is OpenAiCompatibleContentProvider aiProvider)
                    suggestion = await aiProvider.RequestPlayerDialogueAsync(World, request, Validator);
                else
                    suggestion = await Primary.SuggestDialogueAsync(request);
            }
            catch (Exception ex) { rejected.Add($"Provider failed: {ex.Message}"); }

            bool fallback = false;
            if (suggestion == null || !Validator.ValidateDialogue(suggestion, request, World, rejected))
            {
                fallback = Primary != Local;
                suggestion = Primary != Local ? Local.SuggestDialogue(request) : null;
                var localErrors = new List<string>();
                if (suggestion == null || !Validator.ValidateDialogue(suggestion, request, World, localErrors))
                {
                    rejected.AddRange(localErrors);
                    suggestion = LocalRuleContentProvider.Generic(npcId);
                }
            }
            if (rejected.Count > 0) Reject($"dialogue for '{npcId}'", rejected);

            var model = ApplyDialogue(suggestion);
            model.usedFallback = fallback;
            model.rejectedReasons.AddRange(rejected);
            RaiseChanged();
            return model;
        }

        DialogueModel ApplyDialogue(DialogueSuggestion s)
        {
            var def = TownDatabase.GetNpc(s.speakerId);
            var model = new DialogueModel
            {
                speakerId = s.speakerId,
                speakerName = def != null ? TownDatabase.NpcName(def.id) : s.speakerId,
                speakerRole = LifeSimulation.RoleOf(World, s.speakerId),
                topic = s.topic,
                sourceId = s.sourceId,
                origin = s.origin,
            };

            if (s.newQuest != null && !string.IsNullOrEmpty(s.newQuest.id))
            {
                QuestSystem.AddFromSuggestion(World, s.newQuest);
                if (string.IsNullOrEmpty(s.offerQuestId)) s.offerQuestId = s.newQuest.id;
            }

            // Always record that the player greeted this villager (even when AI or repeatable templates omit met_player / markSeen).
            var speakerNpc = World.GetNpc(s.speakerId);
            Effects.ApplyAll(World, s.effects);
            if (!string.IsNullOrEmpty(s.offerQuestId)) QuestSystem.MarkOffered(World, s.offerQuestId);
            if (s.markSeen)
                World.dialogueSeen.Add(new DialogueSeen { templateId = s.sourceId ?? "unknown", speakerId = s.speakerId, day = World.day });
            if (speakerNpc != null && !speakerNpc.deceased && !speakerNpc.HasMemory("met_player"))
            {
                speakerNpc.memories.Add(new MemoryEntry
                {
                    day = World.day,
                    minute = World.minute,
                    tag = "met_player",
                    text = $"Met the player on Day {World.day}.",
                });
            }

            foreach (var line in s.lines) model.lines.Add(TextTokens.Render(line, World));

            var choices = s.choices;
            if ((choices == null || choices.Count == 0) && !string.IsNullOrEmpty(s.offerQuestId))
                choices = DefaultOfferChoices(s.offerQuestId);

            if (choices != null)
            {
                foreach (var c in choices)
                {
                    if (!Conditions.Evaluate(c.condition, World, s.speakerId)) continue;
                    if (!ChoiceIsApplicable(c.action)) continue;
                    var m = new DialogueChoiceModel { label = TextTokens.Render(c.label, World), action = c.action ?? "close" };
                    if (c.response != null) foreach (var r in c.response) m.response.Add(TextTokens.Render(r, World));
                    model.choices.Add(m);
                }
            }
            return model;
        }

        static List<DialogueChoiceSuggestion> DefaultOfferChoices(string questId) => new List<DialogueChoiceSuggestion>
        {
            new DialogueChoiceSuggestion { label = GameLocalization.T("I'll help.", "我来帮忙。"), action = "accept_quest:" + questId },
            new DialogueChoiceSuggestion { label = GameLocalization.T("Sorry, I can't right now.", "抱歉，我现在抽不开身。"), action = "decline_quest:" + questId },
            new DialogueChoiceSuggestion { label = GameLocalization.T("Walk away", "先告辞了"), action = "close" },
        };

        bool ChoiceIsApplicable(string action)
        {
            if (string.IsNullOrEmpty(action) || action == "close") return true;
            SplitAction(action, out var verb, out var questId);
            var q = World.GetQuest(questId);
            switch (verb)
            {
                case "accept_quest": return QuestSystem.IsOpen(q) && q.state != QuestState.Accepted;
                case "decline_quest": return QuestSystem.IsOpen(q) && q.state != QuestState.Declined;
                case "deliver_quest": return QuestSystem.CanDeliver(World, q);
                default: return false;
            }
        }

        /// <summary>Applies the chosen option and returns the lines the speaker says in response.</summary>
        public List<string> Choose(DialogueModel model, int index)
        {
            var result = new List<string>();
            if (model == null || index < 0 || index >= model.choices.Count) return result;
            var c = model.choices[index];
            SplitAction(c.action, out var verb, out var questId);
            var quest = World.GetQuest(questId);

            switch (verb)
            {
                case "accept_quest":
                    if (QuestSystem.Accept(World, questId))
                        RaiseNotify(GameLocalization.IsChinese ? $"已接取委托：{GameLocalization.QuestTitle(quest.id, quest.title)}" : $"Request accepted: {quest.title}");
                    break;
                case "decline_quest":
                    if (QuestSystem.Decline(World, questId))
                        RaiseNotify(GameLocalization.IsChinese ? $"已婉拒委托：{GameLocalization.QuestTitle(quest.id, quest.title)}" : $"Request declined: {quest.title}");
                    break;
                case "deliver_quest":
                    if (QuestSystem.TryDeliver(World, questId, out var message)) RaiseNotify(message);
                    else { result.Add(message); RaiseChanged(); return result; }
                    break;
            }
            result.AddRange(c.response);
            RaiseChanged();
            return result;
        }

        static void SplitAction(string action, out string verb, out string questId)
        {
            verb = action ?? "close";
            questId = null;
            int colon = verb.IndexOf(':');
            if (colon < 0) return;
            questId = verb.Substring(colon + 1);
            verb = verb.Substring(0, colon);
        }

        // ------------------------------------------------------------------ world interactions

        public bool TryPickUp(string pickupId)
        {
            var p = TownDatabase.GetPickup(pickupId);
            if (p == null || World.HasFlag(p.takenFlag) || !Conditions.Evaluate(p.availableWhen, World)) return false;
            World.SetFlag(p.takenFlag);
            World.AddItem(p.itemId);
            World.Log($"Picked up {p.itemId}.");
            RaiseNotify(GameLocalization.IsChinese ? $"获得物品：{TownDatabase.ItemName(p.itemId)}" : $"Picked up: {TownDatabase.ItemName(p.itemId)}");
            RaiseChanged();
            return true;
        }

        /// <summary>Sets a discovery flag from an inspectable object. Game-owned flags are refused.</summary>
        public void MarkDiscovered(string flag)
        {
            if (!TownDatabase.IsValidFlagKey(flag) || TownDatabase.GameOwnedFlags.Contains(flag)) return;
            if (World.HasFlag(flag)) return;
            World.SetFlag(flag);
            RaiseChanged();
        }

        public List<string> GetNoticeBoardLines()
        {
            var lines = new List<string>();
            for (int i = World.news.Count - 1; i >= 0 && lines.Count < 4; i--)
            {
                var n = World.news[i];
                string rendered = GameLocalization.TranslateNoticeOrDiary(TextTokens.Render(n.text, World));
                lines.Add(GameLocalization.IsChinese
                    ? $"第 {n.day} 天：{rendered}  （{TownDatabase.NpcName(n.sourceNpcId)}）"
                    : $"Day {n.day}: {rendered}  ({TownDatabase.NpcName(n.sourceNpcId)})");
            }
            if (lines.Count == 0) lines.Add(GameLocalization.T("The board is bare apart from an old festival poster.", "公告栏上目前只有一张旧的节庆海报。"));
            return lines;
        }

        public string ToJson(bool pretty = true) => UnityEngine.JsonUtility.ToJson(World, pretty);

        public void RaiseChanged() => Changed?.Invoke();
        void RaiseNotify(string message) => Notify?.Invoke(message);
    }
}
