using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Top-left date, time of day and coins. Prefab: Prefabs/UI/UI_DateDisplay.</summary>
    public class DateDisplayView : MonoBehaviour
    {
        public Text dayText;
        public Text timeText;
        public Text coinsText;

        void Awake()
        {
            if (dayText != null)
            {
                dayText.horizontalOverflow = HorizontalWrapMode.Wrap;
                dayText.resizeTextForBestFit = true;
                dayText.resizeTextMinSize = 18;
                dayText.resizeTextMaxSize = 28;
            }
        }

        public void Set(string day, string time, string coins)
        {
            if (dayText != null) dayText.text = day;
            if (timeText != null) timeText.text = time;
            if (coinsText != null) coinsText.text = coins;
        }
    }
}
