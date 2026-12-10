using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Repeatable outdoor gathering node (timber logs, wild herbs, berry bushes, iron ore veins).
    /// Resets every morning via WorldState.CanGatherToday(nodeId) so it survives Save/Load.
    /// </summary>
    public class GatherNode : MonoBehaviour
    {
        public string nodeId;
        public string itemId = "timber";
        public int yieldCount = 2;
        public GameObject readyVisual;

        public bool CanGather(WorldState w) => w != null && !string.IsNullOrEmpty(nodeId) && w.CanGatherToday(nodeId);

        public void Sync(WorldState w)
        {
            if (readyVisual != null)
                readyVisual.SetActive(CanGather(w));
        }

        public int EffectiveYield(WorldState w)
        {
            if (w != null && itemId == "wild_herb" && !string.IsNullOrEmpty(nodeId) &&
                nodeId.StartsWith("gather_west_herb") && w.HasFlag("herb_shortage_active"))
            {
                return Mathf.Max(1, yieldCount / 2);
            }
            return yieldCount;
        }

        public string GetPrompt()
        {
            var w = GameManager.Instance?.Session?.World;
            int qty = EffectiveYield(w);
            bool shortage = w != null && itemId == "wild_herb" && !string.IsNullOrEmpty(nodeId) &&
                            nodeId.StartsWith("gather_west_herb") && w.HasFlag("herb_shortage_active");
            string itemName = TownDatabase.ItemName(itemId);
            if (shortage)
                return GameLocalization.IsChinese
                    ? $"采集 {itemName}（×{qty}，药草短缺减产）"
                    : $"Gather {itemName} (x{qty}, reduced by shortage)";
            return GameLocalization.IsChinese
                ? $"采集 {itemName}（×{qty}）"
                : $"Gather {itemName} (x{qty})";
        }

        public bool Gather(WorldState w, out string message)
        {
            if (!CanGather(w))
            {
                message = GameLocalization.T("Already gathered today. It will regrow tomorrow!", "今天已经采集过了，明天清晨会刷新！");
                return false;
            }
            int qty = EffectiveYield(w);
            w.MarkGatheredToday(nodeId);
            w.AddItem(itemId, qty);
            w.Log($"Gathered {itemId} x{qty} at {nodeId}.");
            Sync(w);
            message = GameLocalization.IsChinese
                ? $"采集获得：{TownDatabase.ItemName(itemId)} ×{qty}"
                : $"Gathered {TownDatabase.ItemName(itemId)} x{qty}";
            return true;
        }
    }
}
