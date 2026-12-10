using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Settings -> "AI 调用记录" (AI Call Logs) page.
    /// Shows:
    ///  1. Usage overview: today's API requests, daily limit, remaining quota, cumulative total, and input/output tokens ("未提供" if omitted)
    ///  2. Separate local handling statistics: cache hits, template fallbacks, skipped (invisible), skipped (budget exhausted)
    ///  3. Detailed call log list: time, NPC, model, purpose (Dialogue/Quest), duration (ms), tokens, outcome (Success/Timeout/RequestFailed/ValidationFailed)
    /// </summary>
    public class AiCallLogView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, overviewText, localStatsText, listHeaderText, closeLabel, settingsLabel;
        RectTransform listContent;
        Action onOpenSettings;

        public static AiCallLogView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_AiCallLogs", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<AiCallLogView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, new Color(0.08f, 0.06f, 0.05f, 0.74f), raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 760f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 32, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(600f, 44f));

            // Overview card
            var ovBox = RuntimeUiFactory.Node("OverviewBox", card.transform);
            RuntimeUiFactory.Place(ovBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(984f, 114f));
            RuntimeUiFactory.Panel(ovBox, RuntimeUiFactory.ParchmentDark, raycast: false, shadow: false);
            overviewText = RuntimeUiFactory.Label(ovBox.transform, "OverviewText", "", 19, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
            overviewText.lineSpacing = 1.25f;
            RuntimeUiFactory.Stretch(overviewText.gameObject, new Vector2(18f, 8f), new Vector2(-18f, -8f));

            // Local handling stats card (separate from API quota)
            var locBox = RuntimeUiFactory.Node("LocalStatsBox", card.transform);
            RuntimeUiFactory.Place(locBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f), new Vector2(984f, 76f));
            RuntimeUiFactory.Panel(locBox, new Color(0.91f, 0.93f, 0.87f, 1f), raycast: false, shadow: false);
            localStatsText = RuntimeUiFactory.Label(locBox.transform, "LocalStatsText", "", 18, new Color(0.18f, 0.34f, 0.21f, 1f), TextAnchor.MiddleLeft);
            localStatsText.lineSpacing = 1.2f;
            RuntimeUiFactory.Stretch(localStatsText.gameObject, new Vector2(18f, 6f), new Vector2(-18f, -6f));

            listHeaderText = RuntimeUiFactory.Label(card.transform, "ListHeader", "", 18, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(listHeaderText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -284f), new Vector2(984f, 28f));

            (_, listContent) = RuntimeUiFactory.MakeScrollArea(card.transform, "LogScroll", new Vector2(28f, 82f), new Vector2(-28f, -316f));

            var (setBtn, sLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnSettings", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 46f, 20, () =>
            {
                Hide();
                onOpenSettings?.Invoke();
            });
            RuntimeUiFactory.Place(setBtn.gameObject, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 20f), new Vector2(240f, 46f));
            settingsLabel = sLbl;

            var (closeBtn, cLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 46f, 20, Hide);
            RuntimeUiFactory.Place(closeBtn.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 20f), new Vector2(180f, 46f));
            closeLabel = cLbl;

            panel.SetActive(false);
        }

        void OnEnable() => GameLocalization.Changed += Refresh;
        void OnDisable() => GameLocalization.Changed -= Refresh;

        public void Bind(Action openSettingsCallback) => onOpenSettings = openSettingsCallback;

        public void Show()
        {
            if (panel != null) panel.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
        }

        public void Refresh()
        {
            if (panel == null || !panel.activeSelf) return;
            var gm = GameManager.Instance;
            var w = gm?.Session?.World;
            var cfg = gm?.AiConfig ?? AiContentConfig.Load();
            if (w != null) WorldDao.EnsureInitialized(w);
            var u = w?.aiUsage ?? new AiUsageState();
            int day = w != null ? w.day : 1;
            u.EnsureDay(day);

            GameLocalization.ApplyFontToHierarchy(transform);
            titleText.text = GameLocalization.T("AI Call Logs & Budget", "AI 调用记录与额度监控");
            settingsLabel.text = GameLocalization.T("AI Settings & Budget", "AI 接口与上限设置");
            closeLabel.text = GameLocalization.T("Close (Esc)", "关闭 (Esc)");

            int limit = Mathf.Max(0, cfg.dailyRequestLimit);
            int remaining = Mathf.Max(0, limit - u.todayRequests);
            string todayIn = u.todayTokensProvided ? u.todayPromptTokens.ToString() : GameLocalization.T("Not provided", "未提供");
            string todayOut = u.todayTokensProvided ? u.todayCompletionTokens.ToString() : GameLocalization.T("Not provided", "未提供");
            string totalIn = u.totalTokensProvided ? u.totalPromptTokens.ToString() : GameLocalization.T("Not provided", "未提供");
            string totalOut = u.totalTokensProvided ? u.totalCompletionTokens.ToString() : GameLocalization.T("Not provided", "未提供");

            overviewText.text = GameLocalization.IsChinese
                ? $"<b>【用量概览 · 第 {day} 天】</b>  今日 API 请求：<b>{u.todayRequests}</b>  |  每日上限：<b>{limit}</b>  |  剩余额度：<b>{remaining}</b>  |  累计请求：<b>{u.totalRequests}</b>\n" +
                  $"今日 Token：输入 <b>{todayIn}</b> / 输出 <b>{todayOut}</b>    ·    累计 Token：输入 <b>{totalIn}</b> / 输出 <b>{totalOut}</b>"
                : $"<b>[Usage Overview · Day {day}]</b>  Today's API Requests: <b>{u.todayRequests}</b>  |  Daily Limit: <b>{limit}</b>  |  Remaining: <b>{remaining}</b>  |  Total Requests: <b>{u.totalRequests}</b>\n" +
                  $"Today Tokens: In <b>{todayIn}</b> / Out <b>{todayOut}</b>    ·    Total Tokens: In <b>{totalIn}</b> / Out <b>{totalOut}</b>";

            localStatsText.text = GameLocalization.IsChinese
                ? $"<b>【本地处理统计（不计入 API 用量）】</b>\n" +
                  $"缓存命中：<b>{u.cacheHits}</b>    ·    模板回退：<b>{u.templateFallbacks}</b>    ·    因 NPC 不可见跳过：<b>{u.skippedInvisible}</b>    ·    因预算用完跳过：<b>{u.skippedBudget}</b>"
                : $"<b>[Local Handling Stats (Not counted as API usage)]</b>\n" +
                  $"Cache Hits: <b>{u.cacheHits}</b>    ·    Template Fallbacks: <b>{u.templateFallbacks}</b>    ·    Skipped (Invisible): <b>{u.skippedInvisible}</b>    ·    Skipped (Budget): <b>{u.skippedBudget}</b>";

            listHeaderText.text = GameLocalization.T(
                "CALL DETAILS (Time · NPC · Model · Purpose · Duration · Tokens · Result)",
                "调用明细（时间 · NPC · 模型 · 用途 · 耗时 · Token · 结果）");

            for (int i = listContent.childCount - 1; i >= 0; i--)
                Destroy(listContent.GetChild(i).gameObject);

            if (u.callLogs == null || u.callLogs.Count == 0)
            {
                var empty = RuntimeUiFactory.Label(listContent, "Empty",
                    GameLocalization.T(
                        "No API requests have been sent yet. Only active conversations with a visible, unobstructed NPC trigger AI calls.",
                        "尚未发出任何实际 API 请求。仅当玩家主动与视野内且无遮挡的 NPC 交谈、且开启 AI 且有剩余额度时才会发起请求。"),
                    19, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
                return;
            }

            for (int i = u.callLogs.Count - 1; i >= 0; i--)
            {
                var e = u.callLogs[i];
                var row = RuntimeUiFactory.Node("LogRow_" + i, listContent);
                RuntimeUiFactory.Panel(row, i % 2 == 0 ? RuntimeUiFactory.ParchmentDark : new Color(0.94f, 0.90f, 0.82f, 1f), raycast: false, shadow: false);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 56f;
                le.minHeight = 56f;

                string npcName = TownDatabase.NpcName(e.npcId);
                string purpose = e.purpose == AiCallPurpose.Quest
                    ? GameLocalization.T("Quest", "委托")
                    : GameLocalization.T("Dialogue", "对话");
                string retryTag = e.isRetry ? GameLocalization.T(" [Retry]", " [重试]") : string.Empty;
                string tokStr = (e.promptTokens >= 0 || e.completionTokens >= 0)
                    ? $"{Mathf.Max(0, e.promptTokens)}/{Mathf.Max(0, e.completionTokens)}"
                    : GameLocalization.T("Not provided", "未提供");
                string outcomeStr = FormatOutcome(e.outcome);
                string timeStr = GameLocalization.IsChinese
                    ? $"第{e.day}天 {GameClock.FormatTime(e.minute)} ({e.realTime})"
                    : $"D{e.day} {GameClock.FormatTime(e.minute)} ({e.realTime})";

                string line = GameLocalization.IsChinese
                    ? $"<b>{timeStr}</b>  ·  {npcName}  ·  {e.model}  ·  {purpose}{retryTag}  ·  {e.durationMs}ms  ·  Token:{tokStr}  ·  {outcomeStr}"
                    : $"<b>{timeStr}</b>  ·  {npcName}  ·  {e.model}  ·  {purpose}{retryTag}  ·  {e.durationMs}ms  ·  Tok:{tokStr}  ·  {outcomeStr}";
                if (!string.IsNullOrEmpty(e.detail) && e.outcome != AiCallOutcome.Success)
                    line += $"\n<size=15><color=#7A4B32>{e.detail}</color></size>";

                var lbl = RuntimeUiFactory.Label(row.transform, "Text", line, 17, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                RuntimeUiFactory.Stretch(lbl.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            }
        }

        static string FormatOutcome(AiCallOutcome outcome)
        {
            switch (outcome)
            {
                case AiCallOutcome.Success:
                    return $"<color=#236B36><b>{GameLocalization.T("Success", "成功")}</b></color>";
                case AiCallOutcome.Timeout:
                    return $"<color=#B86B14><b>{GameLocalization.T("Timeout", "超时")}</b></color>";
                case AiCallOutcome.RequestFailed:
                    return $"<color=#A62D22><b>{GameLocalization.T("Request Failed", "请求失败")}</b></color>";
                case AiCallOutcome.ValidationFailed:
                    return $"<color=#8C2D66><b>{GameLocalization.T("Validation Failed", "内容校验失败")}</b></color>";
                default:
                    return outcome.ToString();
            }
        }
    }
}
