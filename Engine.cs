// Guessing which language a run of keys was meant in. No Windows calls here, so it can be measured on its own.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;

// a word list that answers "is this a word" and "does some word start with this"
class Words
{
    readonly string[] sorted;   // one sorted list does both jobs, to keep memory small
    public int Count { get { return sorted.Length; } }
    public Words(IEnumerable<string> list, int min)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in list) { var t = w.Trim().ToLowerInvariant(); if (t.Length >= min) set.Add(t); }
        sorted = set.ToArray(); Array.Sort(sorted, StringComparer.Ordinal);
    }
    public bool Has(string s) { return Array.BinarySearch(sorted, s, StringComparer.Ordinal) >= 0; }
    public bool Starts(string s)
    {
        int i = Array.BinarySearch(sorted, s, StringComparer.Ordinal); if (i >= 0) return true;
        i = ~i; return i < sorted.Length && sorted[i].StartsWith(s, StringComparison.Ordinal);
    }
}

class Engine
{
    public Words Th, En, UserTh, UserEn;
    public const int Min = 3, Max = 8;
    static readonly char[] Punct = ".,;:!?'\"()".ToCharArray();
    // the US and Thai Kedmanee keyboards, key by key
    const string EnKeys = "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?";
    const string ThKeys = "_ๅ/-ภถุึคตจขชๆไำพะัีรนยบลฃฟหกดเ้่าสวงผปแอิืทมใฝ%+๑๒๓๔ู฿๕๖๗๘๙๐\"ฎฑธํ๊ณฯญฐ,ฅฤฆฏโฌ็๋ษศซ.()ฉฮฺ์?ฒฬฦ";
    static readonly Dictionary<char, char> ToTh = Map(EnKeys, ThKeys), ToEn = Map(ThKeys, EnKeys);
    static Dictionary<char, char> Map(string a, string b)
    {
        if (a.Length != b.Length) throw new Exception("keyboard tables differ: " + a.Length + "/" + b.Length);
        var d = new Dictionary<char, char>(); for (int i = 0; i < a.Length; i++) d[a[i]] = b[i]; return d;
    }
    public static string Convert(string s, bool toThai)
    {
        var m = toThai ? ToTh : ToEn; var r = new StringBuilder();
        foreach (char c in s) { char o; r.Append(m.TryGetValue(c, out o) ? o : c); }
        return r.ToString();
    }

    static bool IsMark(char c) { return c == 'ั' || (c >= 'ิ' && c <= 'ฺ') || (c >= '็' && c <= '๎'); }
    // how well a string fits Thai / English: 0 not at all, 1 could still become a word, 2 whole word(s)
    public int FitTh(string s)
    {
        if (s == "" || IsMark(s[0])) return 0;
        int n = s.Length; var at = new bool[n + 1]; at[0] = true; bool open = false;   // a split may not open a piece with a vowel or tone mark that hangs on the letter before
        for (int i = 0; i < n; i++)
        {
            if (!at[i] || i > 0 && IsMark(s[i])) continue;
            for (int j = i + 2; j <= n; j++)
            {
                string p = s.Substring(i, j - i);
                if (Th.Has(p) || UserTh.Has(p)) at[j] = true;
                if (!Th.Starts(p) && !UserTh.Starts(p)) break;
            }
            string rest = s.Substring(i);
            if (Th.Starts(rest) || UserTh.Starts(rest)) open = true;
        }
        return at[n] ? 2 : open ? 1 : 0;
    }
    // Thai made only of two-letter scraps is weak evidence: many English names turn into that
    bool LongWord(string s) { for (int i = 0; i < s.Length; i++) for (int j = i + 3; j <= s.Length; j++) if (Th.Has(s.Substring(i, j - i)) || UserTh.Has(s.Substring(i, j - i))) return i == 0 || !IsMark(s[i]); return false; }
    public int FitEn(string s)
    {
        s = s.ToLowerInvariant(); string t = s.TrimEnd(Punct).TrimStart('(', '"', '\'');
        if (t == "") return 0;
        if (En.Has(t) || UserEn.Has(t)) return 2;
        return s.Length - s.TrimEnd(Punct).Length == 0 && (En.Starts(t) || UserEn.Starts(t)) ? 1 : 0;
    }

    // typed = what is on the screen. ended = a space followed. True when it was meant in the other language.
    public bool Wrong(string typed, bool thaiNow, bool ended)
    {
        if (typed.Length < Min) return false;
        string other = Convert(typed, !thaiNow), key = other.ToLowerInvariant(), cur = typed.ToLowerInvariant();
        bool mine = thaiNow ? UserTh.Has(cur) : UserEn.Has(cur); if (mine) return false;         // you said this one is right
        int now = thaiNow ? FitTh(typed) : FitEn(typed);
        if ((thaiNow ? UserEn.Has(key) : UserTh.Has(key)) && (ended ? now < 2 : now == 0)) return true;   // you taught it this one; while typing, not if it may still become a word here ("ทำไ" is mew, but also ทำไม)
        if (now > 0 && !(ended && now == 1)) return false;
        int alt = thaiNow ? FitEn(other) : FitTh(other);
        if (ended) return alt == 2 && now == 0 || alt == 2 && typed.Length >= 4;
        if (typed.Length > Max || typed.All(char.IsDigit)) return false;
        if (!thaiNow && typed.Length >= 4 && alt == 2 && typed.IndexOf('^') > 0) return true;   // nobody has ^ inside an English word, it is ู
        return typed.Length >= 4 ? alt > 0 && (thaiNow || alt == 1 && Th.Starts(other) || LongWord(other)) : alt == 2;
    }

    // places where everything before is whole Thai words
    bool[] ThaiCuts(string s)
    {
        var at = new bool[s.Length + 1]; at[0] = true;
        for (int i = 0; i < s.Length; i++)
            if (at[i] && !(i > 0 && IsMark(s[i])))
                for (int j = i + 2; j <= s.Length; j++) { string p = s.Substring(i, j - i); if (Th.Has(p) || UserTh.Has(p)) at[j] = true; if (!Th.Starts(p) && !UserTh.Starts(p)) break; }
        return at;
    }
    // a right beginning with a wrong end ("สวัสดีนาย" + "กพฟเ" = drag): where the wrong part starts, or -1.
    // Only used for a swap by hand: the app never changes the middle of a run by itself.
    public int WrongTail(string s, bool thaiNow)
    {
        if ((thaiNow ? FitTh(s) : FitEn(s)) > 0) return -1;
        var cuts = thaiNow ? ThaiCuts(s) : null;
        for (int i = 2; i <= s.Length - 2; i++)
        {
            if (thaiNow ? !cuts[i] : !(En.Has(s.Substring(0, i).ToLowerInvariant()) || UserEn.Has(s.Substring(0, i).ToLowerInvariant()))) continue;
            string tail = s.Substring(i), o = Convert(tail, !thaiNow);
            if (tail.Length < 4 || tail.All(char.IsDigit)) continue;
            if (thaiNow ? FitEn(o) > 0 && FitTh(tail) == 0 : i >= 3 && FitTh(o) > 0 && LongWord(o) && FitEn(tail) == 0) return i;
        }
        return -1;
    }
    // Shift+Backspace: where to swap from. The whole run, unless a real beginning is clearly there:
    // "oki^F9t" is all นารูโตะ, although "ok" is a word.
    public int HandCut(string s, bool thaiNow)
    {
        string all = Convert(s, !thaiNow); if ((thaiNow ? FitEn(all) : FitTh(all)) > 0) return 0;
        int at = WrongTail(s, thaiNow); if (at >= 4) return at;
        if (!thaiNow) return 0;
        var cuts = ThaiCuts(s);
        for (int i = 4; i <= s.Length - 4; i++) if (cuts[i] && FitEn(Convert(s.Substring(i, 4), false)) > 0) return i;     // a misspelt end still starts like a word
        for (int i = s.Length - 2; i >= 4; i--) if (cuts[i] && FitTh(s.Substring(0, i)) == 2) return i;
        return 0;
    }

    public static Engine Load(string dir)
    {
        var e = new Engine();
        e.Th = new Words(Lines(Path.Combine(dir, "thai.txt")).Where(w => w.All(c => c >= 'ก' && c <= '๎')), 2);
        e.En = new Words(Lines(Path.Combine(dir, "english.txt")).Concat(Lines(Path.Combine(dir, "extra-english.txt"))).Select(w => w.Split('/')[0]).Where(w => w.All(c => c < 128 && (char.IsLetter(c) || c == '\'' || c == '-'))), 2);
        e.LoadUser(dir); return e;
    }
    public void LoadUser(string dir) { UserTh = new Words(Lines(Path.Combine(dir, "my-thai.txt")), 2); UserEn = new Words(Lines(Path.Combine(dir, "my-english.txt")), 2); }
    static IEnumerable<string> Lines(string f) { return File.Exists(f) ? File.ReadAllLines(f, Encoding.UTF8) : new string[0]; }
}
