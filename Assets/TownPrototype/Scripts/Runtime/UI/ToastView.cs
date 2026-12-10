using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Compact top-center rounded floating notification pill (never overlaps top-left status or top-right quest card).
    /// Prefab: Prefabs/UI/UI_Toast.
    /// </summary>
    public class ToastView : MonoBehaviour
    {
        public CanvasGroup group;
        public Text label;
        public float holdSeconds = 2.6f;
        public float fadeSeconds = 0.32f;

        readonly Queue<string> queue = new Queue<string>();
        Coroutine running;

        void Awake()
        {
            ApplyCozyStyle();
            if (group != null) group.alpha = 0f;
        }

        void ApplyCozyStyle()
        {
            var rt = transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -28f);
                rt.sizeDelta = new Vector2(540f, 52f);
            }
            RuntimeUiFactory.ApplyStorybookCard(gameObject, RuntimeUiFactory.DarkGlass, new Color(1f, 0.84f, 0.42f, 0.72f), raycast: false, shadow: true);
            if (label != null)
            {
                label.color = RuntimeUiFactory.Cream;
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 21;
                RuntimeUiFactory.Stretch(label.gameObject, new Vector2(18f, 4f), new Vector2(-18f, -4f));
            }
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            queue.Enqueue(message);
            if (running == null && isActiveAndEnabled) running = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                if (label != null) label.text = queue.Dequeue();
                yield return Fade(1f);
                yield return new WaitForSecondsRealtime(holdSeconds);
                yield return Fade(0f);
            }
            running = null;
        }

        IEnumerator Fade(float to)
        {
            if (group == null) yield break;
            float from = group.alpha;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            group.alpha = to;
        }
    }
}
