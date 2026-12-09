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

        public bool IsOpen { get; private set; }
        float shownAt;
        Coroutine fading;

        void Awake()
        {
            if (group != null) group.alpha = 0f;
        }

        public void Show(string title, IList<string> lines)
        {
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
            if (InputReader.DismissPressed() || Time.unscaledTime - shownAt > autoHideSeconds) Hide();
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
