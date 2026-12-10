using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Modal settings dialog for configuring the optional OpenAI-compatible AI content provider.</summary>
    public class AiSettingsView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, descText, enableBtnLabel, urlCaption, modelCaption, keyCaption, statusText;
        Text reasoningLabel, testLabel, saveLabel, closeLabel;
        Button reasoningButton;
        Image enableBtnBg;
        InputField urlField, modelField, keyField;
        bool draftEnabled, draftMediumReasoning;

        Action<AiContentConfig> onSaved;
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
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 694f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 32, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(656f, 44f));

            descText = RuntimeUiFactory.Label(card.transform, "Desc", "", 19, RuntimeUiFactory.WoodBrown, TextAnchor.UpperLeft);
            RuntimeUiFactory.Place(descText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(656f, 60f));

            var form = RuntimeUiFactory.Node("Form", card.transform);
            RuntimeUiFactory.Place(form, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(656f, 434f));
            var vlg = form.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            (_, enableBtnLabel, enableBtnBg) = RuntimeUiFactory.MakeButton(form.transform, "BtnToggleEnable", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 48f, 22, () =>
            {
                draftEnabled = !draftEnabled;
                RefreshToggleAppearance();
            });

            urlCaption = FieldCaption(form.transform, "UrlCap");
            urlField = RuntimeUiFactory.MakeInputField(form.transform, "UrlInput", "https://api.openai.com/v1  or  http://localhost:11434/v1");

            modelCaption = FieldCaption(form.transform, "ModelCap");
            modelField = RuntimeUiFactory.MakeInputField(form.transform, "ModelInput", "gpt-6-luna / deepseek-chat / qwen2.5");
            (reasoningButton, reasoningLabel, _) = RuntimeUiFactory.MakeButton(form.transform, "BtnReasoningEffort", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 42f, 20, () =>
            {
                draftMediumReasoning = !draftMediumReasoning;
                RefreshReasoning();
            });
            modelField.onValueChanged.AddListener(_ => RefreshReasoning());

            keyCaption = FieldCaption(form.transform, "KeyCap");
            keyField = RuntimeUiFactory.MakeInputField(form.transform, "KeyInput", "sk-... (optional for local Ollama)", 46f, InputField.ContentType.Password);

            statusText = RuntimeUiFactory.Label(card.transform, "Status", "", 19, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
            RuntimeUiFactory.Place(statusText.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(656f, 36f));

            var btnRow = RuntimeUiFactory.Node("BtnRow", card.transform);
            RuntimeUiFactory.Place(btnRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(656f, 52f));
            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (_, testLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnTest", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 50f, 22, OnTestClicked);
            (_, saveLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnSave", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 50f, 22, OnSaveClicked);
            (_, closeLabel, _) = RuntimeUiFactory.MakeButton(btnRow.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 50f, 22, Hide);

            panel.SetActive(false);
        }

        static Text FieldCaption(Transform parent, string name)
        {
            var t = RuntimeUiFactory.Label(parent, name, "", 20, RuntimeUiFactory.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;
            return t;
        }

        public void Bind(Action<AiContentConfig> savedCallback, Action closedCallback = null)
        {
            onSaved = savedCallback;
            onClosed = closedCallback;
        }

        public void Show(AiContentConfig current)
        {
            var cfg = current ?? AiContentConfig.Load();
            draftEnabled = cfg.enabled;
            draftMediumReasoning = cfg.reasoningEffort == "medium";
            urlField.text = cfg.baseUrl ?? AiContentConfig.DefaultBaseUrl;
            modelField.text = cfg.model ?? AiContentConfig.DefaultModel;
            keyField.text = cfg.apiKey ?? string.Empty;
            statusText.text = string.Empty;
            panel.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
            onClosed?.Invoke();
        }

        void Refresh()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            titleText.text = GameLocalization.T("AI Story & Side-Quest Engine", "AI 剧情与支线生成引擎设置");
            descText.text = GameLocalization.T(
                "Supports OpenAI, DeepSeek, Qwen, or local Ollama (/v1/chat/completions). All outputs are validated against world state; offline local rules automatically act as fallback.",
                "兼容 OpenAI、DeepSeek、通义或本地 Ollama（/v1/chat/completions）。所有 AI 生成的对话与支线均受游戏状态校验，离线或未启用时自动使用本地规则。");
            urlCaption.text = GameLocalization.T("API Base URL", "API 接口地址（Base URL）");
            modelCaption.text = GameLocalization.T("Model Name", "模型名称（Model）");
            keyCaption.text = GameLocalization.T("API Key (stored locally, never saved in repo)", "API Key（仅存本机，不进项目仓库）");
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

        AiContentConfig CollectDraft() => new AiContentConfig
        {
            enabled = draftEnabled,
            baseUrl = urlField.text.Trim(),
            model = modelField.text.Trim(),
            reasoningEffort = draftMediumReasoning ? "medium" : "low",
            apiKey = keyField.text.Trim(),
            timeoutSeconds = 18,
        };

        async void OnTestClicked()
        {
            var draft = CollectDraft();
            statusText.color = RuntimeUiFactory.WoodBrown;
            statusText.text = GameLocalization.T("Testing connection...", "正在测试连接...");
            var provider = new OpenAiCompatibleContentProvider(draft);
            var (ok, msg) = await provider.TestConnectionAsync();
            statusText.color = ok ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.BrickRed;
            statusText.text = msg;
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
