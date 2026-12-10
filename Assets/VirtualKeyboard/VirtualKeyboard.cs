using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BilingualKeyboard
{
    public sealed class VirtualKeyboard : MonoBehaviour
    {
        [SerializeField] private TMP_InputField target;
        [SerializeField] private TextAsset lexicon;
        [SerializeField] private Font chineseFont;
        [SerializeField] private TMP_FontAsset bundledFont;
        [SerializeField] private GameObject[] layouts;
        [SerializeField] private Button[] tabs;
        [SerializeField] private TMP_Text compositionLabel;
        [SerializeField] private TMP_Text[] candidateLabels;
        [SerializeField] private UnityEvent<string> submitted = new UnityEvent<string>();

        private KeyboardLexicon words;
        private enum CandidateKind { Composition, Completion, Next }
        private CandidateKind candidateKind;
        private string defaultComposition;
        private string acceptedEnglishText;
        private int acceptedEnglishCaret;
        private string composition = "";
        private readonly List<string> candidates = new List<string>();
        private int candidateOffset;
        private bool english;
        private bool nine;
        private bool shift;
        private int alternate;
        private int symbolOrigin;
        private TMP_FontAsset fontFallback;
        private bool ownsFont;
        private Font systemFont;
        private bool originalSoftKeyboardSetting;
        private bool originalResetOnDeactivation;

        public UnityEvent<string> Submitted => submitted;
        public TMP_FontAsset DisplayFont => fontFallback;

        private void Awake()
        {
            words = new KeyboardLexicon(lexicon != null ? lexicon.text : "",
                LoadSupplement("ChineseBase"), LoadSupplement("EnglishBase"));
            fontFallback = chineseFont == null ? bundledFont : null;
            systemFont = chineseFont == null && fontFallback == null ? FindSystemFont() : null;
            Font source = chineseFont != null ? chineseFont : systemFont;
            if (source != null)
            {
                fontFallback = TMP_FontAsset.CreateFontAsset(source, 48, 6,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                ownsFont = fontFallback != null;
            }
            if (fontFallback != null)
                foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true)) label.font = fontFallback;
            compositionLabel.overflowMode = TextOverflowModes.Ellipsis;
            foreach (TMP_Text label in candidateLabels) label.overflowMode = TextOverflowModes.Ellipsis;

            TMP_InputField initialTarget = target;
            target = null;
            Bind(initialTarget);
            Refresh();
        }

        private static string LoadSupplement(string name)
        {
            TextAsset data = Resources.Load<TextAsset>("VirtualKeyboard/" + name);
            return data == null ? "" : data.text;
        }

        private static Font FindSystemFont()
        {
            string[] preferred = { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "SimSun" };
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string family in preferred)
                if (Array.IndexOf(installed, family) >= 0)
                    return Font.CreateDynamicFontFromOSFont(family, 48);
            return null;
        }

        public void Bind(TMP_InputField input)
        {
            if (target != input)
            {
                RestoreTarget();
                target = input;
                composition = "";
                acceptedEnglishText = null;
                if (target != null)
                {
                    originalSoftKeyboardSetting = target.shouldHideSoftKeyboard;
                    originalResetOnDeactivation = target.resetOnDeActivation;
                    target.shouldHideSoftKeyboard = true;
                    target.resetOnDeActivation = false;
                }
            }
            if (target != null && fontFallback != null && target.textComponent != null && target.textComponent.font != fontFallback)
            {
                originalInputFont = target.textComponent.font;
                target.textComponent.font = fontFallback;
            }
            if (words != null) Refresh();
        }

        private TMP_FontAsset originalInputFont;

        private void OnDestroy()
        {
            RestoreTarget();
            if (ownsFont) Destroy(fontFallback);
            if (systemFont != null) Destroy(systemFont);
        }

        private void RestoreTarget()
        {
            if (target != null)
            {
                target.shouldHideSoftKeyboard = originalSoftKeyboardSetting;
                target.resetOnDeActivation = originalResetOnDeactivation;
                if (fontFallback != null && target.textComponent != null && target.textComponent.font == fontFallback)
                    target.textComponent.font = originalInputFont;
            }
        }

        public void Press(string command)
        {
            if (words == null || string.IsNullOrEmpty(command)) return;
            if (command == "candidatePage")
            {
                candidateOffset = candidateOffset + candidateLabels.Length < candidates.Count
                    ? candidateOffset + candidateLabels.Length : 0;
                Refresh();
                return;
            }
            switch (command)
            {
                case "qwerty": ChangeLetters(false); break;
                case "nine": ChangeLetters(true); break;
                case "language":
                    Commit(); english = !english; shift = false; break;
                case "numbers": Commit(); alternate = 1; break;
                case "symbols": Commit(); symbolOrigin = alternate; alternate = 2; break;
                case "back": alternate = alternate == 2 ? symbolOrigin : 0; break;
                case "shift": shift = !shift; break;
                case "split":
                    if (composition.Length > 0 && !composition.EndsWith("'", StringComparison.Ordinal)) composition += "'";
                    break;
                case "delete":
                    if (composition.Length > 0) composition = composition.Substring(0, composition.Length - 1);
                    else Edit("", true);
                    break;
                case "space": if (composition.Length > 0) Commit(); else Edit(" "); break;
                case "enter":
                    Commit();
                    if (target != null && target.lineType == TMP_InputField.LineType.MultiLineNewline) Edit("\n");
                    else Submit();
                    break;
                case "done": Commit(); Submit(); break;
                default: HandleKey(command); break;
            }
            candidateOffset = 0;
            Refresh();
        }

        private void ChangeLetters(bool useNine)
        {
            if (nine != useNine) Commit();
            nine = useNine;
            alternate = 0;
        }

        private void HandleKey(string key)
        {
            if (key.StartsWith("pick:", StringComparison.Ordinal))
            {
                if (int.TryParse(key.Substring(5), out int index) && index >= 0 && index < candidateLabels.Length
                    && index + candidateOffset < candidates.Count)
                    PickCandidate(candidates[index + candidateOffset]);
                return;
            }
            if (key.StartsWith("t9:", StringComparison.Ordinal))
            {
                composition += key.Substring(3);
                return;
            }
            if (key.StartsWith("text:", StringComparison.Ordinal))
            {
                Commit();
                Edit(key.Substring(5));
                return;
            }
            if (key.Length != 1 || key[0] < 'a' || key[0] > 'z') return;
            if (!english) composition += key;
            else
            {
                Edit(shift ? key.ToUpperInvariant() : key);
                shift = false;
            }
        }

        private void PickCandidate(string choice)
        {
            if (candidateKind == CandidateKind.Composition)
            {
                Commit(choice);
                return;
            }

            if (!TryGetPredictionCaret(out string text, out int caret)) return;
            if (candidateKind == CandidateKind.Completion)
            {
                string prefix = EnglishPrefix();
                if (prefix.Length == 0 || !choice.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
                Edit(choice.Substring(prefix.Length));
            }
            else
            {
                string context = PredictionContext(english);
                var current = new List<string>();
                words.PredictNext(context, english, current);
                if (!current.Contains(choice)) return;
                Edit(english && caret > 0 && IsLatinLetter(text[caret - 1]) ? " " + choice : choice);
            }

            if (english && target != null)
            {
                acceptedEnglishText = target.text;
                acceptedEnglishCaret = target.selectionStringFocusPosition;
            }
        }

        private bool TryGetPredictionCaret(out string text, out int caret)
        {
            text = target == null ? "" : target.text;
            caret = target == null ? 0 : Mathf.Clamp(target.selectionStringFocusPosition, 0, text.Length);
            return target != null && !target.readOnly && target.inputType != TMP_InputField.InputType.Password
                && caret == target.selectionStringAnchorPosition;
        }

        private string EnglishPrefix()
        {
            if (!TryGetPredictionCaret(out string text, out int caret) || (caret < text.Length && IsLatinLetter(text[caret]))) return "";
            int start = caret;
            while (start > 0 && IsLatinLetter(text[start - 1])) start--;
            return text.Substring(start, caret - start);
        }

        private string PredictionContext(bool useEnglish)
        {
            if (!TryGetPredictionCaret(out string text, out int caret)) return "";
            if (useEnglish)
            {
                if (caret < text.Length && IsLatinLetter(text[caret])) return "";
                while (caret > 0 && text[caret - 1] == ' ') caret--;
                int start = caret;
                while (start > 0 && IsLatinLetter(text[start - 1])) start--;
                return text.Substring(start, caret - start);
            }

            int left = caret;
            while (left > 0 && caret - left < 4 && text[left - 1] >= '\u3400' && text[left - 1] <= '\u9FFF') left--;
            return text.Substring(left, caret - left);
        }

        private static bool IsLatinLetter(char letter)
        {
            return (letter >= 'a' && letter <= 'z') || (letter >= 'A' && letter <= 'Z');
        }

        private void Commit(string choice = null)
        {
            if (composition.Length == 0) return;
            string value = choice ?? defaultComposition ?? composition;
            if (english && nine && TryGetPredictionCaret(out string text, out int caret) &&
                caret > 0 && IsLatinLetter(text[caret - 1])) value = " " + value;
            Edit(value);
            composition = "";
            shift = false;
        }

        private void Edit(string insert, bool backspace = false)
        {
            if (target == null || target.readOnly) return;
            string current = target.text;
            int anchor = Mathf.Clamp(target.selectionStringAnchorPosition, 0, current.Length);
            int focus = Mathf.Clamp(target.selectionStringFocusPosition, 0, current.Length);
            int start = Math.Min(anchor, focus);
            int end = Math.Max(anchor, focus);
            if (backspace && start == end && start > 0)
            {
                int[] elements = StringInfo.ParseCombiningCharacters(current);
                int index = Array.BinarySearch(elements, start);
                start = elements[(index >= 0 ? index : ~index) - 1];
            }
            if (target.characterLimit > 0 && current.Length - (end - start) + insert.Length > target.characterLimit)
                return;

            string next = current.Substring(0, start) + insert + current.Substring(end);
            if (next == current) return;
            target.SetTextWithoutNotify(next);
            target.selectionStringAnchorPosition = target.selectionStringFocusPosition = start + insert.Length;
            target.ForceLabelUpdate();
            target.onValueChanged.Invoke(target.text);
        }

        private void Submit()
        {
            if (target != null) submitted.Invoke(target.text);
        }

        private void Refresh()
        {
            int layout = alternate == 0 ? (english ? 2 : 0) + (nine ? 1 : 0) : alternate + 3;
            for (int i = 0; i < layouts.Length; i++) layouts[i].SetActive(i == layout);

            for (int i = 0; i < tabs.Length; i++)
            {
                bool active = i == (alternate == 0 ? (nine ? 1 : 0) : alternate == 1 ? 2 : 3);
                tabs[i].image.color = active ? KeyboardPalette.Accent : KeyboardPalette.Soft;
                TMP_Text label = tabs[i].GetComponentInChildren<TMP_Text>();
                label.color = active ? Color.white : KeyboardPalette.Muted;
                if (i == 3) label.text = alternate == 0 ? (english ? "EN / 中" : "中 / EN") : "符号";
            }

            compositionLabel.text = alternate == 1 ? "数字输入" : alternate == 2 ? "常用标点与特殊字符"
                : composition.Length > 0 ? composition : english ? (shift ? "ABC" : "English") : "拼音输入";

            RefreshCandidates();
            if (candidateOffset >= candidates.Count) candidateOffset = 0;
            if (candidates.Count > candidateLabels.Length) compositionLabel.text += " ›";
            for (int i = 0; i < candidateLabels.Length; i++)
            {
                int index = i + candidateOffset;
                candidateLabels[i].transform.parent.gameObject.SetActive(index < candidates.Count);
                candidateLabels[i].text = index < candidates.Count ? candidates[index] : "";
            }
        }

        private void RefreshCandidates()
        {
            candidates.Clear();
            defaultComposition = null;
            if (alternate != 0) return;
            if (composition.Length > 0)
            {
                candidateKind = CandidateKind.Composition;
                defaultComposition = words.Find(composition, english, nine, shift, candidates);
                return;
            }

            string prefix = english && !nine ? EnglishPrefix() : "";
            bool accepted = TryGetPredictionCaret(out string text, out int caret)
                && text == acceptedEnglishText && caret == acceptedEnglishCaret;
            if (prefix.Length > 0 && !accepted)
            {
                candidateKind = CandidateKind.Completion;
                words.CompleteEnglish(prefix, candidates);
            }
            else
            {
                candidateKind = CandidateKind.Next;
                words.PredictNext(PredictionContext(english), english, candidates);
                if (candidates.Count > 0) compositionLabel.text = "联想";
            }
        }

        public void PressModeTab(string tab)
        {
            if (tab != "language" || alternate == 0) Press(tab);
            else if (alternate == 1) Press("symbols");
        }
    }

    public static class KeyboardPalette
    {
        public static readonly Color32 Paper = new Color32(247, 248, 242, 255);
        public static readonly Color32 Ink = new Color32(29, 48, 41, 255);
        public static readonly Color32 Muted = new Color32(83, 102, 93, 255);
        public static readonly Color32 Surface = new Color32(225, 232, 222, 255);
        public static readonly Color32 Soft = new Color32(237, 241, 233, 255);
        public static readonly Color32 Mint = new Color32(213, 233, 207, 255);
        public static readonly Color32 Accent = new Color32(36, 84, 63, 255);
    }
}
