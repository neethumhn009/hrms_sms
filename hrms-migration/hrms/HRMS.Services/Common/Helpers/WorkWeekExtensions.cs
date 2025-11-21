using System;
using System.Collections.Generic;

namespace HRMS.Entity.Models
{
    public enum WorkDayType { Off = 0, Half = 1, Work = 2 }

    public static class WorkWeekExtensions
    {
        public static String ToCode(this WorkDayType t) => t switch
        {
            WorkDayType.Work => "W",
            WorkDayType.Half => "HL",
            _ => "WO"
        };

        public static WorkDayType ToType(this string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return WorkDayType.Off;
            var c = code.Trim().ToUpperInvariant();
            return c switch
            {
                "W" => WorkDayType.Work,
                "HL" => WorkDayType.Half,
                "H" => WorkDayType.Half, // legacy support
                "WO" => WorkDayType.Off,
                "O" => WorkDayType.Off,  // legacy support
                _ => WorkDayType.Off
            };
        }
        // week: 1..5, dayOfWeek: 1=Mon .. 7=Sun
        public static int ToIndex(int week, int dayOfWeek)
        {
            if (week is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(week));
            if (dayOfWeek is < 1 or > 7) throw new ArgumentOutOfRangeException(nameof(dayOfWeek));
            return (week - 1) * 7 + dayOfWeek; // 1..35
        }

        public static void SetCell(this WorkWeek rule, int week, int dayOfWeek, WorkDayType t)
        {
            var idx = ToIndex(week, dayOfWeek);
            var v = t.ToCode().ToString();
            switch (idx)
            {
                case 1: rule.Day1 = v; break;
                case 2: rule.Day2 = v; break;
                case 3: rule.Day3 = v; break;
                case 4: rule.Day4 = v; break;
                case 5: rule.Day5 = v; break;
                case 6: rule.Day6 = v; break;
                case 7: rule.Day7 = v; break;
                case 8: rule.Day8 = v; break;
                case 9: rule.Day9 = v; break;
                case 10: rule.Day10 = v; break;
                case 11: rule.Day11 = v; break;
                case 12: rule.Day12 = v; break;
                case 13: rule.Day13 = v; break;
                case 14: rule.Day14 = v; break;
                case 15: rule.Day15 = v; break;
                case 16: rule.Day16 = v; break;
                case 17: rule.Day17 = v; break;
                case 18: rule.Day18 = v; break;
                case 19: rule.Day19 = v; break;
                case 20: rule.Day20 = v; break;
                case 21: rule.Day21 = v; break;
                case 22: rule.Day22 = v; break;
                case 23: rule.Day23 = v; break;
                case 24: rule.Day24 = v; break;
                case 25: rule.Day25 = v; break;
                case 26: rule.Day26 = v; break;
                case 27: rule.Day27 = v; break;
                case 28: rule.Day28 = v; break;
                case 29: rule.Day29 = v; break;
                case 30: rule.Day30 = v; break;
                case 31: rule.Day31 = v; break;
                case 32: rule.Day32 = v; break;
                case 33: rule.Day33 = v; break;
                case 34: rule.Day34 = v; break;
                case 35: rule.Day35 = v; break;
            }
        }

        public static WorkDayType GetCell(this WorkWeek rule, int week, int dayOfWeek)
        {
            var idx = ToIndex(week, dayOfWeek);
            return idx switch
            {
                1 => rule.Day1.ToType(),
                2 => rule.Day2.ToType(),
                3 => rule.Day3.ToType(),
                4 => rule.Day4.ToType(),
                5 => rule.Day5.ToType(),
                6 => rule.Day6.ToType(),
                7 => rule.Day7.ToType(),
                8 => rule.Day8.ToType(),
                9 => rule.Day9.ToType(),
                10 => rule.Day10.ToType(),
                11 => rule.Day11.ToType(),
                12 => rule.Day12.ToType(),
                13 => rule.Day13.ToType(),
                14 => rule.Day14.ToType(),
                15 => rule.Day15.ToType(),
                16 => rule.Day16.ToType(),
                17 => rule.Day17.ToType(),
                18 => rule.Day18.ToType(),
                19 => rule.Day19.ToType(),
                20 => rule.Day20.ToType(),
                21 => rule.Day21.ToType(),
                22 => rule.Day22.ToType(),
                23 => rule.Day23.ToType(),
                24 => rule.Day24.ToType(),
                25 => rule.Day25.ToType(),
                26 => rule.Day26.ToType(),
                27 => rule.Day27.ToType(),
                28 => rule.Day28.ToType(),
                29 => rule.Day29.ToType(),
                30 => rule.Day30.ToType(),
                31 => rule.Day31.ToType(),
                32 => rule.Day32.ToType(),
                33 => rule.Day33.ToType(),
                34 => rule.Day34.ToType(),
                35 => rule.Day35.ToType(),
                _ => WorkDayType.Off
            };
        }

        // "monday".."sunday" => 1..7 (Mon..Sun). Returns null if not a valid name.
        public static int? ParseDayOfWeekName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var key = name.Trim().ToLowerInvariant();
            return key switch
            {
                "mon" or "monday" => 1,
                "tue" or "tuesday" => 2,
                "wed" or "wednesday" => 3,
                "thu" or "thursday" => 4,
                "fri" or "friday" => 5,
                "sat" or "saturday" => 6,
                "sun" or "sunday" => 7,
                _ => null
            };
        }
    }
}