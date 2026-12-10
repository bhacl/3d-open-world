using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    public enum GameLanguage
    {
        English = 0,
        Chinese = 1,
    }

    /// <summary>
    /// Bilingual (English / Simplified Chinese) localization service plus CJK dynamic font fallback.
    /// Defaults to English in EditMode tests so existing test assertions stay deterministic;
    /// PlayMode loads the saved preference (or OS language on first launch) via <see cref="LoadPreference"/>.
    /// </summary>
    public static class GameLocalization
    {
        public const string PrefKey = "TownPrototype.Language";
        const string BundledFontPath = "TownPrototype/Fonts/NotoSansCJKsc-Regular";

        static GameLanguage current = GameLanguage.English;
        static Font cachedCjkFont;
        static bool fontLookupAttempted;

        public static event Action Changed;

        public static GameLanguage Current
        {
            get => current;
            set => SetLanguage(value, save: false);
        }

        public static bool IsChinese => current == GameLanguage.Chinese;
        public static string LanguageCode => IsChinese ? "zh-CN" : "en-US";
        public static string LanguageDisplayName => IsChinese ? "中文" : "English";

        public static void LoadPreference()
        {
            if (PlayerPrefs.HasKey(PrefKey))
            {
                int saved = PlayerPrefs.GetInt(PrefKey, 0);
                SetLanguage(saved == 1 ? GameLanguage.Chinese : GameLanguage.English, save: false);
                return;
            }
            bool systemChinese = Application.systemLanguage == SystemLanguage.Chinese ||
                                 Application.systemLanguage == SystemLanguage.ChineseSimplified ||
                                 Application.systemLanguage == SystemLanguage.ChineseTraditional;
            SetLanguage(systemChinese ? GameLanguage.Chinese : GameLanguage.English, save: false);
        }

        public static void SetLanguage(GameLanguage language, bool save = true)
        {
            bool changed = current != language;
            current = language;
            if (save)
            {
                PlayerPrefs.SetInt(PrefKey, (int)language);
                PlayerPrefs.Save();
            }
            if (changed) Changed?.Invoke();
        }

        public static void ToggleLanguage(bool save = true) =>
            SetLanguage(IsChinese ? GameLanguage.English : GameLanguage.Chinese, save);

        public static string T(string en, string zh) => IsChinese ? zh : en;

        // ------------------------------------------------------------------ CJK font support

        public static Font GetUiFont(int baseSize = 24)
        {
            if (!fontLookupAttempted)
            {
                fontLookupAttempted = true;
#if UNITY_WEBGL && !UNITY_EDITOR
                cachedCjkFont = Resources.Load<Font>(BundledFontPath);
#else
                try
                {
                    var candidates = new[]
                    {
                        "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans SC", "SimHei",
                        "PingFang SC", "Hiragino Sans GB", "Source Han Sans SC", "WenQuanYi Micro Hei", "Arial"
                    };
                    var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
                    var found = new List<string>();
                    foreach (var c in candidates)
                        if (installed.Contains(c)) found.Add(c);
                    if (found.Count > 0)
                        cachedCjkFont = Font.CreateDynamicFontFromOSFont(found.ToArray(), baseSize);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[TownPrototype] Could not create OS CJK font: " + ex.Message);
                }
                if (cachedCjkFont == null) cachedCjkFont = Resources.Load<Font>(BundledFontPath);
#endif
            }
            if (cachedCjkFont != null) return cachedCjkFont;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static void ApplyFontToHierarchy(Transform root)
        {
            if (root == null) return;
            var font = GetUiFont();
            if (font == null) return;
            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                if (text != null && text.font != font)
                    text.font = font;
            }
        }

        // ------------------------------------------------------------------ entity names

        static readonly Dictionary<string, string> NpcZh = new Dictionary<string, string>
        {
            { "player", "你" },
            { "rowan", "罗文" },
            { "mabel", "梅布尔" },
            { "otto", "奥托" },
            { "wren", "雷恩" },
            { "hugo", "雨果" },
            { "bram", "布拉姆师傅" },
            { "clara", "克拉拉" },
            { "theo", "西奥" },
            // Generated child names (matched case-insensitively below as well)
            { "Pip", "皮普" }, { "Elsie", "艾尔西" }, { "Clover", "克洛弗" }, { "Finn", "芬恩" },
            { "Maisie", "梅茜" }, { "Tobin", "托宾" }, { "Ivy", "艾薇" }, { "Alder", "阿尔德" },
            { "Juniper", "朱尼珀" }, { "Hazel", "黑兹尔" }, { "Linnet", "林妮特" }, { "Corin", "科林" },
            { "Bryony", "布莱奥妮" }, { "Ansel", "安塞尔" },
        };

        public static string NpcName(string id, string enName)
        {
            if (!IsChinese) return enName;
            if (!string.IsNullOrEmpty(id) && NpcZh.TryGetValue(id, out var zh)) return zh;
            if (!string.IsNullOrEmpty(enName) && NpcZh.TryGetValue(enName, out var zhByName)) return zhByName;
            return enName;
        }

        static readonly Dictionary<string, string> LocationZh = new Dictionary<string, string>
        {
            { "player_home", "你的小屋" },
            { "rowan_home", "罗文的小屋" },
            { "mabel_home", "梅布尔的小屋" },
            { "otto_home", "奥托的家" },
            { "smithy", "铁匠铺" },
            { "smithy_front", "铁匠铺院子" },
            { "smithy_anvil", "铁砧旁" },
            { "smithy_bench", "铁匠铺工作台" },
            { "smithy_woodpile", "铁匠铺柴堆" },
            { "shop", "奥托杂货铺" },
            { "shop_front", "杂货铺门口" },
            { "shop_counter", "杂货铺柜台" },
            { "garden", "梅布尔的花园" },
            { "garden_beds", "菜畦" },
            { "garden_roses", "玫瑰花圃" },
            { "garden_gate", "花园木门" },
            { "garden_bench", "花园长椅" },
            { "square", "镇中心广场" },
            { "square_bench", "广场长椅" },
            { "square_bench2", "灯笼下的长椅" },
            { "square_well", "水井旁" },
            { "square_noticeboard", "公告栏" },
            { "square_stage", "节庆舞台" },
            { "square_market", "集市摊位" },
            { "memorial", "纪念花园" },
            { "east_bridge", "东桥" },
            { "hay_cart", "罗文屋旁的干草车" },
            { "inn_front", "鹿角与炉火旅店" },
            { "inn_counter", "旅店出餐口" },
            { "inn_table", "旅店露台餐桌" },
            { "inn_ladder", "旅店屋顶" },
            { "inn_woodshed", "旅店柴棚" },
            { "inn_rooms", "旅店楼上客房" },
            { "wren_cabin", "西林边的雷恩小屋" },
            { "ranger_post", "西林小径" },
            { "west_woods", "西侧树林" },
            { "bram_home", "布拉姆师傅的家" },
            { "clara_home", "克拉拉的草药屋" },
            { "clara_stall", "草药晒架" },
            { "theo_home", "西奥的木工坊" },
            { "theo_yard", "木工坊院子" },
            { "west_wilds", "西林荒野" },
            { "north_ridge", "镇西北向阳高坡" },
            { "east_valley", "东岸翠谷" },
            { "east_ruins", "东岸古石阵" },
        };

        public static string LocationName(string id, string enName)
        {
            if (!IsChinese) return enName;
            return !string.IsNullOrEmpty(id) && LocationZh.TryGetValue(id, out var zh) ? zh : enName;
        }

        static readonly Dictionary<string, string> ItemZh = new Dictionary<string, string>
        {
            { "ash_wood", "风干白蜡木边料" },
            { "crate_slats", "旧木箱板条" },
            { "hoe", "梅布尔的锄头" },
            { "raffia", "拉菲草麻绳" },
            { "wool", "编织毛线" },
            { "shingles", "雪松木瓦" },
            { "spare_planks", "备用木板" },
            { "wildflowers", "林间野花" },
            { "garden_flowers", "花园鲜花" },
            { "baby_supplies", "婴儿用品箱" },
            { "shop_stock", "杂货铺的尿布与拨浪鼓" },
            { "bram_hammer", "布拉姆师傅的旧铁锤" },
            { "ridge_herbs", "向阳高地草药" },
            { "garden_mint", "花园干薄荷" },
            // Gathering & monster drops
            { "timber", "松木原木" },
            { "iron_ore", "铁矿石" },
            { "wild_herb", "野生草药" },
            { "forest_berry", "林间浆果" },
            { "slime_gel", "史莱姆凝胶" },
            { "boar_hide", "野猪皮" },
            { "stone_core", "古代石核" },
            // Farming seeds & crops
            { "turnip_seed", "芜菁种子" },
            { "berry_seed", "草莓种子" },
            { "moonflower_seed", "月光花种子" },
            { "turnip", "新鲜芜菁" },
            { "strawberry", "甜美草莓" },
            { "moonflower", "月光花" },
            // Food, potions & crafted items
            { "hearty_stew", "暖心炖菜" },
            { "apple_pie", "雨果苹果派" },
            { "healing_salve", "草药疗伤膏" },
            { "berry_tea", "热浆果茶" },
            { "wood_plank", "加工木板" },
            { "iron_nails", "锻造铁钉" },
            { "bridge_kit", "桥梁修缮组件" },
            { "flower_bouquet", "手工花束" },
            { "wood_sword", "木制练习剑" },
            { "iron_sword", "锻造铁剑" },
        };

        public static string ItemName(string id, string enName)
        {
            if (!IsChinese) return enName;
            return !string.IsNullOrEmpty(id) && ItemZh.TryGetValue(id, out var zh) ? zh : enName;
        }

        // ------------------------------------------------------------------ roles & activities

        static readonly Dictionary<string, string> RoleZh = new Dictionary<string, string>
        {
            { "Blacksmith's apprentice", "铁匠学徒" },
            { "Blacksmith", "铁匠" },
            { "Gardener", "园丁" },
            { "Gardener's apprentice", "园艺学徒" },
            { "Shopkeeper", "杂货店主" },
            { "Shop apprentice", "杂货铺学徒" },
            { "Forest ranger", "巡林员" },
            { "Ranger's apprentice", "巡林学徒" },
            { "Innkeeper", "旅店老板" },
            { "Kitchen apprentice", "旅店学徒" },
            { "Herbalist", "草药师" },
            { "Herbalist's apprentice", "草药学徒" },
            { "Woodworker", "木工师" },
            { "Woodworker's apprentice", "木工学徒" },
            { "Baby", "婴儿" },
            { "Child", "孩童" },
            { "Teenager", "少年" },
            { "Townsfolk", "镇民" },
            { "Retired", "已退休" },
            { "Remembered", "已故镇民" },
        };

        static readonly Regex ChildOfTwoPattern = new Regex(@"^(.+?) and (.+?)'s child$");
        static readonly Regex ChildOfOnePattern = new Regex(@"^(.+?)'s child$");

        public static string Role(string enRole)
        {
            if (!IsChinese || string.IsNullOrEmpty(enRole)) return enRole;
            if (RoleZh.TryGetValue(enRole, out var direct)) return direct;
            if (enRole.StartsWith("Retired "))
            {
                string inner = Role(enRole.Substring("Retired ".Length));
                return "退休" + inner;
            }
            var m2 = ChildOfTwoPattern.Match(enRole);
            if (m2.Success)
                return $"{NpcName(null, m2.Groups[1].Value)}与{NpcName(null, m2.Groups[2].Value)}的孩子";
            var m1 = ChildOfOnePattern.Match(enRole);
            if (m1.Success)
                return $"{NpcName(null, m1.Groups[1].Value)}的孩子";
            return enRole;
        }

        static readonly Dictionary<string, string> ActivityZh = new Dictionary<string, string>
        {
            { "practice_repair", "在铁砧旁练习修补工具" },
            { "fit_handle", "装白蜡木锄头柄" },
            { "work_bench", "在工作台打磨零件" },
            { "show_hoe", "展示修好的锄头" },
            { "deliver_hoe", "把锄头送还梅布尔" },
            { "collect_slats", "搬运奥托的木箱板条" },
            { "sweep", "打扫院子" },
            { "idle_worried", "正发愁" },
            { "lunch", "吃午饭" },
            { "chat", "闲聊" },
            { "water", "给菜地浇水" },
            { "garden_work", "在菜畦除草" },
            { "garden_work_hoe", "用修好的锄头松土" },
            { "tend_roses", "修剪玫瑰" },
            { "graft_practice", "练习玫瑰嫁接" },
            { "graft", "用拉菲草绑扎嫁接枝" },
            { "regraft", "重新用毛线绑扎嫁接" },
            { "ask_otto", "向奥托打听麻绳" },
            { "order_twine", "请奥托代订嫁接绳" },
            { "deliver_roses", "把玫瑰送去奥托柜台" },
            { "study", "研读嫁接书" },
            { "ledger", "核对店铺账本" },
            { "post_news", "往公告栏张贴消息" },
            { "help_roof", "修补旅店屋顶" },
            { "serve", "在旅店柜台招呼客人" },
            { "wait_tables", "在旅店帮忙端菜" },
            { "stock_shelves", "整理货架" },
            { "open_up", "开门营业" },
            { "patrol", "在林间小径巡逻" },
            { "lessons", "上午上课认字" },
            { "watch_and_learn", "跟着长辈学手艺" },
            { "play", "玩耍" },
            { "childcare", "照看小宝宝" },
            { "date_dinner", "共进浪漫晚餐" },
            { "date_walk", "一起散步约会" },
            { "dinner_inn", "在旅店吃晚饭" },
            { "lunch_inn", "在旅店吃午饭" },
            { "market", "逛周六集市" },
            { "market_stall", "照看集市摊位" },
            { "wedding", "参加小镇婚礼" },
            { "wedding_vows", "正在举行婚礼！" },
            { "stargazing", "看星星" },
            { "hike", "在林间徒步" },
            { "fishing", "在桥边钓鱼" },
            { "potter", "悠闲踱步" },
            { "advise", "热心指点手艺" },
            { "rest", "歇息" },
            { "visit", "串门拜访" },
            { "away", "外出中" },
            { "gone", string.Empty },
            { "home_inside", "在家中" },
            { "dry_herbs", "晾晒与配制草药" },
            { "seek_herbs", "四处打听备选草药" },
            { "carve_wood", "刨木打磨家具" },
        };

        public static string ActivityLabel(string activity, string enFallback)
        {
            if (!IsChinese) return enFallback;
            return !string.IsNullOrEmpty(activity) && ActivityZh.TryGetValue(activity, out var zh) ? zh : enFallback;
        }

        // ------------------------------------------------------------------ calendar

        static readonly string[] SeasonZh = { "春", "夏", "秋", "冬" };
        static readonly string[] WeekdayZh = { "星期一", "星期二", "星期三", "星期四", "星期五", "星期六", "星期日" };
        static readonly string[] WeekdayShortZh = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public static string SeasonName(int seasonIndex, string en) =>
            IsChinese && seasonIndex >= 0 && seasonIndex < SeasonZh.Length ? SeasonZh[seasonIndex] : en;

        public static string WeekdayName(int weekday, string en) =>
            IsChinese && weekday >= 0 && weekday < WeekdayZh.Length ? WeekdayZh[weekday] : en;

        public static string WeekdayShortName(int weekday, string en) =>
            IsChinese && weekday >= 0 && weekday < WeekdayShortZh.Length ? WeekdayShortZh[weekday] : en;

        public static string PhaseName(string enPhase)
        {
            if (!IsChinese) return enPhase;
            switch (enPhase)
            {
                case "Morning": return "清晨";
                case "Afternoon": return "午后";
                case "Evening": return "傍晚";
                case "Night": return "夜晚";
                default: return enPhase;
            }
        }

        // ------------------------------------------------------------------ quests & prompts

        static readonly Dictionary<string, string> QuestTitleZh = new Dictionary<string, string>
        {
            { "side_rowan_repair_hoe", "修锄头的木料" },
            { "side_mabel_graft_roses", "嫁接玫瑰的麻绳" },
            { "side_hugo_fix_roof", "旅店屋顶的雪松瓦" },
            { "side_hugo_wedding_flowers", "婚礼上的林间野花" },
            { "side_hugo_baby_supplies", "新生儿的用品箱" },
            { "side_bram_hand_down_hammer", "老铁匠的旧铁锤" },
            { "side_clara_restock_herbs", "药草短缺：高地寻草" },
            { "main_meet_town", "初来乍到：认识小镇村民" },
            { "main_east_bridge", "修复东桥：打通东岸通路" },
            { "main_explore_east", "踏上东岸：探索翠谷与古石阵" },
        };

        static readonly Dictionary<string, string> QuestDescZh = new Dictionary<string, string>
        {
            { "side_rowan_repair_hoe", "罗文把风干木料练手用光了，没法给梅布尔的锄头装新柄。帮他找些好木料吧。" },
            { "side_mabel_graft_roses", "梅布尔练习嫁接用光了最后的拉菲草。今天的玫瑰嫁接枝不及时绑扎就会干枯，帮她找点麻绳吧。" },
            { "side_hugo_fix_roof", "昨晚的暴风雨把旅店屋顶掀了个洞，客房都在漏雨。雨果需要雪松木瓦把屋顶修好。" },
            { "side_hugo_wedding_flowers", "雨果想用西林小径旁的野花装点婚礼拱门——那是雷恩每天早上都会路过的花。" },
            { "side_hugo_baby_supplies", "宝宝出生了，旅店里忙得团团转。奥托在杂货铺门口留了一箱婴儿用品，雨果走不开，请帮忙取一下。" },
            { "side_bram_hand_down_hammer", "布拉姆师傅准备退休并把心爱的旧铁锤传给罗文，但他修完旅店门后好像把锤子落在柴棚旁了。" },
            { "side_clara_restock_herbs", "倒春寒让西林野地草药减产。去镇西北向阳高坡采一束【向阳高地草药】交给克拉拉吧。" },
            { "main_meet_town", "在镇里四处走走，和至少 3 位村民聊聊天，熟悉各处工坊、旅店与公告栏。" },
            { "main_east_bridge", "春季洪水冲断了东桥。采集松木原木并制作或准备好 1 份【桥梁修缮组件】，交给罗文或奥托，或在东桥路障旁直接施工修桥！" },
            { "main_explore_east", "东桥已经通车！可以步行或按 M 召唤坐骑跨过东桥，去东岸翠谷采集铁矿、挑战野外怪物。" },
        };

        public static string QuestTitle(string questId, string enFallback)
        {
            if (!IsChinese) return enFallback;
            return !string.IsNullOrEmpty(questId) && QuestTitleZh.TryGetValue(questId, out var zh) ? zh : enFallback;
        }

        public static string QuestDescription(string questId, string enFallback)
        {
            if (!IsChinese) return enFallback;
            return !string.IsNullOrEmpty(questId) && QuestDescZh.TryGetValue(questId, out var zh) ? zh : enFallback;
        }

        static readonly Dictionary<string, string> PickupPromptZh = new Dictionary<string, string>
        {
            { "pickup_ash_offcuts", "拾取风干白蜡木边料" },
            { "pickup_shingles", "拿取雪松木瓦" },
            { "pickup_wildflowers", "采摘一束林间野花" },
            { "pickup_baby_supplies", "搬起奥托预留的婴儿用品箱" },
            { "pickup_bram_hammer", "拾起柴棚旁的旧铁锤" },
            { "pickup_raffia", "拿取拉菲草麻绳" },
            { "pickup_ridge_herbs", "采集向阳高地草药" },
        };

        public static string PickupPrompt(string pickupId, string enFallback)
        {
            if (!IsChinese) return enFallback;
            return !string.IsNullOrEmpty(pickupId) && PickupPromptZh.TryGetValue(pickupId, out var zh) ? zh : enFallback;
        }

        public static string TranslateNoticeOrDiary(string text)
        {
            if (!IsChinese || string.IsNullOrEmpty(text)) return text;
            // Translate common dynamic English diary/chronicle phrases cleanly when displayed in Chinese.
            string s = text;
            s = s.Replace("Used the last of the smithy's wood on practice.", "练习时用光了铁匠铺最后的木料。");
            s = s.Replace("Finished Mabel's hoe with the seasoned ash. Best handle yet.", "用风干白蜡木修好了梅布尔的锄头，手艺前所未有的好。");
            s = s.Replace("Showed off the repaired hoe outside the smithy.", "在铁匠铺外得意地展示修好的锄头。");
            s = s.Replace("Delivered the mended hoe to Mabel.", "把修好的锄头送还给了梅布尔。");
            s = s.Replace("Carried Otto's old crate slats to the smithy.", "把奥托的旧木箱板条搬回了铁匠铺。");
            s = s.Replace("Glued crate slats into a makeshift handle. Slow going.", "把木箱板条胶合成临时锄柄，进度很慢。");
            s = s.Replace("Fitted a seasoned ash handle to Mabel's hoe.", "正在给梅布尔的锄头安装风干白蜡木柄。");
            s = s.Replace("Out of wood, so he filed the hoe head instead.", "没有木料了，只好先锉磨锄头铁件。");
            s = s.Replace("Practised tool repair at the anvil.", "在铁砧旁练习修补工具。");
            s = s.Replace("Used the last of her raffia on practice grafts.", "练习嫁接时用光了最后的拉菲草。");
            s = s.Replace("Her raffia-bound grafts took overnight. All three bloomed.", "用拉菲草绑扎的嫁接一夜之间全部成活，三丛玫瑰都绽放了！");
            s = s.Replace("Only one of her wool-bound grafts took; two slipped.", "用毛线绑扎的嫁接只成活了一丛，另外两枝滑脱了。");
            s = s.Replace("Admired her first grafted roses.", "欣赏自己第一批嫁接成功的双色玫瑰。");
            s = s.Replace("Took the first grafted roses to Otto's counter.", "把第一捧嫁接玫瑰送到了奥托柜台上。");
            s = s.Replace("Re-cut two failed grafts and bound them with wool again.", "重新修剪了两枝失败的嫁接枝，再次用毛线绑好。");
            s = s.Replace("Wrote 'grafting twine' in the order book, for when the bridge reopens.", "在进货单里记下了“嫁接绳”，等东桥修好就进货。");
            s = s.Replace("Bound her rose grafts with fresh raffia.", "用新鲜的拉菲草把玫瑰嫁接枝一一绑扎妥当。");
            s = s.Replace("Asked Otto for grafting twine. He had none.", "去问奥托有没有嫁接绳，可惜已经断货。");
            s = s.Replace("Had no grafting twine for Mabel. Nothing comes until the bridge reopens.", "店里没货给梅布尔，东桥修好前货车进不来。");
            s = s.Replace("Practised grafting cuts on the rose bed.", "在玫瑰花圃练习嫁接切口。");
            s = s.Replace("Studied her grafting book by lamplight.", "在灯下研读玫瑰嫁接书。");
            s = s.Replace("Checked on Rowan at the well. The lad's out of wood.", "在水井旁关心了罗文，这孩子缺木料了。");
            s = s.Replace("Watched Rowan fit a fine ash handle at the smithy.", "去铁匠铺看了看，罗文正装一根漂亮的白蜡木柄。");
            s = s.Replace("Kept the shop ledger.", "整理了杂货铺账本。");
            s = s.Replace("Pinned the day's news to the notice board.", "把当天的小镇消息贴上了公告栏。");
            s = s.Replace("The smithy's woodpile is empty. Rowan's repairs are stuck.", "铁匠铺的木料空了，罗文的修理工作卡住了。");
            s = s.Replace("Rowan has mended Mabel's hoe with seasoned ash from the square.", "罗文用广场边的风干白蜡木修好了梅布尔的锄头。");
            s = s.Replace("Mabel has her hoe back, good as new.", "梅布尔拿回了修好的锄头，焕然一新。");
            s = s.Replace("Mabel is out of grafting twine, and her rose grafts must be bound today.", "梅布尔的嫁接绳用光了，今天的玫瑰嫁接枝急需绑扎。");
            s = s.Replace("Mabel's grafted roses have bloomed: pink on white, on one stem.", "梅布尔的嫁接玫瑰盛开了：同一根花枝上开出粉白双色！");
            s = s.Replace("Pink-and-white grafted roses on Otto's counter, courtesy of Mabel.", "奥托柜台上摆出了梅布尔送来的粉白双色嫁接玫瑰。");
            s = s.Replace("Only one of Mabel's wool-bound rose grafts took. She's starting the others again.", "梅布尔用毛线绑扎的玫瑰只成活了一丛，她正在重做其余的。");
            s = s.Replace("Wanted: grafting twine. Ask at Otto's (once the city carts run again).", "求购嫁接绳：等东桥通车后可到奥托杂货铺订货。");
            return s;
        }
    }
}
