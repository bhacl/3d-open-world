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

        public void Set(string day, string time, string coins)
        {
            if (dayText != null) dayText.text = day;
            if (timeText != null) timeText.text = time;
            if (coinsText != null) coinsText.text = coins;
        }
    }
}
