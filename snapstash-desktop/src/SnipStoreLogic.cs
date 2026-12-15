using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SnapStashDesktop
{
    public static class SnipStoreLogic
    {
        public const int MinTtlMinutes = 5;
        public const int MaxTtlMinutes = 1440;
        public const int MinMaxSnips = 15;
        public const int MaxMaxSnips = 50;

        public static int ClampTtlMinutes(int minutes)
        {
            if (minutes < MinTtlMinutes) return MinTtlMinutes;
            if (minutes > MaxTtlMinutes) return MaxTtlMinutes;
            return minutes;
        }

        public static int ClampMaxSnips(int maxSnips)
        {
            if (maxSnips < MinMaxSnips) return MinMaxSnips;
            if (maxSnips > MaxMaxSnips) return MaxMaxSnips;
            return maxSnips;
        }

        public static string SanitizeName(string rawName, DateTime nowLocal)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "snip-" + nowLocal.ToString("HHmmss", CultureInfo.InvariantCulture);
            }

            string trimmed = rawName.Trim();
            StringBuilder sb = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (!char.IsControl(ch))
                {
                    sb.Append(ch);
                }
            }

            string cleaned = sb.ToString().Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                return "snip-" + nowLocal.ToString("HHmmss", CultureInfo.InvariantCulture);
            }
            if (cleaned.Length > 64)
            {
                cleaned = cleaned.Substring(0, 64).Trim();
            }
            return cleaned;
        }

        public static List<SnipItem> SearchSnips(IEnumerable<SnipItem> items, string query)
        {
            List<SnipItem> source = items == null ? new List<SnipItem>() : items.ToList();
            if (string.IsNullOrWhiteSpace(query))
            {
                return source.OrderByDescending(delegate(SnipItem x) { return x.CreatedAtUtcTicks; }).ToList();
            }

            string q = query.Trim().ToLowerInvariant();
            string[] tokens = q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            List<KeyValuePair<int, SnipItem>> scored = new List<KeyValuePair<int, SnipItem>>();
            foreach (SnipItem item in source)
            {
                string name = (item.Name ?? string.Empty).ToLowerInvariant();
                int score = ScoreMatch(name, q, tokens);
                if (score > 0)
                {
                    scored.Add(new KeyValuePair<int, SnipItem>(score, item));
                }
            }

            return scored
                .OrderByDescending(delegate(KeyValuePair<int, SnipItem> pair) { return pair.Key; })
                .ThenByDescending(delegate(KeyValuePair<int, SnipItem> pair) { return pair.Value.CreatedAtUtcTicks; })
                .Select(delegate(KeyValuePair<int, SnipItem> pair) { return pair.Value; })
                .ToList();
        }

        private static int ScoreMatch(string name, string fullQuery, string[] tokens)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name == fullQuery) return 100;
            if (name.StartsWith(fullQuery, StringComparison.Ordinal)) return 80;
            if (name.Contains(fullQuery)) return 60;

            if (tokens.Length > 1)
            {
                bool allTokensPresent = true;
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (!name.Contains(tokens[i]))
                    {
                        allTokensPresent = false;
                        break;
                    }
                }
                if (allTokensPresent) return 40;
            }
            return 0;
        }

        public static List<string> SuggestNextNames(IEnumerable<SnipItem> recentItems, int maxSuggestions)
        {
            List<string> suggestions = new List<string>();
            HashSet<string> existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (recentItems != null)
            {
                List<SnipItem> ordered = recentItems
                    .OrderByDescending(delegate(SnipItem x) { return x.CreatedAtUtcTicks; })
                    .ToList();

                foreach (SnipItem item in ordered)
                {
                    if (!string.IsNullOrEmpty(item.Name))
                    {
                        existingNames.Add(item.Name);
                    }
                }

                Regex numberedPattern = new Regex(@"^([a-zA-Z0-9_]+?)[-_](\d+)$");
                foreach (SnipItem item in ordered)
                {
                    if (suggestions.Count >= maxSuggestions) break;
                    if (string.IsNullOrEmpty(item.Name)) continue;

                    Match m = numberedPattern.Match(item.Name.Trim());
                    if (m.Success)
                    {
                        string prefix = m.Groups[1].Value;
                        int num;
                        if (int.TryParse(m.Groups[2].Value, out num))
                        {
                            string candidate = prefix + "-" + (num + 1).ToString(CultureInfo.InvariantCulture);
                            while (existingNames.Contains(candidate))
                            {
                                num++;
                                candidate = prefix + "-" + (num + 1).ToString(CultureInfo.InvariantCulture);
                            }
                            if (!suggestions.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                            {
                                suggestions.Add(candidate);
                            }
                        }
                    }
                }
            }

            string[] defaults = new string[] { "agy-1", "c-1", "err-1", "ui-1", "api-1" };
            for (int i = 0; i < defaults.Length && suggestions.Count < maxSuggestions; i++)
            {
                string d = defaults[i];
                if (!existingNames.Contains(d) && !suggestions.Contains(d, StringComparer.OrdinalIgnoreCase))
                {
                    suggestions.Add(d);
                }
            }

            return suggestions;
        }

        public static List<SnipItem> SelectExpiredItems(IEnumerable<SnipItem> items, DateTime nowUtc)
        {
            List<SnipItem> expired = new List<SnipItem>();
            if (items == null) return expired;

            long nowTicks = nowUtc.ToUniversalTime().Ticks;
            foreach (SnipItem item in items)
            {
                if (!item.Pinned && nowTicks >= item.ExpiresAtUtcTicks)
                {
                    expired.Add(item);
                }
            }
            return expired;
        }

        public static List<SnipItem> SelectEvictionItems(IEnumerable<SnipItem> items, int maxSnips)
        {
            List<SnipItem> toEvict = new List<SnipItem>();
            if (items == null) return toEvict;

            int cap = ClampMaxSnips(maxSnips);
            List<SnipItem> all = items.ToList();
            if (all.Count <= cap) return toEvict;

            int excess = all.Count - cap;
            List<SnipItem> unpinnedOldest = all
                .Where(delegate(SnipItem x) { return !x.Pinned; })
                .OrderBy(delegate(SnipItem x) { return x.CreatedAtUtcTicks; })
                .Take(excess)
                .ToList();

            return unpinnedOldest;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024.0) return Math.Round(kb).ToString(CultureInfo.InvariantCulture) + " KB";
            double mb = kb / 1024.0;
            return mb.ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        public static string FormatTimeLeft(SnipItem item, DateTime nowUtc)
        {
            if (item == null) return "";
            if (item.Pinned) return "Pinned";

            TimeSpan diff = new TimeSpan(item.ExpiresAtUtcTicks - nowUtc.ToUniversalTime().Ticks);
            if (diff.TotalSeconds <= 0) return "Expired";
            if (diff.TotalSeconds < 60) return ((int)Math.Ceiling(diff.TotalSeconds)).ToString(CultureInfo.InvariantCulture) + "s left";
            if (diff.TotalMinutes < 60) return ((int)Math.Ceiling(diff.TotalMinutes)).ToString(CultureInfo.InvariantCulture) + "m left";

            int hours = (int)Math.Floor(diff.TotalHours);
            int mins = diff.Minutes;
            if (mins > 0)
            {
                return hours.ToString(CultureInfo.InvariantCulture) + "h " + mins.ToString(CultureInfo.InvariantCulture) + "m";
            }
            return hours.ToString(CultureInfo.InvariantCulture) + "h left";
        }
    }
}
