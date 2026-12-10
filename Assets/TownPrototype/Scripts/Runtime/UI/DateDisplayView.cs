using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Top-left cozy status header card (Date, Time &amp; Gold Coin pill) styled cleanly to match the Q-chibi HUD.
    /// Prefab: Prefabs/UI/UI_DateDisplay.
    /// </summary>
    public class DateDisplayView : MonoBehaviour
    {
        public Text dayText;
        public Text timeText;
        public Text coinsText;

        bool styled;

        void Awake()
        {
            ApplyCozyStyle();
        }

        void ApplyCozyStyle()
        {
            if (styled) return;
            styled = true;
            var rt = transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(34f, -28f);
                rt.sizeDelta = new Vector2(380f, 92f);
            }
            RuntimeUiFactory.ApplyStorybookCard(gameObject, RuntimeUiFactory.Parchment, RuntimeUiFactory.BorderWarm, raycast: false, shadow: true);

            if (dayText != null)
            {
                var drt = dayText.rectTransform;
                drt.anchorMin = new Vector2(0f, 1f);
                drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(0.5f, 1f);
                drt.anchoredPosition = new Vector2(0f, -12f);
                drt.sizeDelta = new Vector2(-32f, 34f);
                dayText.color = RuntimeUiFactory.Ink;
                dayText.fontStyle = FontStyle.Bold;
                dayText.horizontalOverflow = HorizontalWrapMode.Wrap;
                dayText.resizeTextForBestFit = true;
                dayText.resizeTextMinSize = 16;
                dayText.resizeTextMaxSize = 24;
            }
            if (timeText != null)
            {
                var trt = timeText.rectTransform;
                trt.anchorMin = new Vector2(0f, 0f);
                trt.anchorMax = new Vector2(0f, 0f);
                trt.pivot = new Vector2(0f, 0f);
                trt.anchoredPosition = new Vector2(16f, 12f);
                trt.sizeDelta = new Vector2(210f, 30f);
                timeText.color = RuntimeUiFactory.BrickRed;
                timeText.fontStyle = FontStyle.Bold;
                timeText.alignment = TextAnchor.MiddleLeft;
                timeText.resizeTextForBestFit = true;
                timeText.resizeTextMinSize = 14;
                timeText.resizeTextMaxSize = 20;
            }
            if (coinsText != null)
            {
                // Place a warm golden pill behind the coins counter on bottom-right!
                var pill = transform.Find("CoinsPill");
                if (pill == null)
                {
                    var pGo = RuntimeUiFactory.Node("CoinsPill", transform);
                    RuntimeUiFactory.Place(pGo, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 11f), new Vector2(138f, 32f));
                    RuntimeUiFactory.Panel(pGo, new Color(1.00f, 0.90f, 0.62f, 1f), raycast: false, shadow: false);
                    coinsText.transform.SetParent(pGo.transform, false);
                    RuntimeUiFactory.Stretch(coinsText.gameObject, new Vector2(6f, 0f), new Vector2(-6f, 0f));
                }
                coinsText.color = RuntimeUiFactory.Ink;
                coinsText.fontStyle = FontStyle.Bold;
                coinsText.alignment = TextAnchor.MiddleCenter;
                coinsText.resizeTextForBestFit = true;
                coinsText.resizeTextMinSize = 14;
                coinsText.resizeTextMaxSize = 19;
            }
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void Set(string day, string time, string coins)
        {
            ApplyCozyStyle();
            if (dayText != null && dayText.text != day) dayText.text = day;
            if (timeText != null && timeText.text != time) timeText.text = time;
            if (coinsText != null && coinsText.text != coins) coinsText.text = coins;
        }
    }
}
