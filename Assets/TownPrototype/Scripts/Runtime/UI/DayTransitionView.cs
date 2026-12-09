using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Full-screen fade with "Day 2" title used when sleeping. Prefab: Prefabs/UI/UI_DayTransition.</summary>
    public class DayTransitionView : MonoBehaviour
    {
        public CanvasGroup group;
        public Text titleText;
        public Text subtitleText;

        void Awake()
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
            }
        }

        public void SetText(string title, string subtitle)
        {
            if (titleText != null) titleText.text = title;
            if (subtitleText != null) subtitleText.text = subtitle;
        }

        public IEnumerator Fade(float to, float seconds)
        {
            if (group == null) yield break;
            group.blocksRaycasts = to > 0.01f;
            float from = group.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            group.alpha = to;
        }
    }
}
