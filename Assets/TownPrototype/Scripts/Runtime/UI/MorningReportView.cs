using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// "Yesterday in town": shown each morning after you sleep. One line per resident about what they did and what
    /// changed (from the residents' diaries, see QuestLogFormatter.BuildYesterdayLines). Y shows it again.
    /// Enter, Space or Esc closes it; it also fades out on its own.
    /// Prefab: Prefabs/UI/UI_MorningReport.
    /// </summary>
    public class MorningReportView : MonoBehaviour
    {
        public CanvasGroup group;
        public Text titleText;
        public Text bodyText;
        public Text hintText;
        public float autoHideSeconds = 16f;
        public float fadeSeconds = 0.4f;

        [Tooltip("The window grows to fit long lists (the town book, \"While you were away\") up to this many extra pixels.")]
        public float maxExtraHeight = 560f;

        public bool IsOpen { get; private set; }
        float shownAt;
        Coroutine fading;
        RectTransform rootRect, bodyRect;
        float baseRootHeight, baseBodyHeight;
        int baseFontSize;
        bool stayOpen;

        void Awake()
        {
            if (group != null) group.alpha = 0f;
            rootRect = transform as RectTransform;
            if (rootRect != null) baseRootHeight = rootRect.sizeDelta.y;
            if (bodyText != null)
            {
                bodyRect = bodyText.rectTransform;
                baseBodyHeight = bodyRect.sizeDelta.y;
                baseFontSize = bodyText.fontSize;
            }
            RefreshLabels();
        }

        void OnEnable() => GameLocalization.Changed += RefreshLabels;
        void OnDisable() => GameLocalization.Changed -= RefreshLabels;

        public void RefreshLabels()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            if (hintText != null)
                hintText.text = GameLocalization.T("Enter / Space: close   ·   Y: show again", "Enter / Space：关闭   ·   Y：再次查看");
        }

        /// <summary>Smaller type for long lists, and a taller window so nothing is cut off.</summary>
        void FitToText(int lineCount)
        {
            if (bodyText == null || bodyRect == null || rootRect == null || baseFontSize <= 0) return;
            bodyText.fontSize = lineCount > 8 ? Mathf.Max(16, baseFontSize - 5) : baseFontSize;
            float extra = Mathf.Clamp(bodyText.preferredHeight - baseBodyHeight + 8f, 0f, maxExtraHeight);
            bodyRect.sizeDelta = new Vector2(bodyRect.sizeDelta.x, baseBodyHeight + extra);
            rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, baseRootHeight + extra);
        }

        /// <summary>Shows a list. With stayOpen it waits for Enter / Space / Esc instead of fading out on its own.</summary>
        public void Show(string title, IList<string> lines, bool stayOpen = false)
        {
            this.stayOpen = stayOpen;
            if (titleText != null) titleText.text = title;
            if (bodyText != null)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < lines.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append("• ").Append(lines[i]);
                }
                bodyText.text = sb.ToString();
                FitToText(lines.Count);
            }
            IsOpen = true;
            shownAt = Time.unscaledTime;
            StartFade(1f);
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            StartFade(0f);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (InputReader.DismissPressed() || (!stayOpen && Time.unscaledTime - shownAt > autoHideSeconds)) Hide();
        }

        void StartFade(float to)
        {
            if (group == null) return;
            if (fading != null) StopCoroutine(fading);
            if (!isActiveAndEnabled) { group.alpha = to; return; }
            fading = StartCoroutine(Fade(to));
        }

        IEnumerator Fade(float to)
        {
            float from = group.alpha;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            group.alpha = to;
            fading = null;
        }
    }
}
