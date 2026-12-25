using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Labs.Common
{
    /// <summary>
    /// Localization RU/EN. The source text in code is Russian; when English is selected
    /// every UI label is translated: exact phrases first, then fragments (for strings with numbers).
    /// Language: PlayerPrefs "lang", command line "-lang en|ru", or the RU/EN button in the top bar.
    /// </summary>
    public static class Loc
    {
        public static bool En { get; private set; }
        public static event Action Changed;
        static Dictionary<string, string> exact;
        static List<KeyValuePair<string, string>> frags;
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>(2048);
        static bool inited;

        public static void Init()
        {
            if (inited) return;
            inited = true;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-lang");
            if (i >= 0 && i + 1 < args.Length) En = args[i + 1].ToLowerInvariant().StartsWith("en");
            else if (LabShell.AutoBench) En = false;
            else En = PlayerPrefs.GetString("lang", "ru") == "en";
            Build();
        }

        static void Build()
        {
            exact = new Dictionary<string, string>(4096);
            var list = new List<KeyValuePair<string, string>>(4096);
            void Add(string[] pairs)
            {
                for (int k = 0; k + 1 < pairs.Length; k += 2)
                {
                    exact[pairs[k]] = pairs[k + 1];
                    if (pairs[k].Trim().Length >= 2) list.Add(new KeyValuePair<string, string>(pairs[k], pairs[k + 1]));
                }
            }
            Add(LocData.Common); Add(LocData.Words); Add(extra.ToArray());
            list.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length)); // longest fragments first
            frags = list;
        }

        public static void Set(bool en)
        {
            Init();
            if (En == en) return;
            En = en;
            PlayerPrefs.SetString("lang", en ? "en" : "ru"); PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static readonly List<string> extra = new List<string>(1024);
        /// <summary>Register a RU/EN pair next to the place where it is used; returns the Russian source.</summary>
        public static string P(string ru, string en)
        {
            if (exact == null || !exact.ContainsKey(ru))
            {
                extra.Add(ru); extra.Add(en);
                if (exact != null) { Build(); cache.Clear(); }
            }
            return ru;
        }

        static bool HasCyr(string s)
        {
            for (int i = 0; i < s.Length; i++) { char c = s[i]; if (c >= 'Ѐ' && c <= 'ӿ') return true; }
            return false;
        }

        /// <summary>Translate a Russian UI string into the current language.</summary>
        public static string Tr(string s)
        {
            Init();
            if (!En || string.IsNullOrEmpty(s) || !HasCyr(s)) return s;
            if (exact.TryGetValue(s, out var e)) return e;
            if (cache.TryGetValue(s, out var c)) return c;
            var r = s;
            bool check = LabShell.HasArg("-loccheck");
            foreach (var kv in frags)
            {
                if (kv.Key.Length > r.Length) continue;
                if (r.IndexOf(kv.Key, StringComparison.Ordinal) < 0) continue;
                r = ReplaceWords(r, kv.Key, kv.Value);
                if (!HasCyr(r)) break;
            }
            if (check && HasCyr(r))
                try { System.IO.File.AppendAllText(System.IO.Path.Combine(LabShell.OutDir, "untranslated.txt"), r.Replace("\n", "\\n") + "\n"); } catch { }
            if (cache.Count > 4000) cache.Clear();
            cache[s] = r;
            return r;
        }

        static bool IsCyrLetter(char c) => (c >= '\u0400' && c <= '\u04FF');

        /// <summary>Replace only whole-word matches (a fragment must not be part of a longer Russian word).</summary>
        static string ReplaceWords(string s, string key, string val)
        {
            System.Text.StringBuilder sb = null;
            int start = 0, idx;
            while ((idx = s.IndexOf(key, start, StringComparison.Ordinal)) >= 0)
            {
                bool okL = idx == 0 || !IsCyrLetter(key[0]) || !IsCyrLetter(s[idx - 1]);
                int end = idx + key.Length;
                bool okR = end >= s.Length || !IsCyrLetter(key[key.Length - 1]) || !IsCyrLetter(s[end]);
                if (okL && okR)
                {
                    if (sb == null) sb = new System.Text.StringBuilder(s.Length + 16);
                    sb.Append(s, start, idx - start).Append(val);
                }
                else
                {
                    if (sb == null) sb = new System.Text.StringBuilder(s.Length + 16);
                    sb.Append(s, start, end - start);
                }
                start = end;
            }
            if (sb == null) return s;
            sb.Append(s, start, s.Length - start);
            return sb.ToString();
        }

        /// <summary>Choose between two strings inline: Loc.S("Русский", "English").</summary>
        public static string S(string ru, string en) { Init(); return En ? en : ru; }
    }

    /// <summary>Attached to every UI Text: keeps the Russian source and shows the translated text.</summary>
    [DisallowMultipleComponent]
    public class LocText : MonoBehaviour
    {
        Text t; string src, shown; bool upper;
        public void SetUpper() { upper = true; EnsureT(); if (t && src != null) t.text = src; shown = null; Apply(); }
        void Awake() { t = GetComponent<Text>(); }
        void EnsureT() { if (!t) t = GetComponent<Text>(); }
        void OnEnable() { Loc.Changed += Refresh; Apply(); }
        void OnDisable() { Loc.Changed -= Refresh; }
        void LateUpdate() { Apply(); }
        void Apply()
        {
            EnsureT();
            if (!t) return;
            var cur = t.text;
            if (ReferenceEquals(cur, shown)) return;   // nothing changed since the last translation
            src = cur;
            shown = Loc.Tr(cur);
            if (upper) shown = shown.ToUpperInvariant();
            if (!ReferenceEquals(shown, cur)) t.text = shown;
        }
        void Refresh()
        {
            if (!t || src == null) return;
            shown = Loc.Tr(src);
            if (upper) shown = shown.ToUpperInvariant();
            t.text = shown;
        }
    }
}
