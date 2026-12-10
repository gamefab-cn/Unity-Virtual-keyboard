using System;
using System.Collections.Generic;

namespace BilingualKeyboard
{
    internal sealed class KeyboardLexicon
    {
        private const int PredictionLimit = 12;
        private const string DigitMap = "22233344455566677778889999";
        private static readonly string[] DigitLetters = { "abc", "def", "ghi", "jkl", "mno", "pqrs", "tuv", "wxyz" };
        private readonly PrefixIndex pinyin = new PrefixIndex();
        private readonly PrefixIndex chineseNine = new PrefixIndex();
        private readonly PrefixIndex chineseWords = new PrefixIndex();
        private readonly PrefixIndex englishNine = new PrefixIndex();
        private readonly PrefixIndex englishWords = new PrefixIndex();
        private readonly PrefixIndex chineseNext = new PrefixIndex();
        private readonly PrefixIndex englishNext = new PrefixIndex();
        private readonly PrefixIndex preferredPinyin = new PrefixIndex();
        private readonly PrefixIndex preferredChineseNine = new PrefixIndex();
        private readonly PrefixIndex preferredEnglishNine = new PrefixIndex();
        private readonly List<string> preferredEnglish = new List<string>();

        public KeyboardLexicon(string data, string chineseSupplement, string englishSupplement)
        {
            Read(data, true);
            Read(chineseSupplement, false);
            Read(englishSupplement, false);
        }

        private void Read(string data, bool preferred)
        {
            foreach (string raw in data.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] columns = line.Split('\t');
                if (columns.Length == 3 && (columns[0] == "zh-next" || columns[0] == "en-next"))
                {
                    var index = columns[0] == "zh-next" ? chineseNext : englishNext;
                    foreach (string word in columns[2].Split(' ')) index.Add(columns[1], word);
                }
                else if (columns.Length == 1)
                {
                    foreach (string word in line.Split(' '))
                    {
                        string digits = ToDigits(word);
                        if (digits.Length == 0) continue;
                        englishNine.Add(digits, word);
                        englishWords.Add(word, word);
                        if (preferred)
                        {
                            preferredEnglish.Add(word);
                            preferredEnglishNine.Add(digits, word);
                        }
                    }
                }
                else if (columns.Length == 2)
                {
                    string spelling = columns[0].Replace("'", "").Replace(" ", "");
                    string digits = ToDigits(spelling);
                    if (digits.Length == 0) continue;
                    foreach (string word in columns[1].Split(' '))
                    {
                        pinyin.Add(spelling, word);
                        chineseNine.Add(digits, word);
                        if (word.Length > 1) chineseWords.Add(word, word);
                        if (!preferred || word.Length < 2) continue;
                        preferredPinyin.Add(spelling, word);
                        preferredChineseNine.Add(digits, word);
                    }
                }
            }
        }

        public void CompleteEnglish(string prefix, List<string> results)
        {
            results.Clear();
            if (prefix.Length == 0) return;
            prefix = prefix.ToLowerInvariant();
            foreach (string word in preferredEnglish)
                if (word.Length > prefix.Length && word.StartsWith(prefix, StringComparison.Ordinal))
                    AddPrediction(results, word);
            Complete(englishWords, prefix, results);
        }

        public void PredictNext(string context, bool english, List<string> results)
        {
            results.Clear();
            if (context.Length == 0) return;
            if (english)
            {
                englishNext.AppendExact(context.ToLowerInvariant(), results, PredictionLimit);
                return;
            }

            for (int length = Math.Min(4, context.Length); length >= 1; length--)
                chineseNext.AppendExact(context.Substring(context.Length - length), results);
            for (int length = Math.Min(4, context.Length); length >= 1 && results.Count < 4; length--)
            {
                string prefix = context.Substring(context.Length - length);
                foreach (string phrase in chineseWords.PrefixKeys(prefix))
                {
                    AddPrediction(results, phrase.Substring(prefix.Length));
                    if (results.Count >= 4) break;
                }
            }
        }

        // Return the default exact match separately so punctuation never commits a mere completion.
        public string Find(string query, bool english, bool nine, bool shift, List<string> results)
        {
            results.Clear();
            string key = query.Replace("'", "");
            if (key.Length == 0 || (english && !nine)) return null;
            var index = english ? englishNine : nine ? chineseNine : pinyin;
            index.AppendExact(key, results);
            if (english && nine && key.Length == 1 && key[0] >= '2' && key[0] <= '9')
                foreach (char letter in DigitLetters[key[0] - '2']) AddPrediction(results, letter.ToString());
            string exact = results.Count == 0 ? null : results[0];
            var completions = new List<string>();
            var preferred = english ? preferredEnglishNine : nine ? preferredChineseNine : preferredPinyin;
            Complete(preferred, key, completions);
            Complete(index, key, completions);
            completions.RemoveAll(results.Contains);
            results.InsertRange(Math.Min(3, results.Count), completions);
            if (english && shift)
            {
                for (int i = 0; i < results.Count; i++) results[i] = results[i].ToUpperInvariant();
                exact = exact?.ToUpperInvariant();
            }
            return exact;
        }

        private static void Complete(PrefixIndex index, string prefix, List<string> results)
        {
            foreach (string match in index.PrefixKeys(prefix))
            {
                if (results.Count >= PredictionLimit) break;
                index.AppendExact(match, results, PredictionLimit);
            }
        }

        private static void AddPrediction(List<string> results, string word)
        {
            if (results.Count < PredictionLimit && !results.Contains(word)) results.Add(word);
        }

        private static string ToDigits(string spelling)
        {
            char[] digits = new char[spelling.Length];
            for (int i = 0; i < spelling.Length; i++)
            {
                int letter = spelling[i] - 'a';
                if (letter < 0 || letter >= DigitMap.Length) return "";
                digits[i] = DigitMap[letter];
            }
            return new string(digits);
        }

        private sealed class PrefixIndex
        {
            private readonly Dictionary<string, List<string>> entries = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            private string[] keys;

            public void Add(string key, string value)
            {
                if (value.Length == 0) return;
                if (!entries.TryGetValue(key, out var words)) entries[key] = words = new List<string>();
                if (!words.Contains(value)) words.Add(value);
            }

            public void AppendExact(string key, List<string> results, int limit = int.MaxValue)
            {
                if (!entries.TryGetValue(key, out var words)) return;
                foreach (string word in words)
                {
                    if (results.Count >= limit) break;
                    if (!results.Contains(word)) results.Add(word);
                }
            }

            public IEnumerable<string> PrefixKeys(string prefix)
            {
                if (keys == null)
                {
                    keys = new string[entries.Count];
                    entries.Keys.CopyTo(keys, 0);
                    Array.Sort(keys, StringComparer.Ordinal);
                }
                int start = Array.BinarySearch(keys, prefix, StringComparer.Ordinal);
                for (int i = start < 0 ? ~start : start + 1;
                    i < keys.Length && keys[i].StartsWith(prefix, StringComparison.Ordinal); i++)
                    yield return keys[i];
            }
        }
    }
}
