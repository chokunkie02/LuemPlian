using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
static class Eval
{
    // types a word key by key, then a space; returns how many letters were needed (0 = never called wrong)
    static int Type(Engine e, string w, bool thaiNow) { for (int i = 1; i <= w.Length; i++) if (e.Wrong(w.Substring(0, i), thaiNow, false)) return i; return e.Wrong(w, thaiNow, true) ? w.Length + 1 : 0; }
    static void Run(Engine e, string name, IEnumerable<string> words, bool wordsThai, int min)
    {
        var l = words.Where(w => w.Length >= min).ToList(); var bad = new List<string>(); int hit = 0; double at = 0;
        foreach (var w in l) { if (Type(e, w, wordsThai) > 0) bad.Add(w); int k = Type(e, Engine.Convert(w, !wordsThai), !wordsThai); if (k > 0) { hit++; at += k; } }
        Console.WriteLine("{0}: {1} words | typed right but swapped: {2} ({3:0.00}%) | typed wrong and caught: {4:0.0}%, after {5:0.0} keys", name, l.Count, bad.Count, 100.0 * bad.Count / l.Count, 100.0 * hit / l.Count, at / Math.Max(1, hit));
        if (bad.Count > 0) Console.WriteLine("    " + string.Join(" ", bad.Where((x, i) => i % Math.Max(1, bad.Count / 25) == 0).Select(x => x + ">" + Engine.Convert(x, !wordsThai))));
    }
    static void Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; var e = Engine.Load(a[0]); Console.WriteLine("th {0} en {1}", e.Th.Count, e.En.Count);
        foreach (var f in a.Skip(1)) { var p = f.Split('='); Run(e, p[0], File.ReadAllLines(p[2], Encoding.UTF8).Select(x => x.Split('\t', ',')[0].Trim()).Where(x => x != ""), p[1] == "th", 3); }
        var rnd = new Random(1); var T = File.ReadAllLines(a.Last().Split('=')[2]).Take(3000).ToArray(); var N = File.ReadAllLines(a[a.Length - 2].Split('=')[2]).Where(x => x.Length > 3).ToArray(); int bad = 0, ok = 0, at = 0; var show = new List<string>();
        for (int i = 0; i < 5000; i++) { string s = ""; for (int j = 0; j < 4; j++) s += T[rnd.Next(T.Length)]; for (int k = 6; k <= s.Length; k++) if (e.WrongTail(s.Substring(0, k), true, 0) > 0) { bad++; show.Add(s.Substring(0, k)); break; } }
        for (int i = 0; i < 5000; i++) { string h = T[rnd.Next(T.Length)] + T[rnd.Next(T.Length)], s = h + Engine.Convert(N[rnd.Next(N.Length)], true); for (int k = 6; k <= s.Length; k++) { int x = e.WrongTail(s.Substring(0, k), true, 0); if (x > 0) { ok++; if (x == h.Length) at++; break; } } }
        Console.WriteLine("Mixed: pure Thai of 4 words cut wrongly {0:0.00}% | Thai + mistyped English caught {1:0.0}%, at the exact place {2:0.0}%  {3}", bad / 50.0, ok / 50.0, at / 50.0, string.Join(" ", show.Take(8)));
        { string s = "สวัสดีนายกพฟเนทืฟสส"; for (int k = 6; k <= s.Length; k++) { int x = e.WrongTail(s.Substring(0, k), true, 0); if (x > 0) { Console.WriteLine("example: at key {0} '{1}' + '{2}' -> {3}", k, s.Substring(0, x), s.Substring(x, k - x), Engine.Convert(s.Substring(x), false)); break; } } }
        foreach (var w in new[] { "oki^F9t", "okidragon", "-okf", "สวัสดีนายกพฟเนทืฟสส", "สวัสดีนายแผน", "้ำสสน", "goodl;ylfu" }) { bool th = w[0] > 127; int c = e.HandCut(w, th); Console.WriteLine("by hand: {0} -> {1}{2}", w, w.Substring(0, c), Engine.Convert(w.Substring(c), !th)); }
        foreach (var w in new[] { "l;ylfu", "l;ylfu8iy[", "ไำพำสสน", "้ำสสน", "git", "akdglf", "oki^F9t" }) { bool th = w[0] > 127; int k = Type(e, w, th); Console.WriteLine("{0} -> {1} at {2}", w, Engine.Convert(w, !th), k); }
    }
}
