using System.Globalization;
using UnityEngine;

namespace RpgGame.Investigation
{
    /// <summary>English facts in words (<see cref="SpokenWords"/>): period-style times, rough ages, numbers up to 29.</summary>
    public sealed class EnglishWords : SpokenWords
    {
        /// <summary>
        /// Period style, from a 24-hour time: "nine o'clock", "a quarter past nine", "half past nine", "twenty to ten",
        /// "seven minutes past nine". Midnight and noon by name: "midnight", "a quarter to noon", "ten past midnight".
        /// </summary>
        public override string Time(int hour, int minute)
        {
            if (minute == 0) return hour == 0 ? "midnight" : hour == 12 ? "noon" : $"{HourWord(hour)} o'clock";
            bool past = minute <= 30;
            int minutes = past ? minute : 60 - minute;
            string hourWord = HourWord(past ? hour : (hour + 1) % 24);
            string amount = minutes switch
            {
                15 => "a quarter",
                30 => "half",
                1 => "one minute",
                _ => minutes % 5 == 0 ? Number(minutes) : $"{Number(minutes)} minutes",
            };
            return $"{amount} {(past ? "past" : "to")} {hourWord}";
        }

        private string HourWord(int hour) => hour switch
        {
            0 => "midnight",
            12 => "noon",
            _ => Number(hour % 12),
        };

        /// <summary>Rough, as Arcane Sense reads it: hours, then half days.</summary>
        public override string RoughAge(float hours)
        {
            if (hours < 1.5f) return "about an hour";
            if (hours < 6f) return $"about {Number(Mathf.RoundToInt(hours))} hours";
            int halfDays = Mathf.Max(1, Mathf.RoundToInt(hours / 12f));
            int days = halfDays / 2;
            bool half = halfDays % 2 == 1;
            if (days == 0) return "about half a day";
            string whole = days == 1 ? "a day" : $"{Number(days)} days";
            return half ? $"about {whole} and a half" : $"about {whole}";
        }

        public override string Number(int n) => n switch
        {
            0 => "no", 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five",
            6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", 10 => "ten",
            11 => "eleven", 12 => "twelve", 13 => "thirteen", 14 => "fourteen", 15 => "fifteen",
            16 => "sixteen", 17 => "seventeen", 18 => "eighteen", 19 => "nineteen", 20 => "twenty",
            > 20 and < 30 => "twenty-" + Number(n - 20),
            _ => n.ToString(CultureInfo.InvariantCulture),
        };

        public override string Layers(int count) => $"{Number(count)} layers";
    }
}
