using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Short notifications ("Saved", "Request accepted"). Prefab: Prefabs/UI/UI_Toast.</summary>
    public class ToastView : MonoBehaviour
    {
        public CanvasGroup group;
        public Text label;
        public float holdSeconds = 2.6f;
        public float fadeSeconds = 0.35f;

        readonly Queue<string> queue = new Queue<string>();
        Coroutine running;

        void Awake()
        {
            if (group != null) group.alpha = 0f;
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
