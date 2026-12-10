using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Modal settings dialog for configuring the optional OpenAI-compatible AI content provider, daily budget, and opening AI Call Logs.</summary>
    public class AiSettingsView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, descText, enableBtnLabel, urlCaption, modelCaption, keyCaption, limitCaption, statusText;
        Text reasoningLabel, logsLabel, testLabel, saveLabel, closeLabel;
        Button reasoningButton, logsButton;
        Image enableBtnBg;
        InputField urlField, modelField, keyField, limitField;
        bool draftEnabled, draftMediumReasoning, testing;
        int draftTimeoutSeconds, draftVersion;
        float draftMaxVisibleDistance;

        Action<AiContentConfig> onSaved;
        Action onOpenLogs;
        Action onClosed;

        public static AiSettingsView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_AiSettings", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<AiSettingsView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, new Color(0.08f, 0.06f, 0.05f, 0.72f), raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 780f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 30, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(676f, 40f));

            descText = RuntimeUiFactory.Label(card.transform, "Desc", "", 18, RuntimeUiFactory.WoodBrown, TextAnchor.UpperLeft);
            RuntimeUiFactory.Place(descText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(676f, 56f));

            var form = RuntimeUiFactory.Node("Form", card.transform);
            RuntimeUiFactory.Place(form, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(676f, 514f));
            var vlg = form.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            (_, enableBtnLabel, enableBtnBg) = RuntimeUiFactory.MakeButton(form.transform, "BtnToggleEnable", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 20, () =>
            {
                draftEnabled = !draftEnabled;
                RefreshToggleAppearance();
            });

            urlCaption = FieldCaption(form.transform, "UrlCap");
            urlField = RuntimeUiFactory.MakeInputField(form.transform, "UrlInput", "https://api.openai.com/v1  or  http://localhost:11434/v1", 42f);

            modelCaption = FieldCaption(form.transform, "ModelCap");
            modelField = RuntimeUiFactory.MakeInputField(form.transform, "ModelInput", "gpt-6-luna / deepseek-chat / qwen2.5", 42f);
            (reasoningButton, reasoningLabel, _) = RuntimeUiFactory.MakeButton(form.transform, "BtnReasoningEffort", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 38f, 18, () =>
            {
                draftMediumReasoning = !draftMediumReasoning;
                RefreshReasoning();
            });
            modelField.onValueChanged.AddListener(_ => RefreshReasoning());

            keyCaption = FieldCaption(form.transform, "KeyCap");
            keyField = RuntimeUiFactory.MakeInputField(form.transform, "KeyInput", "sk-... (optional for local Ollama)", 42f, InputField.ContentType.Password);
            if (AiContentConfig.UsesWebRelay)
            {
                urlField.readOnly = modelField.readOnly = true;
                keyCaption.gameObject.SetActive(false);
                keyField.gameObject.SetActive(false);
            }

            limitCaption = FieldCaption(form.transform, "LimitCap");
            limitField = RuntimeUiFactory.MakeInputField(form.transform, "LimitInput", "20", 42f, InputField.ContentType.IntegerNumber);

            (logsButton, logsLabel, _) = RuntimeUiFactory.MakeButton(form.transform, "BtnOpenLogs", "", RuntimeUiFactory.WoodBrown, RuntimeUiFactory.Cream, 44f, 20, () =>
            {
                if (panel != null) panel.SetActive(false);
                onOpenLogs?.Invoke();
            });

            statusText = RuntimeUiFactory.Label(card.transform, "Status", "", 18, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
            RuntimeUiFactory.Place(statusText.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(676f, 34f));

            var btnRow = RuntimeUiFactory.Node("BtnRow", card.transform);
            RuntimeUiFactory.Place(btnRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(676f, 50f));
            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (_, testLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnTest", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 48f, 20, OnTestClicked);
            (_, saveLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnSave", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 48f, 20, OnSaveClicked);
            (_, closeLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 48f, 20, Hide);

            panel.SetActive(false);
        }

        static Text FieldCaption(Transform parent, string name)
        {
            var t = RuntimeUiFactory.Label(parent, name, "", 19, RuntimeUiFactory.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 25f;
            return t;
        }

        public void Bind(Action<AiContentConfig> savedCallback, Action openLogsCallback = null, Action closedCallback = null)
        {
            onSaved = savedCallback;
            onOpenLogs = openLogsCallback;
            onClosed = closedCallback;
            if (logsButton != null) logsButton.gameObject.SetActive(onOpenLogs != null);
        }

        public void Show(AiContentConfig current)
        {
            var cfg = current ?? AiContentConfig.Load();
            draftVersion++;
            draftEnabled = cfg.enabled;
            draftMediumReasoning = cfg.reasoningEffort == "medium";
            draftTimeoutSeconds = cfg.timeoutSeconds;
            draftMaxVisibleDistance = cfg.maxVisibleDistance;
            urlField.text = AiContentConfig.UsesWebRelay ? AiContentConfig.WebRelayBasePath : cfg.baseUrl ?? AiContentConfig.DefaultBaseUrl;
            modelField.text = AiContentConfig.UsesWebRelay ? AiContentConfig.DefaultModel : cfg.model ?? AiContentConfig.DefaultModel;
            keyField.text = AiContentConfig.UsesWebRelay ? string.Empty : cfg.apiKey ?? string.Empty;
            limitField.text = Mathf.Max(0, cfg.dailyRequestLimit).ToString();
            statusText.text = string.Empty;
            panel.SetActive(true);
            transform.SetAsLastSibling();
            if (logsButton != null) logsButton.gameObject.SetActive(onOpenLogs != null);
            Refresh();
        }

        public void Hide()
        {
            draftVersion++;
            if (panel != null) panel.SetActive(false);
            onClosed?.Invoke();
        }

        void Refresh()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            titleText.text = GameLocalization.T("AI Story & Side-Quest Engine", "AI 剧情与支线生成引擎设置");
            descText.text = GameLocalization.T(
                "AI is only called when an NPC is visible on camera and needs new dialogue. All outputs are validated against world state; offline local rules act as automatic fallback.",
                "仅当玩家看得见 NPC 且主动交谈需要新内容时才调用 AI。所有输出均受游戏规则校验，超额、不可见或离线时自动使用本地模板。");
            urlCaption.text = AiContentConfig.UsesWebRelay
                ? GameLocalization.T("Site AI endpoint (server-managed)", "网站 AI 接口（由服务器配置）")
                : GameLocalization.T("API Base URL", "API 接口地址（Base URL）");
            modelCaption.text = GameLocalization.T("Model Name", "模型名称（Model）");
            keyCaption.text = GameLocalization.T("API Key (stored locally, never saved in repo)", "API Key（仅存本机，不进项目仓库）");
            limitCaption.text = GameLocalization.T("Daily API Request Limit (per game day)", "每日 API 请求上限（按游戏日计费与存档）");
            logsLabel.text = GameLocalization.T("Open AI Call Logs & Quota Usage", "查看「AI 调用记录」与用量统计");
            testLabel.text = GameLocalization.T("Test Connection", "测试连接");
            saveLabel.text = GameLocalization.T("Save & Apply", "保存并生效");
            closeLabel.text = GameLocalization.T("Close", "关闭");
            RefreshToggleAppearance();
            RefreshReasoning();
        }

        void RefreshReasoning()
        {
            reasoningButton.gameObject.SetActive(AiContentConfig.SupportsReasoningEffort(modelField.text));
            reasoningLabel.text = draftMediumReasoning
                ? GameLocalization.T("Reasoning Effort: Medium (Click for Low)", "推理强度：中（点击切换为低）")
                : GameLocalization.T("Reasoning Effort: Low (Click for Medium)", "推理强度：低（点击切换为中）");
        }

        void RefreshToggleAppearance()
        {
            enableBtnLabel.text = draftEnabled
                ? GameLocalization.T("Live AI Generation: ENABLED (Click to disable)", "实时 AI 生成：已启用（点击关闭）")
                : GameLocalization.T("Live AI Generation: OFF — Using Offline Rules (Click to enable)", "实时 AI 生成：未启用（当前使用离线规则，点击开启）");
            enableBtnBg.color = draftEnabled ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.ParchmentDark;
            enableBtnLabel.color = draftEnabled ? RuntimeUiFactory.Cream : RuntimeUiFactory.Ink;
        }

        AiContentConfig CollectDraft()
        {
            int limit = AiContentConfig.DefaultDailyRequestLimit;
            if (int.TryParse(limitField.text.Trim(), out int parsed)) limit = Mathf.Clamp(parsed, 0, 9999);
            return new AiContentConfig
            {
                enabled = draftEnabled,
                baseUrl = urlField.text.Trim(),
                model = modelField.text.Trim(),
                reasoningEffort = draftMediumReasoning ? "medium" : "low",
                apiKey = keyField.text.Trim(),
                timeoutSeconds = draftTimeoutSeconds > 0 && draftTimeoutSeconds != 18 ? draftTimeoutSeconds : AiContentConfig.DefaultTimeoutSeconds,
                dailyRequestLimit = limit,
                maxVisibleDistance = draftMaxVisibleDistance > 0f ? draftMaxVisibleDistance : AiContentConfig.DefaultMaxVisibleDistance,
            };
        }

        async void OnTestClicked()
        {
            if (testing) return;
            testing = true;
            int version = draftVersion;
            var draft = CollectDraft();
            statusText.color = RuntimeUiFactory.WoodBrown;
            statusText.text = GameLocalization.T("Testing connection...", "正在测试连接...");
            try
            {
                var provider = new OpenAiCompatibleContentProvider(draft);
                var (ok, msg) = await provider.TestConnectionAsync();
                if (this == null || draftVersion != version) return;
                statusText.color = ok ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.BrickRed;
                statusText.text = msg;
            }
            finally { testing = false; }
        }

        void OnSaveClicked()
        {
            var draft = CollectDraft();
            if (draft.Save(out var err))
            {
                statusText.color = RuntimeUiFactory.ForestGreen;
                statusText.text = GameLocalization.T("Saved and applied!", "配置已保存并生效！");
                onSaved?.Invoke(draft);
            }
            else
            {
                statusText.color = RuntimeUiFactory.BrickRed;
                statusText.text = err;
            }
        }
    }
}
