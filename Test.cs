// Checks Engine.cs with remembered words. Build and run from this folder:
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /utf8output Test.cs Engine.cs && Test.exe data
using System; using System.IO; using System.Text;
static class Test
{
    static int bad;
    static void Check(string name, bool ok) { if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "FAIL ") + name); }
    // what the app does by itself while a word is typed key by key: the text it would swap, or ""
    static string Auto(Engine e, string s, bool thai, bool space)
    {
        for (int i = 1; i <= Math.Min(s.Length, Engine.Max); i++) if (e.Wrong(s.Substring(0, i), thai, false)) return s.Substring(0, i);
        return space && e.Wrong(s, thai, true) ? s + " " : "";
    }
    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; string dir = Path.Combine(Path.GetTempPath(), "luemplian-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in new[] { "thai.txt", "english.txt", "extra-english.txt" }) File.Copy(Path.Combine(a[0], f), Path.Combine(dir, f));
            File.WriteAllText(Path.Combine(dir, "my-english.txt"), "mew\r\ngpu\r\nmega\r\n"); File.WriteAllText(Path.Combine(dir, "my-thai.txt"), "เทส\r\n"); var e = Engine.Load(dir);
            foreach (var w in new[] { "ทำไม", "ทำไมไม่ได้", "ทำไงดี", "ทำเฟสถัดไป", "เยี่ยม" }) Check(w + " is left alone", Auto(e, w, true, true) == "");
            foreach (var w in new[] { "mew", "gpu", "mega" }) Check(w + " typed in Thai still swaps", Auto(e, Engine.Convert(w, true), true, true) != "");
            Check("a remembered Thai word swaps", Auto(e, "gml", false, false) == "gml");
            Check("สวัสดี typed in English swaps", Auto(e, "l;ylfu", false, false) != ""); Check("hello typed in Thai swaps", Auto(e, "้ำสสน", true, false) != "");
            string run = "สวัสดีนาย" + Engine.Convert("dragonball", true); Check("by hand only the wrong end swaps", e.HandCut(run, true) == "สวัสดีนาย".Length);
        }
        finally { Directory.Delete(dir, true); }
        Console.WriteLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); return bad;
    }
}
