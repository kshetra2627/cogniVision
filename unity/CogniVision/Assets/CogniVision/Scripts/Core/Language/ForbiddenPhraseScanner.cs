using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CogniVision.Core.Json;

namespace CogniVision.Core.Language
{
    /// <summary>SPEC.md section 23.3 user-facing language test, C# mirror of
    /// analysis/cv_analysis/language_scan.py's scan_text (section 23.1 cross-language parity
    /// convention, applied here to the language rules rather than the statistics). Used by
    /// the Results Dashboard, Privacy/Terms content and any other C#-side text assembly to
    /// self-check what it is about to display, the same way the Python-side language test
    /// checks strings/en.json. Loads config/forbidden_phrases.json (this step's new file).</summary>
    public sealed class ForbiddenPhraseScanner
    {
        private readonly List<string> _allowedExactSentences;
        private readonly List<string> _forbiddenPhrases;
        private readonly List<string> _forbiddenPatterns;
        private readonly List<string> _patientRegionNames;
        private readonly List<string> _patientExtraWords;
        private const char EmDash = '—';

        private ForbiddenPhraseScanner(
            List<string> allowedExactSentences,
            List<string> forbiddenPhrases,
            List<string> forbiddenPatterns,
            List<string> patientRegionNames,
            List<string> patientExtraWords)
        {
            _allowedExactSentences = allowedExactSentences;
            _forbiddenPhrases = forbiddenPhrases;
            _forbiddenPatterns = forbiddenPatterns;
            _patientRegionNames = patientRegionNames;
            _patientExtraWords = patientExtraWords;
        }

        public static ForbiddenPhraseScanner Parse(string forbiddenPhrasesJsonText)
        {
            var root = JsonValue.Parse(forbiddenPhrasesJsonText);

            List<string> ReadStringArray(JsonValue parent, string key)
            {
                var list = new List<string>();
                if (parent != null && parent.TryGet(key, out var arr) && arr.Kind == JsonKind.Array)
                {
                    foreach (var v in arr.AsArray()) list.Add(v.AsString());
                }
                return list;
            }

            root.TryGet("allowed_exact_sentences", out var allowed);
            var allowedList = new List<string>();
            if (allowed != null) foreach (var v in allowed.AsArray()) allowedList.Add(v.AsString());

            root.TryGet("forbidden_phrases", out var forbidden);
            var forbiddenList = new List<string>();
            if (forbidden != null) foreach (var v in forbidden.AsArray()) forbiddenList.Add(v.AsString());

            List<string> patterns = new List<string>();
            if (root.TryGet("forbidden_regex_phrases", out var regexBlock))
            {
                patterns = ReadStringArray(regexBlock, "patterns");
            }

            List<string> regionNames = new List<string>();
            List<string> extraWords = new List<string>();
            if (root.TryGet("patient_screen_additional_forbidden", out var patientBlock))
            {
                regionNames = ReadStringArray(patientBlock, "region_names");
                extraWords = ReadStringArray(patientBlock, "extra_words");
            }

            return new ForbiddenPhraseScanner(allowedList, forbiddenList, patterns, regionNames, extraWords);
        }

        /// <summary>Returns every violation found, empty if the text is clean. An exact match
        /// against an allowed sentence short-circuits every other check (SPEC 20: matched
        /// verbatim, not merely containing a flagged substring).</summary>
        public List<string> Scan(string text, bool patientScreen = false)
        {
            var violations = new List<string>();
            if (_allowedExactSentences.Contains(text)) return violations;

            string lowered = text.ToLowerInvariant();
            foreach (var phrase in _forbiddenPhrases)
            {
                if (lowered.Contains(phrase.ToLowerInvariant()))
                {
                    violations.Add($"forbidden phrase '{phrase}'");
                }
            }

            foreach (var pattern in _forbiddenPatterns)
            {
                var parts = pattern.ToLowerInvariant().Split('*');
                if (MatchesWildcardPattern(lowered, parts))
                {
                    violations.Add($"forbidden pattern '{pattern}'");
                }
            }

            if (text.IndexOf(EmDash) >= 0)
            {
                violations.Add("em dash character found");
            }

            if (ContainsEmoji(text))
            {
                violations.Add("emoji character found");
            }

            if (patientScreen)
            {
                foreach (var region in _patientRegionNames)
                {
                    if (ContainsWholeWord(lowered, region))
                    {
                        violations.Add($"patient-screen forbidden region name '{region}'");
                    }
                }
                foreach (var word in _patientExtraWords)
                {
                    if (ContainsWholeWord(lowered, word))
                    {
                        violations.Add($"patient-screen forbidden word '{word}'");
                    }
                }
            }

            return violations;
        }

        /// <summary>Whole-word match, not substring containment -- mirrors
        /// analysis/cv_analysis/language_scan.py's _contains_whole_word exactly. Real bug
        /// found 2026-12-09 (DECISIONS.md "Step 13 merge"): short region codes like "BR" and
        /// words like "age" are substrings of entirely innocent words ("break", "message"),
        /// so a naive Contains check flagged ordinary patient-facing sentences as forbidden.
        /// `\b` treats the hyphen in names like "Upper-left" as a non-word character, so the
        /// whole hyphenated name still anchors correctly at both ends without extra handling.
        ///
        /// A punctuation-only needle (e.g. "%") has no `\w` character at all, so `\b` never
        /// anchors meaningfully around it (there is no word/non-word transition to find at
        /// the end of a string right after a symbol) -- a second real bug found while fixing
        /// the first: the word-boundary fix alone made "72%" stop matching "%". Falls back
        /// to plain substring containment for exactly that case, which carries no
        /// false-positive risk for a bare symbol.</summary>
        private static bool ContainsWholeWord(string haystackLower, string needle)
        {
            string needleLower = needle.ToLowerInvariant();
            if (!Regex.IsMatch(needleLower, @"\w"))
            {
                return haystackLower.Contains(needleLower);
            }
            string pattern = @"\b" + Regex.Escape(needleLower) + @"\b";
            return Regex.IsMatch(haystackLower, pattern);
        }

        private static bool MatchesWildcardPattern(string haystack, string[] parts)
        {
            // parts come from splitting on '*': "age *years" -> ["age ", "years"].
            // Every part must appear in haystack, in order, each starting after the end of
            // the previous match (mirrors Python's re.escape(...).replace("\\*", ".*")).
            int cursor = 0;
            foreach (var part in parts)
            {
                if (part.Length == 0) continue;
                int found = haystack.IndexOf(part, cursor, StringComparison.Ordinal);
                if (found < 0) return false;
                cursor = found + part.Length;
            }
            return true;
        }

        private static readonly (int lo, int hi)[] EmojiRanges =
        {
            (0x1F300, 0x1FAFF),
            (0x2600, 0x27BF),
            (0x2190, 0x21FF),
            (0xFE00, 0xFE0F),
            (0x1F1E6, 0x1F1FF),
        };

        private static bool ContainsEmoji(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                int code = char.ConvertToUtf32(text, i);
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
                if (EmojiRanges.Any(r => code >= r.lo && code <= r.hi)) return true;
            }
            return false;
        }
    }
}
