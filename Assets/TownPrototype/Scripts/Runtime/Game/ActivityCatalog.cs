namespace TownPrototype
{
    /// <summary>
    /// How each schedule activity looks and reads: animation mode, props in each hand, and the short label shown
    /// on the resident's name tag. Add a new activity here when you add one to a schedule in TownDatabase.
    /// </summary>
    public static class ActivityCatalog
    {
        public const string HomeInside = "home_inside";

        public static AnimMode ModeFor(string activity)
        {
            switch (activity)
            {
                case "practice_repair":
                case "fit_handle": return AnimMode.Hammer;
                case "work_bench": return AnimMode.File;
                case "garden_work": return AnimMode.Dig;
                case "tend_roses":
                case "graft_practice": return AnimMode.Prune;
                case "graft":
                case "regraft": return AnimMode.Graft;
                case "ledger": return AnimMode.Ledger;
                case "post_news": return AnimMode.Post;
                case "sweep": return AnimMode.Sweep;
                case "water": return AnimMode.Water;
                case "study": return AnimMode.Read;
                case "chat":
                case "collect_slats":
                case "deliver_hoe":
                case "ask_otto":
                case "order_twine": return AnimMode.Talk;
                case "deliver_roses": return AnimMode.Carry;
                case "idle_worried": return AnimMode.Worried;
                case "show_hoe": return AnimMode.Proud;
                case "lunch": return AnimMode.Eat;
                case "garden_work_hoe": return AnimMode.Hoe;
                default: return AnimMode.Idle;
            }
        }

        /// <summary>Name of the child under the resident's HeldProps object to show in the right hand, or null.</summary>
        public static string HeldPropFor(string activity)
        {
            switch (activity)
            {
                case "practice_repair":
                case "fit_handle": return "hammer";
                case "work_bench": return "file";
                case "sweep": return "broom";
                case "show_hoe":
                case "deliver_hoe":
                case "garden_work_hoe": return "hoe";
                case "water": return "watering_can";
                case "study": return "book";
                case "garden_work": return "trowel";
                case "tend_roses":
                case "graft_practice": return "shears";
                case "ledger": return "quill";
                case "post_news": return "paper";
                case "deliver_roses": return "roses";
                case "order_twine": return "wool";
                default: return null;
            }
        }

        /// <summary>Name of the child under the resident's HeldPropsL object to show in the left hand, or null.</summary>
        public static string LeftPropFor(string activity)
        {
            switch (activity)
            {
                case "practice_repair":
                case "fit_handle": return "tongs";
                case "graft": return "raffia";
                case "regraft": return "wool";
                default: return null;
            }
        }

        /// <summary>Props that stay in hand while walking to the activity (what a resident carries tells a story).</summary>
        public static bool CarryWhileWalking(string activity) =>
            activity == "show_hoe" || activity == "deliver_hoe" || activity == "garden_work_hoe" ||
            activity == "deliver_roses" || activity == "order_twine" || activity == "graft" || activity == "regraft";

        /// <summary>What the name tag says the resident is doing.</summary>
        public static string Label(string activity)
        {
            switch (activity)
            {
                case "practice_repair": return "Practising repairs at the anvil";
                case "fit_handle": return "Fitting an ash handle";
                case "work_bench": return "Filing at the workbench";
                case "show_hoe": return "Showing off the mended hoe";
                case "deliver_hoe": return "Returning Mabel's hoe";
                case "collect_slats": return "Collecting Otto's crate slats";
                case "sweep": return "Sweeping up";
                case "idle_worried": return "Worrying";
                case "lunch": return "Having lunch";
                case "chat": return "Chatting";
                case "water": return "Watering the beds";
                case "garden_work": return "Weeding the vegetable beds";
                case "garden_work_hoe": return "Hoeing with her mended hoe";
                case "tend_roses": return "Pruning the roses";
                case "graft_practice": return "Practising grafting cuts";
                case "graft": return "Binding rose grafts with raffia";
                case "regraft": return "Redoing her wool-bound grafts";
                case "ask_otto": return "Asking Otto for twine";
                case "order_twine": return "Ordering grafting twine";
                case "deliver_roses": return "Bringing roses to Otto";
                case "study": return "Studying her grafting book";
                case "ledger": return "Checking the ledger";
                case "post_news": return "Pinning up the news";
                case HomeInside: return "At home";
                default: return string.IsNullOrEmpty(activity) ? string.Empty : activity.Replace('_', ' ');
            }
        }
    }
}
