namespace TownPrototype
{
    /// <summary>How each schedule activity looks: animation mode and the prop held in the right hand.</summary>
    public static class ActivityCatalog
    {
        public const string HomeInside = "home_inside";

        public static AnimMode ModeFor(string activity)
        {
            switch (activity)
            {
                case "practice_repair":
                case "fit_handle": return AnimMode.Hammer;
                case "work_bench":
                case "garden_work":
                case "tend_roses":
                case "post_news": return AnimMode.Work;
                case "sweep": return AnimMode.Sweep;
                case "water": return AnimMode.Water;
                case "study": return AnimMode.Read;
                case "chat":
                case "collect_slats":
                case "deliver_hoe": return AnimMode.Talk;
                case "idle_worried": return AnimMode.Worried;
                case "show_hoe": return AnimMode.Proud;
                case "lunch": return AnimMode.Eat;
                case "garden_work_hoe": return AnimMode.Hoe;
                default: return AnimMode.Idle;
            }
        }

        /// <summary>Name of the child under the NPC's HeldProps object to show, or null.</summary>
        public static string HeldPropFor(string activity)
        {
            switch (activity)
            {
                case "practice_repair":
                case "fit_handle":
                case "work_bench": return "hammer";
                case "sweep": return "broom";
                case "show_hoe":
                case "deliver_hoe":
                case "garden_work_hoe": return "hoe";
                case "water": return "watering_can";
                case "study": return "book";
                case "garden_work":
                case "tend_roses": return "trowel";
                case "post_news": return "paper";
                default: return null;
            }
        }

        /// <summary>Props that stay in hand while walking to the activity.</summary>
        public static bool CarryWhileWalking(string activity) =>
            activity == "show_hoe" || activity == "deliver_hoe" || activity == "garden_work_hoe";
    }
}
