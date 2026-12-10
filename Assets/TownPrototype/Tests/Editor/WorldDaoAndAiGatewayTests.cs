using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace TownPrototype.Tests
{
    /// <summary>
    /// End-to-end acceptance tests for Heavenly Dao (WorldDao), both playable event lines
    /// (Herb Shortage &amp; Villager Engagement — helped and unhelped routes), real Camera+Collider
    /// visibility gating, unified AiCallGateway (cache, budget, 1-retry, timeout, token accounting),
    /// AI OFF fallback, day rollovers, Save/Load persistence, and Notice Board 「天道纪事」.
    /// </summary>
    public class WorldDaoAndAiGatewayTests
    {
        [TearDown]
        public void TearDown()
        {
            NpcVisibilityChecker.OverrideEvaluator = null;
            GameLocalization.SetLanguage(GameLanguage.English, save: false);
        }

        static GameSession NewSession(IWorldContentProvider primary = null)
        {
            var local = new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources());
            var s = new GameSession(local, primary);
            s.StartNewGameAsync().GetAwaiter().GetResult();
            return s;
        }

        static void Sleep(GameSession s) => Assert.IsTrue(s.SleepAsync().GetAwaiter().GetResult());

        static DialogueModel Talk(GameSession s, string npcId) => s.BeginDialogueAsync(npcId).GetAwaiter().GetResult();

        static ScheduleEntry Now(GameSession s, string npcId) =>
            WorldSimulation.Resolve(TownDatabase.GetNpc(npcId), s.World, s.World.minute);

        static void AdvanceTo(GameSession s, int hour) => s.AdvanceMinutes(hour * 60 - s.World.minute);

        static int Choice(DialogueModel m, string actionPrefix)
        {
            for (int i = 0; i < m.choices.Count; i++)
                if (m.choices[i].action.StartsWith(actionPrefix)) return i;
            Assert.Fail($"No choice starting with '{actionPrefix}' in {m.sourceId}");
            return -1;
        }

        static AiContentConfig MakeEnabledConfig(int dailyLimit = 20) => new AiContentConfig
        {
            enabled = true,
            baseUrl = "http://localhost:11434/v1",
            model = "test-model",
            apiKey = "",
            timeoutSeconds = 10,
            dailyRequestLimit = dailyLimit,
            maxVisibleDistance = 16f,
        };

        [TestCase("gpt-6-luna", "low", false, "low")]
        [TestCase("gpt-6-luna", "medium", false, "medium")]
        [TestCase("gpt-6-luna", null, false, "low")]
        [TestCase("gpt-6-luna", "medium", true, "none")]
        [TestCase("deepseek-chat", "medium", false, null)]
        public void ChatRequest_UsesParametersSupportedByTheModel(string model, string effort, bool connectionTest, string expectedEffort)
        {
            var provider = new OpenAiCompatibleContentProvider(new AiContentConfig { model = model, reasoningEffort = effort });
            var buildRequest = typeof(OpenAiCompatibleContentProvider).GetMethod(
                "BuildChatRequestJson", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            string json = (string)buildRequest.Invoke(provider, new object[] { "Reply with OK.", "Ping", connectionTest });

            StringAssert.Contains($"\"model\":\"{model}\"", json);
            StringAssert.Contains("\"messages\"", json);
            if (expectedEffort == null)
            {
                StringAssert.Contains("\"temperature\":", json);
                StringAssert.DoesNotContain("\"reasoning_effort\"", json);
            }
            else
            {
                StringAssert.Contains($"\"reasoning_effort\":\"{expectedEffort}\"", json);
                StringAssert.DoesNotContain("\"temperature\"", json);
                if (connectionTest) StringAssert.Contains("\"max_completion_tokens\":64", json);
            }
        }

        // ------------------------------------------------------------------ 1. Event Line 1: Herb Shortage (Helped & Unhelped)

        [Test]
        public void EventLine1_HerbShortage_HelpedRoute_ScheduleNoticeQuestRewardAndChronicle()
        {
            var s = NewSession();
            Sleep(s); // Day 2
            Sleep(s); // Day 3 -> Western Wilds Herb Shortage begins!

            Assert.AreEqual(3, s.World.day);
            Assert.IsTrue(s.World.HasFlag("herb_shortage_active"));
            var evt = s.World.GetDaoEvent(WorldDao.HerbShortageEventId);
            Assert.IsNotNull(evt, "Herb shortage Dao event should trigger on Day 3");
            Assert.AreEqual(DaoEventStatus.Active, evt.status);
            Assert.AreEqual(3, evt.startDay);
            Assert.AreEqual(5, evt.endDay);
            Assert.AreEqual(3, evt.durationDays);
            Assert.IsTrue(evt.postedToBoard);

            // Clara adjusts her daily schedule during the shortage (visits garden_gate & shop_front)
            AdvanceTo(s, 9);
            Assert.AreEqual("garden_gate", Now(s, "clara").location);
            Assert.AreEqual("seek_herbs", Now(s, "clara").activity);
            AdvanceTo(s, 11);
            Assert.AreEqual("shop_front", Now(s, "clara").location);
            Assert.AreEqual("ask_otto", Now(s, "clara").activity);

            // Reading the Notice Board discovers the public event for 「天道纪事」
            Assert.IsFalse(evt.discoveredByPlayer, "Undiscovered before reading board or talking to Clara");
            WorldDao.MarkPublicBoardEventsDiscovered(s.World);
            Assert.IsTrue(evt.discoveredByPlayer);
            Assert.IsTrue(WorldDao.GetDiscoveredEvents(s.World).Exists(e => e.id == WorldDao.HerbShortageEventId));

            // Quest issued once & Clara offers it
            var q = s.World.GetQuest(WorldDao.HerbShortageQuestId);
            Assert.IsNotNull(q);
            Assert.IsTrue(evt.questIssued);
            Assert.IsFalse(WorldDao.CanIssueQuestForEvent(s.World, evt.id), "Same event quest must only be issued once");

            // Intro then offer
            var first = Talk(s, "clara");
            if (first.sourceId == "clara_intro") first = Talk(s, "clara");
            Assert.AreEqual("clara_offer_restock_herbs", first.sourceId);
            s.Choose(first, Choice(first, "accept_quest"));
            Assert.AreEqual(QuestState.Accepted, q.state);

            // Gather alternate herbs at north_ridge and deliver
            Assert.IsTrue(s.TryPickUp("pickup_ridge_herbs"));
            Assert.IsTrue(s.World.HasItem("ridge_herbs"));
            int coinsBefore = s.World.coins;

            var deliver = Talk(s, "clara");
            Assert.AreEqual("clara_has_ridge_herbs", deliver.sourceId);
            s.Choose(deliver, Choice(deliver, "deliver_quest"));

            Assert.AreEqual(QuestState.Completed, q.state);
            Assert.AreEqual(coinsBefore + 15, s.World.coins, "Reward settled once (+15 coins)");
            Assert.IsTrue(evt.rewardSettled);
            Assert.IsFalse(WorldDao.TrySettleEventRewardOnce(s.World, evt.id, 15), "Reward cannot be settled a second time");
            Assert.AreEqual(coinsBefore + 15, s.World.coins);

            // Duplicate delivery or re-adding quest must do nothing
            Assert.IsFalse(QuestSystem.TryDeliver(s.World, q.id, out _));
            int questCountBefore = s.World.quests.Count;
            QuestSystem.AddFromSuggestion(s.World, new QuestSuggestion
            {
                id = "side_clara_restock_herbs_dup",
                giverNpcId = "clara",
                sourceGoal = "clara.restock_herbs",
                sourceEvent = WorldDao.HerbShortageEventId,
                title = "Duplicate",
                description = "Should be blocked",
            });
            Assert.AreEqual(questCountBefore, s.World.quests.Count, "Duplicate quest for the same event must be blocked");

            // Event resolved by player, shortage flag cleared, Clara returns to normal schedule
            Assert.AreEqual(DaoEventStatus.ResolvedByPlayer, evt.status);
            Assert.IsFalse(s.World.HasFlag("herb_shortage_active"));
            Assert.IsTrue(s.World.HasFlag("herb_shortage_helped"));
            Assert.AreEqual("clara_stall", Now(s, "clara").location, "Clara returns to her herb stall");

            // Next day follow-up dialogue reflects player help
            Sleep(s);
            var followUp = Talk(s, "clara");
            Assert.AreEqual("clara_herb_helped", followUp.sourceId);
        }

        [Test]
        public void EventLine1_HerbShortage_UnhelpedRoute_TownSolvesOnItsOwn()
        {
            var s = NewSession();
            Sleep(s); // Day 2
            Sleep(s); // Day 3 (shortage begins, Days 3..5)
            int relBefore = s.World.GetNpc("clara").GetRelationship("mabel");

            // Player ignores the shortage and sleeps through Days 4, 5, 6
            Sleep(s); // Day 4
            Sleep(s); // Day 5
            Assert.AreEqual(DaoEventStatus.Active, s.World.GetDaoEvent(WorldDao.HerbShortageEventId).status);
            Sleep(s); // Day 6 -> settles without player!

            var evt = s.World.GetDaoEvent(WorldDao.HerbShortageEventId);
            Assert.AreEqual(DaoEventStatus.ResolvedByTown, evt.status);
            Assert.IsFalse(s.World.HasFlag("herb_shortage_active"));
            Assert.IsTrue(s.World.HasFlag("herb_shortage_self_solved"));
            Assert.IsFalse(s.TryPickUp("pickup_ridge_herbs"), "Ridge herbs pickup disappears once shortage ends");
            Assert.Greater(s.World.GetNpc("clara").GetRelationship("mabel"), relBefore, "Clara and Mabel grew closer");

            // Visiting Clara later reveals how she & Mabel solved it
            var m = Talk(s, "clara");
            if (m.sourceId == "clara_intro") m = Talk(s, "clara");
            Assert.AreEqual("clara_herb_self_solved", m.sourceId);
            Assert.IsTrue(evt.discoveredByPlayer, "Talking to Clara reveals the event & outcome to 「天道纪事」");
            Assert.IsFalse(string.IsNullOrEmpty(evt.outcomeEn));
            Assert.IsFalse(string.IsNullOrEmpty(evt.outcomeZh));
        }

        // ------------------------------------------------------------------ 2. Event Line 2: Engagement & Wedding (Helped & Unhelped)

        static int FastForwardUntil(GameSession s, Func<WorldState, bool> cond, int maxDay, string what)
        {
            while (!cond(s.World))
            {
                if (s.World.day >= maxDay) Assert.Fail($"{what} did not occur by Day {maxDay}");
                s.FastForwardDays(1);
            }
            return s.World.day;
        }

        [Test]
        public void EventLine2_Engagement_HelpedByNotifyingAndFlowers_SingleRewardAndPostWeddingChanges()
        {
            var s = NewSession();
            FastForwardUntil(s, w => w.GetBond("hugo", "wren").stage == BondStage.Engaged, 65, "Hugo & Wren engagement");

            string engId = WorldDao.EngagementEventId("hugo", "wren");
            var evt = s.World.GetDaoEvent(engId);
            Assert.IsNotNull(evt, "Engagement should create a WorldDao event");
            Assert.AreEqual(DaoEventStatus.Active, evt.status);
            Assert.IsTrue(evt.postedToBoard);

            // Help path A: Notify 2 neighbours (Otto & Mabel) -> sets wedding_guests_notified & settles reward ONCE
            int coinsStart = s.World.coins;
            Talk(s, "otto");
            Assert.AreEqual(1, s.World.weddingNotifiedNpcs.Count);
            Assert.IsFalse(s.World.HasFlag("wedding_guests_notified"));

            Talk(s, "mabel");
            Assert.AreEqual(2, s.World.weddingNotifiedNpcs.Count);
            Assert.IsTrue(s.World.HasFlag("wedding_guests_notified"));
            Assert.IsTrue(evt.rewardSettled);
            Assert.AreEqual(coinsStart + 15, s.World.coins, "Notifying guests settles event reward once (+15 coins)");

            // Talking to a 3rd neighbour does NOT double-settle the reward
            Talk(s, "clara");
            Assert.AreEqual(coinsStart + 15, s.World.coins);

            // Hugo & Wren acknowledge the player spreading the word
            var wrenLines = new List<string>();
            for (int i = 0; i < 4; i++) wrenLines.Add(Talk(s, "wren").sourceId);
            CollectionAssert.Contains(wrenLines, "wren_guests_notified");

            // Wedding proceeds on its planned Sunday -> post-wedding move-in & dialogue reflect player help
            FastForwardUntil(s, w => w.GetBond("hugo", "wren").stage == BondStage.Married, 90, "Hugo & Wren wedding");
            Assert.AreEqual(DaoEventStatus.ResolvedByPlayer, evt.status);
            Assert.AreEqual("inn_rooms", s.World.GetNpc("wren").homeId, "Wren moved into the inn");
            StringAssert.Contains("invitations", evt.outcomeEn);

            var postWren = new List<string>();
            for (int i = 0; i < 4; i++) postWren.Add(Talk(s, "wren").sourceId);
            CollectionAssert.Contains(postWren, "wren_new_home");
        }

        [Test]
        public void EventLine2_Engagement_UnhelpedRoute_ProceedsOnScheduleAndUpdatesHomeAndChronicle()
        {
            var s = NewSession();
            FastForwardUntil(s, w => w.GetBond("hugo", "wren").stage == BondStage.Engaged, 65, "Hugo & Wren engagement");
            string engId = WorldDao.EngagementEventId("hugo", "wren");
            var evt = s.World.GetDaoEvent(engId);
            Assert.AreEqual(DaoEventStatus.Active, evt.status);

            // Player does not participate at all -> wedding still happens on Sunday
            FastForwardUntil(s, w => w.GetBond("hugo", "wren").stage == BondStage.Married, 90, "Hugo & Wren wedding");
            Assert.AreEqual(DaoEventStatus.ResolvedByTown, evt.status);
            Assert.AreEqual("inn_rooms", s.World.GetNpc("wren").homeId);
            Assert.IsTrue(s.World.GetHome("wren_cabin").Vacant);
            StringAssert.Contains("Mabel's garden flowers", evt.outcomeEn);

            // Visiting Hugo/Wren afterwards tells the player what happened
            var hugoLines = new List<string>();
            for (int i = 0; i < 4; i++) hugoLines.Add(Talk(s, "hugo").sourceId);
            CollectionAssert.Contains(hugoLines, "hugo_new_home");
        }

        // ------------------------------------------------------------------ 3. Real Camera + Collider Visibility & 0 API Calls When Invisible/Away

        [Test]
        public void CameraVisibility_TurnedAwayBehindWallOrLeftArea_ZeroApiCallsWhileLifeAdvances()
        {
            // Set up real Unity Camera, Player, NPC, and Wall collider in EditMode
            var camGo = new GameObject("TestCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.aspect = 16f / 9f;

            var playerGo = new GameObject("TestPlayer");
            var npcGo = new GameObject("TestNpc_Clara");
            var wallGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallGo.name = "TestWall";

            try
            {
                playerGo.transform.position = new Vector3(0f, 0f, 0f);
                npcGo.transform.position = new Vector3(0f, 0f, 6f);
                camGo.transform.position = new Vector3(0f, 1.8f, -2f);
                camGo.transform.LookAt(npcGo.transform.position + Vector3.up * 1.0f);
                wallGo.transform.position = new Vector3(0f, 1.5f, 30f); // out of the way initially
                wallGo.transform.localScale = new Vector3(6f, 4f, 0.5f);
                Physics.SyncTransforms();

                // Bind visibility checker to this real camera + physics scene
                NpcVisibilityChecker.OverrideEvaluator = id =>
                {
                    bool vis = NpcVisibilityChecker.EvaluateTransform(npcGo.transform, cam, playerGo.transform, 16f, out var reason);
                    return (vis, reason);
                };

                int actualApiCalls = 0;
                string lastPromptSeen = null;
                var provider = new OpenAiCompatibleContentProvider(MakeEnabledConfig(dailyLimit: 10), (sys, user, ct) =>
                {
                    actualApiCalls++;
                    lastPromptSeen = user;
                    return Task.FromResult(new AiTransportResult
                    {
                        ok = true,
                        promptTokens = 140,
                        completionTokens = 42,
                        content = "{\"topic\":\"update\",\"lines\":[\"While you were away, {npc:mabel} and I blended garden mint to weather the herb shortage!\"],\"effects\":[\"rel:clara:player:+1\"],\"offerQuestId\":\"\"}"
                    });
                });

                var s = NewSession(provider);

                // (A) Camera turned 180 degrees away -> NOT visible -> 0 API calls!
                camGo.transform.LookAt(new Vector3(0f, 1.0f, -20f));
                Physics.SyncTransforms();
                Assert.IsFalse(NpcVisibilityChecker.EvaluateTransform(npcGo.transform, cam, playerGo.transform, 16f, out var rAway));
                Assert.IsTrue(rAway == "outside_frustum" || rAway == "outside_viewport", rAway);
                var mAway = Talk(s, "clara");
                Assert.AreEqual(0, actualApiCalls, "Turned-away camera must make 0 API requests");
                Assert.AreEqual(0, s.World.aiUsage.todayRequests);
                Assert.AreEqual(1, s.World.aiUsage.skippedInvisible);
                Assert.IsTrue(mAway.usedFallback);

                // (B) Camera looking at NPC, but solid wall collider in between -> occluded -> 0 API calls!
                camGo.transform.LookAt(npcGo.transform.position + Vector3.up * 1.0f);
                wallGo.transform.position = new Vector3(0f, 1.5f, 3f);
                Physics.SyncTransforms();
                Assert.IsFalse(NpcVisibilityChecker.EvaluateTransform(npcGo.transform, cam, playerGo.transform, 16f, out var rWall));
                StringAssert.StartsWith("occluded", rWall);
                Talk(s, "clara");
                Assert.AreEqual(0, actualApiCalls, "Behind-wall NPC must make 0 API requests");
                Assert.AreEqual(2, s.World.aiUsage.skippedInvisible);

                // (C) Player leaves area (distance = 45m > 16m), wall moved away -> out of range -> 0 API calls!
                wallGo.transform.position = new Vector3(0f, 1.5f, 100f);
                playerGo.transform.position = new Vector3(45f, 0f, 0f);
                camGo.transform.position = new Vector3(45f, 1.8f, -2f);
                camGo.transform.LookAt(npcGo.transform.position + Vector3.up * 1.0f);
                Physics.SyncTransforms();
                Assert.IsFalse(NpcVisibilityChecker.EvaluateTransform(npcGo.transform, cam, playerGo.transform, 16f, out var rFar));
                Assert.AreEqual("out_of_range", rFar);
                Talk(s, "clara");
                Assert.AreEqual(0, actualApiCalls, "Left-area NPC must make 0 API requests");
                Assert.AreEqual(3, s.World.aiUsage.skippedInvisible);

                // (D) Days pass while player is away: daily refresh, routines, Notice Board, Herb Shortage & life events advance with 0 API calls!
                for (int i = 0; i < 5; i++) Sleep(s); // Day 1 -> Day 6
                WorldDao.MarkPublicBoardEventsDiscovered(s.World);
                s.GetNoticeBoardLines();
                Assert.AreEqual(0, actualApiCalls, "Daily refresh, fast-forward, routines, Notice Board & Chronicle must make 0 API calls");
                Assert.AreEqual(0, s.World.aiUsage.totalRequests);
                Assert.AreEqual(DaoEventStatus.ResolvedByTown, s.World.GetDaoEvent(WorldDao.HerbShortageEventId).status,
                    "Herb shortage still started and resolved by itself while player was away");
                Assert.IsTrue(s.World.HasFlag("herb_shortage_self_solved"));
                Assert.IsTrue(LifeSimulation.IsPresent(s.World, "bram"), "Bram returned from the fair on Day 5 while player was away");

                // (E) Player returns beside Clara with clear line of sight and talks -> NOW calls AI once with away-event context!
                playerGo.transform.position = new Vector3(0f, 0f, 3f);
                camGo.transform.position = new Vector3(0f, 1.8f, 0f);
                camGo.transform.LookAt(npcGo.transform.position + Vector3.up * 1.0f);
                Physics.SyncTransforms();
                Assert.IsTrue(NpcVisibilityChecker.EvaluateTransform(npcGo.transform, cam, playerGo.transform, 16f, out var rVis), rVis);

                var mBack = Talk(s, "clara");
                Assert.AreEqual(1, actualApiCalls, "Visible active conversation triggers exactly 1 API request");
                Assert.AreEqual(1, s.World.aiUsage.todayRequests);
                Assert.AreEqual(1, s.World.aiUsage.totalRequests);
                Assert.AreEqual(140, s.World.aiUsage.todayPromptTokens);
                Assert.AreEqual(42, s.World.aiUsage.todayCompletionTokens);
                Assert.IsTrue(s.World.aiUsage.todayTokensProvided);
                Assert.IsFalse(mBack.usedFallback);
                StringAssert.Contains("WORLD_DAO_EVENTS", lastPromptSeen);
                StringAssert.Contains("garden mint", string.Join(" ", mBack.lines));

                // (F) Talking again for the same event hits cache -> still 1 API call!
                var mCached = Talk(s, "clara");
                Assert.AreEqual(1, actualApiCalls, "Same event should reuse cached dialogue without extra API call");
                Assert.AreEqual(1, s.World.aiUsage.cacheHits);
                Assert.IsFalse(mCached.usedFallback);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(playerGo);
                UnityEngine.Object.DestroyImmediate(npcGo);
                UnityEngine.Object.DestroyImmediate(wallGo);
            }
        }

        // ------------------------------------------------------------------ 4. AI OFF, Validation 1-Retry, Timeout, Failure & Missing Tokens

        [Test]
        public void AiOff_MakesZeroApiCalls_CountsTemplateFallback_AndKeepsGameplayWorking()
        {
            NpcVisibilityChecker.OverrideEvaluator = _ => (true, "visible");
            int apiCalls = 0;
            var cfg = MakeEnabledConfig();
            cfg.enabled = false;
            var provider = new OpenAiCompatibleContentProvider(cfg, (sys, user, ct) =>
            {
                apiCalls++;
                return Task.FromResult(new AiTransportResult { ok = true, content = "{\"lines\":[\"Should not run\"]}" });
            });

            var s = NewSession(provider);
            var m = Talk(s, "rowan");
            Assert.AreEqual(0, apiCalls);
            Assert.AreEqual(0, s.World.aiUsage.todayRequests);
            Assert.AreEqual(1, s.World.aiUsage.templateFallbacks);
            Assert.AreEqual("rowan_d1_intro", m.sourceId);
        }

        [Test]
        public void ValidationFailure_ReChecksVisibilityAndBudget_RetriesAtMostOnce_AndLogsOutcomesAndMissingTokens()
        {
            bool npcVisible = true;
            NpcVisibilityChecker.OverrideEvaluator = _ => (npcVisible, npcVisible ? "visible" : "turned_away");

            // Case 1: First response invalid (invented NPC token), retry succeeds with omitted tokens (-1)
            int calls = 0;
            var pRetryOk = new OpenAiCompatibleContentProvider(MakeEnabledConfig(dailyLimit: 5), (sys, user, ct) =>
            {
                calls++;
                if (calls == 1)
                {
                    return Task.FromResult(new AiTransportResult
                    {
                        ok = true,
                        content = "{\"lines\":[\"Ask {npc:ghost_npc_999} about the bridge.\"]}" // fails validation!
                    });
                }
                return Task.FromResult(new AiTransportResult
                {
                    ok = true,
                    promptTokens = -1,
                    completionTokens = -1,
                    content = "{\"lines\":[\"The forge is warm today, neighbour.\"],\"effects\":[\"rel:rowan:player:+1\"]}"
                });
            });

            var s1 = NewSession(pRetryOk);
            var m1 = Talk(s1, "rowan");
            Assert.AreEqual(2, calls, "1 initial call + 1 retry");
            Assert.AreEqual(2, s1.World.aiUsage.todayRequests, "Both initial call and retry count toward API usage");
            Assert.AreEqual(AiCallOutcome.ValidationFailed, s1.World.aiUsage.callLogs[0].outcome);
            Assert.IsFalse(s1.World.aiUsage.callLogs[0].isRetry);
            Assert.AreEqual(AiCallOutcome.Success, s1.World.aiUsage.callLogs[1].outcome);
            Assert.IsTrue(s1.World.aiUsage.callLogs[1].isRetry);
            Assert.IsFalse(s1.World.aiUsage.todayTokensProvided, "When API omits usage, token tracking stays false (UI shows 未提供)");
            Assert.IsFalse(m1.usedFallback);

            // Case 2: Both attempts fail validation -> strictly capped at 2 calls (max 1 retry) + local fallback!
            int calls2 = 0;
            var pAlwaysInvalid = new OpenAiCompatibleContentProvider(MakeEnabledConfig(dailyLimit: 5), (sys, user, ct) =>
            {
                calls2++;
                return Task.FromResult(new AiTransportResult { ok = true, content = "{\"lines\":[\"Bad {item:fake_sword_999}\"]}" });
            });
            var s2 = NewSession(pAlwaysInvalid);
            var m2 = Talk(s2, "rowan");
            Assert.AreEqual(2, calls2, "Must retry at most once");
            Assert.AreEqual(2, s2.World.aiUsage.todayRequests);
            Assert.AreEqual(1, s2.World.aiUsage.templateFallbacks);
            Assert.IsTrue(m2.usedFallback);
            Assert.AreEqual("rowan_d1_intro", m2.sourceId);

            // Case 3: Timeout & RequestFailed logging + local fallback
            int calls3 = 0;
            var pErrors = new OpenAiCompatibleContentProvider(MakeEnabledConfig(dailyLimit: 5), (sys, user, ct) =>
            {
                calls3++;
                if (calls3 == 1) return Task.FromResult(new AiTransportResult { ok = false, timedOut = true, error = "Timed out" });
                return Task.FromResult(new AiTransportResult { ok = false, error = "HTTP 503 Service Unavailable" });
            });
            var s3 = NewSession(pErrors);
            var mTimeout = Talk(s3, "rowan");
            Assert.IsTrue(mTimeout.usedFallback);
            Assert.AreEqual(AiCallOutcome.Timeout, s3.World.aiUsage.callLogs[0].outcome);

            var mFailed = Talk(s3, "mabel");
            Assert.IsTrue(mFailed.usedFallback);
            Assert.AreEqual(AiCallOutcome.RequestFailed, s3.World.aiUsage.callLogs[1].outcome);
            Assert.AreEqual(2, s3.World.aiUsage.templateFallbacks);

            // Case 4: NPC becomes invisible before retry -> retry is skipped (1 API call only, skippedInvisible++)
            bool vis4 = true;
            NpcVisibilityChecker.OverrideEvaluator = _ => (vis4, vis4 ? "visible" : "turned_away");
            int calls4 = 0;
            var pHideBeforeRetry = new OpenAiCompatibleContentProvider(MakeEnabledConfig(dailyLimit: 5), (sys, user, ct) =>
            {
                calls4++;
                vis4 = false; // camera turns away while request was in flight!
                return Task.FromResult(new AiTransportResult { ok = true, content = "{\"lines\":[\"Bad {npc:no_such_npc}\"]}" });
            });
            var s4 = NewSession(pHideBeforeRetry);
            var m4 = Talk(s4, "rowan");
            Assert.AreEqual(1, calls4, "Must NOT retry when NPC is no longer visible");
            Assert.AreEqual(1, s4.World.aiUsage.skippedInvisible);
            Assert.IsTrue(m4.usedFallback);
        }

        [Test]
        public void DaoEventsQuestsAndOutcomes_SurviveSaveLoad_WithoutDuplicateQuestOrReward()
        {
            var s = NewSession();
            Sleep(s); // Day 2
            Sleep(s); // Day 3 -> herb shortage active
            WorldDao.MarkPublicBoardEventsDiscovered(s.World);
            var offer = Talk(s, "clara");
            if (offer.sourceId == "clara_intro") offer = Talk(s, "clara");
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_ridge_herbs"));
            var deliver = Talk(s, "clara");
            s.Choose(deliver, Choice(deliver, "deliver_quest"));

            int coinsBeforeSave = s.World.coins;
            string json = SaveSystem.Serialize(new SaveData { world = s.World, playerPosition = Vector3.zero, playerYaw = 0f });
            var loaded = SaveSystem.Deserialize(json);
            var restored = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            restored.LoadWorld(loaded.world);

            var evt = restored.World.GetDaoEvent(WorldDao.HerbShortageEventId);
            Assert.IsNotNull(evt);
            Assert.AreEqual(DaoEventStatus.ResolvedByPlayer, evt.status);
            Assert.IsTrue(evt.discoveredByPlayer);
            Assert.IsTrue(evt.questIssued);
            Assert.IsTrue(evt.rewardSettled);
            Assert.IsFalse(string.IsNullOrEmpty(evt.outcomeEn));
            Assert.IsFalse(string.IsNullOrEmpty(evt.outcomeZh));
            Assert.AreEqual(coinsBeforeSave, restored.World.coins);
            Assert.IsFalse(WorldDao.TrySettleEventRewardOnce(restored.World, evt.id, 15));
            Assert.IsFalse(WorldDao.CanIssueQuestForEvent(restored.World, evt.id));
        }

        // ------------------------------------------------------------------ 5. Daily Budget Persistence Across Save/Load & Day Rollover

        [Test]
        public void BudgetLimit_PersistsAcrossSaveLoad_FallsBackToLocalQuestsAndDialogue_ResetsNextDay()
        {
            NpcVisibilityChecker.OverrideEvaluator = _ => (true, "visible");
            int apiCalls = 0;
            AiContentConfig cfg = MakeEnabledConfig(dailyLimit: 2);
            AiChatTransport transport = (sys, user, ct) =>
            {
                apiCalls++;
                return Task.FromResult(new AiTransportResult
                {
                    ok = true,
                    promptTokens = 80,
                    completionTokens = 30,
                    content = "{\"lines\":[\"Lovely morning in town!\"],\"effects\":[]}"
                });
            };

            var s = NewSession(new OpenAiCompatibleContentProvider(cfg, transport));
            Sleep(s); // Day 2 -> Rowan has open side quest 'side_rowan_repair_hoe'

            // Spend the entire Day 2 quota (2 requests: Otto & Mabel)
            Talk(s, "otto");
            Talk(s, "mabel");
            Assert.AreEqual(2, apiCalls);
            Assert.AreEqual(2, s.World.aiUsage.todayRequests);
            Assert.AreEqual(2, s.World.aiUsage.totalRequests);
            Assert.AreEqual(0, s.World.aiUsage.Remaining(cfg.dailyRequestLimit));

            // Save & Load into a brand-new GameSession on the SAME day -> used quota MUST persist!
            string saveJson = SaveSystem.Serialize(new SaveData { world = s.World, playerPosition = Vector3.zero, playerYaw = 0f });
            var loaded = SaveSystem.Deserialize(saveJson);
            Assert.IsNotNull(loaded);

            var restored = new GameSession(
                new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()),
                new OpenAiCompatibleContentProvider(cfg, transport));
            restored.LoadWorld(loaded.world);

            Assert.AreEqual(2, restored.World.aiUsage.todayRequests, "Same-day quota usage must survive Save/Load");
            Assert.AreEqual(2, restored.World.aiUsage.totalRequests);
            Assert.AreEqual(0, restored.World.aiUsage.Remaining(cfg.dailyRequestLimit));

            // Talk to Rowan after budget is exhausted -> 0 new API calls, skippedBudget increments, STILL offers side quest via local template!
            var rowanOffer = Talk(restored, "rowan");
            Assert.AreEqual(2, apiCalls, "Exhausted budget must block new API requests");
            Assert.AreEqual(1, restored.World.aiUsage.skippedBudget);
            Assert.IsTrue(rowanOffer.usedFallback);
            Assert.AreEqual("rowan_d2_offer", rowanOffer.sourceId, "Local template seamlessly handles dialogue & quest offer");
            restored.Choose(rowanOffer, Choice(rowanOffer, "accept_quest"));
            Assert.AreEqual(QuestState.Accepted, restored.World.GetQuest("side_rowan_repair_hoe").state);

            // Advance to Day 3 -> daily quota resets while cumulative totalRequests persists!
            Sleep(restored);
            Assert.AreEqual(3, restored.World.day);
            Assert.AreEqual(0, restored.World.aiUsage.todayRequests, "Daily request count resets on new game day");
            Assert.AreEqual(2, restored.World.aiUsage.totalRequests, "Cumulative count persists across days");
            Assert.AreEqual(2, restored.World.aiUsage.Remaining(cfg.dailyRequestLimit));

            Talk(restored, "theo");
            Assert.AreEqual(3, apiCalls, "New day allows fresh API requests again");
            Assert.AreEqual(1, restored.World.aiUsage.todayRequests);
            Assert.AreEqual(3, restored.World.aiUsage.totalRequests);
        }

        // ------------------------------------------------------------------ 6. Bilingual Template & Translation Validation

        [Test]
        public void AllNewTemplatesAndChineseTranslations_ValidateCleanly()
        {
            var en = DialogueTemplateSet.LoadFromResources();
            var enErrors = en.ValidateAll();
            Assert.IsEmpty(enErrors, string.Join("\n", enErrors));

            var zh = DialogueTranslationSet.LoadChinese();
            var zhErrors = new List<string>();
            foreach (var t in en.templates)
            {
                if (!zh.TryGetTemplate(t.id, out var tr) || tr.lines == null || tr.lines.Length == 0)
                {
                    zhErrors.Add($"Missing ZH translation for template '{t.id}'.");
                    continue;
                }
                foreach (var line in tr.lines) TextTokens.Validate(line, zhErrors);
                if (t.choices != null && tr.choices != null && tr.choices.Length != t.choices.Length)
                    zhErrors.Add($"Choice count mismatch in ZH template '{t.id}'.");
            }
            Assert.IsEmpty(zhErrors, string.Join("\n", zhErrors));
        }

        [Test]
        public void GraphicsQualityPresets_HaveDistinctSharpnessAndCycleCleanly()
        {
            var prev = GraphicsQualityManager.Current;
            try
            {
                var low = GraphicsQualityManager.GetProfile(GraphicsQualityLevel.Performance);
                var mid = GraphicsQualityManager.GetProfile(GraphicsQualityLevel.Balanced);
                var high = GraphicsQualityManager.GetProfile(GraphicsQualityLevel.High);

                Assert.Less(low.renderScale, mid.renderScale);
                Assert.AreEqual(1.0f, mid.renderScale);
                Assert.GreaterOrEqual(high.renderScale, mid.renderScale);
                Assert.Less(low.msaa, mid.msaa);
                Assert.Less(mid.msaa, high.msaa);
                Assert.Less(low.webMaxDpr, mid.webMaxDpr);
                Assert.Less(mid.webMaxDpr, high.webMaxDpr);

                GraphicsQualityManager.SetQuality(GraphicsQualityLevel.Performance, save: false);
                Assert.AreEqual(GraphicsQualityLevel.Performance, GraphicsQualityManager.Current);
                Assert.AreEqual(GraphicsQualityLevel.Balanced, GraphicsQualityManager.CycleQuality(save: false));
                Assert.AreEqual(GraphicsQualityLevel.High, GraphicsQualityManager.CycleQuality(save: false));
                Assert.AreEqual(GraphicsQualityLevel.Performance, GraphicsQualityManager.CycleQuality(save: false));

                GameLocalization.SetLanguage(GameLanguage.Chinese, save: false);
                StringAssert.Contains("标准", GraphicsQualityManager.ButtonLabel(GraphicsQualityLevel.Balanced));
                StringAssert.Contains("高清", GraphicsQualityManager.ButtonLabel(GraphicsQualityLevel.High));
                StringAssert.Contains("流畅", GraphicsQualityManager.ButtonLabel(GraphicsQualityLevel.Performance));
            }
            finally
            {
                GraphicsQualityManager.SetQuality(prev, save: false);
            }
        }

        [Test]
        public void QuestWaypointResolver_GuidesMainAndSideQuestsAccurately()
        {
            var s = NewSession();
            // Day 1: Main quest guides player to first unmet villager (Rowan)
            var t1 = QuestWaypointResolver.PickActiveTarget(s.World, null);
            Assert.IsNotNull(t1);
            Assert.IsTrue(t1.isMainQuest);
            Assert.AreEqual(WaypointTargetKind.Npc, t1.kind);
            Assert.AreEqual("rowan", t1.targetId);

            // Day 3 Herb Shortage: Clara offers quest -> Accept -> guides to pickup_ridge_herbs at north_ridge -> pick up -> guides back to Clara!
            Sleep(s);
            Sleep(s);
            var offer = Talk(s, "clara");
            if (offer.sourceId == "clara_intro") offer = Talk(s, "clara");
            s.Choose(offer, Choice(offer, "accept_quest"));

            var tPickup = QuestWaypointResolver.PickActiveTarget(s.World, null);
            Assert.AreEqual("quest:side_clara_restock_herbs", tPickup.id);
            Assert.AreEqual(WaypointTargetKind.Pickup, tPickup.kind);
            Assert.AreEqual("pickup_ridge_herbs", tPickup.targetId);
            Assert.AreEqual("north_ridge", tPickup.fallbackLocationId);

            Assert.IsTrue(s.TryPickUp("pickup_ridge_herbs"));
            var tDeliver = QuestWaypointResolver.PickActiveTarget(s.World, null);
            Assert.AreEqual("quest:side_clara_restock_herbs", tDeliver.id);
            Assert.AreEqual(WaypointTargetKind.Npc, tDeliver.kind);
            Assert.AreEqual("clara", tDeliver.targetId);

            // Main Quest 2 (Bridge): guides to West Wilds gather -> Workbench when materials ready -> BridgeRepair when kit crafted!
            s.World.SetFlag("main_met_town");
            var tGather = QuestWaypointResolver.PickActiveTarget(s.World, "main:east_bridge");
            Assert.AreEqual(WaypointTargetKind.GatherTimber, tGather.kind);

            s.World.AddItem("timber", 3);
            s.World.AddItem("iron_nails", 1);
            var tCraft = QuestWaypointResolver.PickActiveTarget(s.World, "main:east_bridge");
            Assert.AreEqual(WaypointTargetKind.Workbench, tCraft.kind);

            s.World.AddItem("bridge_kit", 1);
            var tBridge = QuestWaypointResolver.PickActiveTarget(s.World, "main:east_bridge");
            Assert.AreEqual(WaypointTargetKind.BridgeRepair, tBridge.kind);
        }

        [Test]
        public void GraphicsQualityManager_DefaultsTo120FpsCap_AndCyclesCleanly()
        {
            int prevFps = GraphicsQualityManager.TargetFrameRate;
            try
            {
                Assert.AreEqual(120, GraphicsQualityManager.DefaultTargetFrameRate);
                Assert.AreEqual(120, GraphicsQualityManager.SanitizeFrameRate(999));
                Assert.AreEqual(60, GraphicsQualityManager.SanitizeFrameRate(60));
                Assert.AreEqual(0, GraphicsQualityManager.SanitizeFrameRate(0));

                GraphicsQualityManager.SetTargetFrameRate(120, save: false);
                Assert.AreEqual(120, GraphicsQualityManager.TargetFrameRate);
                Assert.AreEqual(120, Application.targetFrameRate);
                Assert.AreEqual(0, QualitySettings.vSyncCount);

                Assert.AreEqual(90, GraphicsQualityManager.CycleFrameRate(save: false));
                Assert.AreEqual(90, Application.targetFrameRate);
                Assert.AreEqual(60, GraphicsQualityManager.CycleFrameRate(save: false));
                Assert.AreEqual(60, Application.targetFrameRate);
                Assert.AreEqual(0, GraphicsQualityManager.CycleFrameRate(save: false));
                Assert.AreEqual(-1, Application.targetFrameRate);
                Assert.AreEqual(120, GraphicsQualityManager.CycleFrameRate(save: false));
                Assert.AreEqual(120, Application.targetFrameRate);
            }
            finally
            {
                GraphicsQualityManager.SetTargetFrameRate(prevFps, save: false);
            }
        }

        [Test]
        public void GraphicsSettings_AlwaysIncludesRuntimeShaders_ForWebGLBuildSafety()
        {
            var gsAsset = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var so = new UnityEditor.SerializedObject(gsAsset);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            var included = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) included.Add(sh.name);
            }
            Assert.IsTrue(included.Contains("TownPrototype/ChibiToon"), "ChibiToon must be in AlwaysIncludedShaders so WebGL never strips it");
            Assert.IsTrue(included.Contains("Universal Render Pipeline/Unlit"), "URP Unlit must be in AlwaysIncludedShaders so QuestWaypointView never fails on WebGL");
            Assert.IsTrue(included.Contains("Universal Render Pipeline/Lit"), "URP Lit must be in AlwaysIncludedShaders for runtime fallback");
        }

        [Test]
        public void AiDialogue_WithoutMetPlayerEffect_StillAdvancesMeetTownProgressAndWaypoint()
        {
            NpcVisibilityChecker.OverrideEvaluator = _ => (true, "visible");
            var cfg = MakeEnabledConfig();
            // Simulate AI returning a pure greeting line with NO effects and NO markSeen (the exact real-world bug!)
            var provider = new OpenAiCompatibleContentProvider(cfg, (sys, user, ct) =>
            {
                string json = "{\"topic\":\"update\",\"lines\":[\"早啊！我正把门口扫干净。\"],\"choices\":[]}";
                return Task.FromResult(new AiTransportResult { ok = true, content = json, promptTokens = 60, completionTokens = 20 });
            });
            var s = NewSession(provider);

            Assert.AreEqual(0, QuestLogFormatter.CountMetVillagers(s.World));
            Assert.AreEqual("rowan", QuestWaypointResolver.PickActiveTarget(s.World, null).targetId);

            // Greet Rowan via AI -> MUST immediately count 1/3 and advance waypoint to Otto!
            Talk(s, "rowan");
            Assert.IsTrue(s.World.GetNpc("rowan").HasMemory("met_player"));
            Assert.AreEqual(1, QuestLogFormatter.CountMetVillagers(s.World));
            Assert.AreNotEqual("rowan", QuestWaypointResolver.PickActiveTarget(s.World, null).targetId);

            // Greet Otto -> 2/3
            Talk(s, "otto");
            Assert.AreEqual(2, QuestLogFormatter.CountMetVillagers(s.World));

            // Greet Mabel -> 3/3 and completes main_met_town!
            Talk(s, "mabel");
            Assert.AreEqual(3, QuestLogFormatter.CountMetVillagers(s.World));
            Assert.IsTrue(TownEconomy.TryAdvanceMeetTown(s.World, out _), "Greeting 3 villagers via AI must allow completing main_met_town");
            Assert.IsTrue(s.World.HasFlag("main_met_town"));
        }

        [Test]
        public void AudioAndTouchPreferences_ToggleCleanly()
        {
            bool prevSfx = TownAudioManager.SfxEnabled;
            var prevTouch = TouchControlsView.TouchMode;
            try
            {
                TownAudioManager.SetSfxEnabled(true, save: false);
                Assert.IsTrue(TownAudioManager.SfxEnabled);
                Assert.IsFalse(TownAudioManager.ToggleSfx(save: false));
                Assert.IsTrue(TownAudioManager.ToggleSfx(save: false));

                TouchControlsView.SetTouchMode(TouchModePreference.Auto, save: false);
                Assert.AreEqual(TouchModePreference.ForceOn, TouchControlsView.CycleTouchMode(save: false));
                Assert.IsTrue(TouchControlsView.IsTouchDevice());
                Assert.AreEqual(TouchModePreference.ForceOff, TouchControlsView.CycleTouchMode(save: false));
                Assert.IsFalse(TouchControlsView.IsTouchDevice());
                Assert.AreEqual(TouchModePreference.Auto, TouchControlsView.CycleTouchMode(save: false));
            }
            finally
            {
                TownAudioManager.SetSfxEnabled(prevSfx, save: false);
                TouchControlsView.SetTouchMode(prevTouch, save: false);
            }
        }

        [Test]
        public void InteriorsAndTimberGathering_PromptsAndGatherStateWorkCleanly()
        {
            var go = new GameObject("TestDoor");
            var gGo = new GameObject("TestTimberNode");
            try
            {
                var door = go.AddComponent<Interactable>();
                door.kind = InteractionKind.EnterInterior;
                door.targetId = "player_cottage";
                GameLocalization.SetLanguage(GameLanguage.Chinese, save: false);
                StringAssert.Contains("进入主角小屋", door.GetPrompt());
                door.kind = InteractionKind.ExitInterior;
                StringAssert.Contains("走出房间", door.GetPrompt());
                door.kind = InteractionKind.ShopCounter;
                door.targetId = "otto";
                StringAssert.Contains("柜台", door.GetPrompt());

                var s = NewSession();
                var node = gGo.AddComponent<GatherNode>();
                node.nodeId = "gather_west_timber_1";
                node.itemId = "timber";
                node.yieldCount = 2;
                Assert.IsTrue(node.CanGather(s.World));
                Assert.IsTrue(node.Gather(s.World, out _));
                Assert.AreEqual(2, s.World.GetItemCount("timber"));
                Assert.IsFalse(node.CanGather(s.World), "Already gathered stump must report CanGather=false so waypoint skips it");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(gGo);
            }
        }
    }
}
