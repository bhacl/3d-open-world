using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    public enum InteractionKind { Talk, Pickup, Sleep, NoticeBoard, Inspect, Craft, FarmPlot, Gather, Mount, BridgeRepair, EnterInterior, ExitInterior, ShopCounter }

    /// <summary>Anything the player can press E on. The nearest available one in front of the player is chosen.</summary>
    public class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        public InteractionKind kind = InteractionKind.Talk;
        [Tooltip("Talk: npc id. Pickup: pickup id. Inspect: discovery flag to set.")]
        public string targetId;
        [Tooltip("Prompt shown after [E]. Leave empty for a default.")]
        public string promptText;
        [Tooltip("Title of the message window for Inspect / NoticeBoard.")]
        public string title;
        [TextArea(2, 6)] public string inspectText;
        [Tooltip("Optional condition (see Conditions) that must hold for the prompt to appear.")]
        public string availableWhen;
        public float radius = 2.2f;
        public Transform focusPoint;

        NpcAgent agent;
        FarmPlot farmPlot;
        GatherNode gatherNode;

        public Vector3 Position => focusPoint != null ? focusPoint.position : transform.position;
        public NpcAgent Agent => agent != null ? agent : (agent = GetComponent<NpcAgent>());
        public FarmPlot FarmPlot => farmPlot != null ? farmPlot : (farmPlot = GetComponent<FarmPlot>());
        public GatherNode GatherNode => gatherNode != null ? gatherNode : (gatherNode = GetComponent<GatherNode>());

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsAvailable(WorldState w)
        {
            if (!isActiveAndEnabled || w == null) return false;
            if (kind == InteractionKind.Talk && (Agent == null || !Agent.CanTalk)) return false;
            if (kind == InteractionKind.Pickup)
            {
                var p = TownDatabase.GetPickup(targetId);
                if (p == null || w.HasFlag(p.takenFlag) || !Conditions.Evaluate(p.availableWhen, w)) return false;
            }
            if (kind == InteractionKind.Gather)
            {
                if (GatherNode == null || !GatherNode.CanGather(w)) return false;
            }
            if (kind == InteractionKind.BridgeRepair)
            {
                if (w.HasFlag("east_bridge_repaired")) return false;
            }
            return Conditions.Evaluate(availableWhen, w);
        }

        public string GetPrompt()
        {
            var w = GameManager.Instance?.Session?.World;
            switch (kind)
            {
                case InteractionKind.Talk:
                {
                    var def = TownDatabase.GetNpc(targetId);
                    if (def == null) return GameLocalization.T("Talk", "交谈");
                    string name = TownDatabase.NpcName(def.id);
                    string role = GameManager.RoleOf(def.id);
                    return GameLocalization.IsChinese
                        ? $"与{name}交谈  <size=22>（{role}）</size>"
                        : $"Talk to {name}  <size=22>({role})</size>";
                }
                case InteractionKind.Pickup:
                {
                    var p = TownDatabase.GetPickup(targetId);
                    return p != null ? GameLocalization.PickupPrompt(p.id, p.promptText) : GameLocalization.T("Pick up", "拾取");
                }
                case InteractionKind.Sleep: return GameLocalization.T("Sleep until morning", "回屋睡到明早");
                case InteractionKind.NoticeBoard: return GameLocalization.T("Read the notice board", "查看镇上公告栏");
                case InteractionKind.Craft: return GameLocalization.T("Use Workbench (Craft)", "使用工作台（制作物品）");
                case InteractionKind.FarmPlot:
                    return FarmPlot != null ? FarmPlot.GetDynamicPrompt(w) : GameLocalization.T("Tend garden plot", "照料菜地");
                case InteractionKind.Gather:
                    return GatherNode != null ? GatherNode.GetPrompt() : GameLocalization.T("Gather", "采集");
                case InteractionKind.Mount:
                    return GameLocalization.T("Ride Pony (or press M)", "骑上小马（或按 M 键）");
                case InteractionKind.BridgeRepair:
                    return w != null && w.HasItem("bridge_kit")
                        ? GameLocalization.T("Repair the East Bridge! (Use Bridge Repair Kit)", "修复东桥！（使用桥梁修缮组件）")
                        : GameLocalization.T("Inspect broken East Bridge (needs Bridge Repair Kit)", "查看断掉的东桥（需要桥梁修缮组件）");
                case InteractionKind.EnterInterior:
                    return InteriorEnterPrompt(targetId);
                case InteractionKind.ExitInterior:
                    return GameLocalization.T("Step outside (Return to Town)", "走出房间（返回暖阳小镇）");
                case InteractionKind.ShopCounter:
                    return targetId == "hugo"
                        ? GameLocalization.T("Order warm food & drinks (Inn Counter)", "在旅店柜台点餐 / 购买食物")
                        : GameLocalization.T("Browse Otto's Store Counter", "在杂货铺柜台选购商品");
                default:
                    if (!string.IsNullOrEmpty(promptText)) return GameLocalization.IsChinese ? LocalizeInspectPrompt(promptText) : promptText;
                    return GameLocalization.T("Look", "查看");
            }
        }

        static string InteriorEnterPrompt(string interiorId)
        {
            switch (interiorId)
            {
                case "player_cottage": return GameLocalization.T("Enter Your Cottage (Bed & Workbench inside)", "进入主角小屋（屋内可睡觉/制作）");
                case "otto_shop": return GameLocalization.T("Enter Otto's General Store", "进入奥托杂货铺");
                case "cozy_inn": return GameLocalization.T("Enter Antler & Hearth Inn", "进入暖阳旅店");
                default: return GameLocalization.T("Enter Room", "进入房间");
            }
        }

        static string LocalizeInspectPrompt(string en)
        {
            if (en.Contains("broken bridge")) return "查看断掉的东桥";
            return en;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(Position, radius);
        }
    }
}
