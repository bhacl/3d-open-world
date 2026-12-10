namespace TownPrototype
{
    /// <summary>
    /// The town calendar: 7-day weeks, four 28-day seasons a year. Day 1 of the game is Monday, Spring 12, Year 1.
    /// Saturday is market day, Sunday the day of rest.
    ///
    /// People age faster than the calendar so that families can grow within a playthrough: one life-year passes
    /// every LifeDaysPerYear days (default 28, one season). WorldState.lifeDaysPerYear can change it per save.
    /// </summary>
    public static class GameCalendar
    {
        public const int DaysPerWeek = 7;
        public const int DaysPerSeason = 28;
        public const int SeasonsPerYear = 4;
        public const int DaysPerYear = DaysPerSeason * SeasonsPerYear;
        /// <summary>Day 1 is the 12th day of the year (0-based 11).</summary>
        public const int StartDayOfYear = 11;
        public const int LifeDaysPerYear = 28;

        public static readonly string[] SeasonNames = { "Spring", "Summer", "Autumn", "Winter" };
        public static readonly string[] WeekdayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] WeekdayShort = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        static int Index(int day) => StartDayOfYear + day - 1;

        public static int Year(int day) => 1 + FloorDiv(Index(day), DaysPerYear);
        public static int DayOfYear(int day) => Mod(Index(day), DaysPerYear);
        public static int Season(int day) => DayOfYear(day) / DaysPerSeason;
        public static int DayOfSeason(int day) => DayOfYear(day) % DaysPerSeason + 1;
        /// <summary>0 = Monday ... 6 = Sunday.</summary>
        public static int Weekday(int day) => Mod(day - 1, DaysPerWeek);
        public static bool IsMarketDay(int day) => Weekday(day) == 5;
        public static bool IsRestDay(int day) => Weekday(day) == 6;
        public static string SeasonName(int day)
        {
            int s = Season(day);
            return GameLocalization.SeasonName(s, SeasonNames[s]);
        }

        /// <summary>"Mon, Spring 12" (and the year from Year 2).</summary>
        public static string ShortLabel(int day)
        {
            int wd = Weekday(day);
            int year = Year(day);
            if (GameLocalization.IsChinese)
            {
                string zh = $"{SeasonName(day)}{DayOfSeason(day)}日 {GameLocalization.WeekdayShortName(wd, WeekdayShort[wd])}";
                return year > 1 ? $"第{year}年 {zh}" : zh;
            }
            string label = $"{WeekdayShort[wd]}, {SeasonName(day)} {DayOfSeason(day)}";
            return year > 1 ? $"{label}, Y{year}" : label;
        }

        public static string LongLabel(int day)
        {
            int wd = Weekday(day);
            if (GameLocalization.IsChinese)
                return $"第{Year(day)}年 {SeasonName(day)}季第{DayOfSeason(day)}日 · {GameLocalization.WeekdayName(wd, WeekdayNames[wd])}";
            return $"{WeekdayNames[wd]}, {SeasonName(day)} {DayOfSeason(day)}, Year {Year(day)}";
        }

        /// <summary>The next day (from 'fromDay') that is a Sunday.</summary>
        public static int NextRestDay(int fromDay)
        {
            int d = fromDay;
            while (!IsRestDay(d)) d++;
            return d;
        }

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);
        static int Mod(int a, int b) => ((a % b) + b) % b;
    }
}
