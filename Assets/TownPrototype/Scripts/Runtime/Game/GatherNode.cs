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

        public string GetPrompt()
        {
            string itemName = TownDatabase.ItemName(itemId);
            return GameLocalization.IsChinese
                ? $"采集 {itemName}（×{yieldCount}）"
                : $"Gather {itemName} (x{yieldCount})";
        }

        public bool Gather(WorldState w, out string message)
        {
            if (!CanGather(w))
            {
                message = GameLocalization.T("Already gathered today. It will regrow tomorrow!", "今天已经采集过了，明天清晨会刷新！");
                return false;
            }
            w.MarkGatheredToday(nodeId);
            w.AddItem(itemId, yieldCount);
            w.Log($"Gathered {itemId} x{yieldCount} at {nodeId}.");
            Sync(w);
            message = GameLocalization.IsChinese
                ? $"采集获得：{TownDatabase.ItemName(itemId)} ×{yieldCount}"
                : $"Gathered {TownDatabase.ItemName(itemId)} x{yieldCount}";
            return true;
        }
    }
}
