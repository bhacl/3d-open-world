using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Interactive farm plot outside the player's cottage. Syncs its soil/sprout/crop visual
    /// from WorldState.farmPlots so planting, watering and harvesting survive save/load.
    /// </summary>
    public class FarmPlot : MonoBehaviour
    {
        public string plotId;
        public Renderer soilRenderer;
        public GameObject sproutVisual;
        public GameObject matureVisual;

        static readonly Color DrySoil = new Color(0.45f, 0.31f, 0.20f, 1f);
        static readonly Color WetSoil = new Color(0.26f, 0.17f, 0.11f, 1f);

        Material soilMatInstance;

        void Awake()
        {
            if (soilRenderer != null)
            {
                soilMatInstance = new Material(soilRenderer.sharedMaterial);
                soilRenderer.sharedMaterial = soilMatInstance;
            }
        }

        void OnDestroy()
        {
            if (soilMatInstance != null) Destroy(soilMatInstance);
        }

        public void Sync(WorldState w)
        {
            if (w == null || string.IsNullOrEmpty(plotId)) return;
            var state = w.GetFarmPlot(plotId);
            bool planted = state != null && !string.IsNullOrEmpty(state.seedItemId);
            bool watered = planted && state.wateredToday;
            bool ready = TownEconomy.IsPlotReadyToHarvest(w, plotId);

            if (soilMatInstance != null) soilMatInstance.color = watered ? WetSoil : DrySoil;
            if (sproutVisual != null) sproutVisual.SetActive(planted && !ready);
            if (matureVisual != null) matureVisual.SetActive(ready);
        }

        public string GetDynamicPrompt(WorldState w)
        {
            var state = w?.GetFarmPlot(plotId);
            if (state == null || string.IsNullOrEmpty(state.seedItemId))
            {
                string seed = TownEconomy.FirstOwnedSeed(w);
                if (seed != null)
                    return GameLocalization.IsChinese
                        ? $"播种 {TownDatabase.ItemName(seed)}"
                        : $"Plant {TownDatabase.ItemName(seed)}";
                return GameLocalization.T("Empty garden plot (buy seeds from Otto or Mabel)", "空菜地（可在奥托或梅布尔处购买种子）");
            }
            if (TownEconomy.IsPlotReadyToHarvest(w, plotId))
            {
                var crop = TownEconomy.GetCropBySeed(state.seedItemId);
                string cropName = crop != null ? TownDatabase.ItemName(crop.cropItemId) : "";
                return GameLocalization.IsChinese ? $"收获 {cropName}" : $"Harvest {cropName}";
            }
            if (!state.wateredToday)
                return GameLocalization.T("Water the planted crop", "给作物浇水");
            return GameLocalization.T("Growing (watered today — check tomorrow)", "生长中（今日已浇水，明日收获）");
        }

        public bool Interact(WorldState w, out string message)
        {
            var state = w.GetFarmPlot(plotId);
            bool ok;
            if (state == null || string.IsNullOrEmpty(state.seedItemId))
            {
                string seed = TownEconomy.FirstOwnedSeed(w);
                if (seed == null)
                {
                    message = GameLocalization.T("No seeds in bag. Buy Turnip or Strawberry seeds from Otto or Mabel!", "背包里没有种子，去奥托或梅布尔那里买些种子吧！");
                    return false;
                }
                ok = TownEconomy.TryPlant(w, plotId, seed, out message);
            }
            else if (TownEconomy.IsPlotReadyToHarvest(w, plotId))
            {
                ok = TownEconomy.TryHarvest(w, plotId, out message);
            }
            else
            {
                ok = TownEconomy.TryWater(w, plotId, out message);
            }
            Sync(w);
            return ok;
        }
    }
}
