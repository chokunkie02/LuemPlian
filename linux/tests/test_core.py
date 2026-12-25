# Checks the engine against the results of the Windows version, and plays whole typing sessions
# through Typist as a fake text box. Run: python3 tests/test_core.py  (needs no IBus)
import os, sys, random
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
from luemplian.core import Engine, Typist, convert

DATA = os.path.join(HERE, "..", "data")
USER = os.path.join(HERE, "_user")
os.makedirs(USER, exist_ok=True)
for f in ("my-thai.txt", "my-english.txt"):
    p = os.path.join(USER, f)
    if os.path.exists(p):
        os.remove(p)
e = Engine(DATA, USER)
fails = []


def check(name, got, want):
    ok = got == want
    print(("ok   " if ok else "FAIL ") + name + ": " + repr(got) + ("" if ok else "  want " + repr(want)))
    if not ok:
        fails.append(name)


class Box:
    """A text box: applies Typist's actions the way the IBus engine will."""
    def __init__(self, thai=False):
        self.t = Typist(e); self.t.thai = thai; self.t.clear(); self.text = ""

    def apply(self, acts):
        for a in acts:
            if a[0] == "type":
                self.text += a[1]
            else:
                _, n, to, _ = a
                self.text = self.text[:len(self.text) - n] + to

    def keys(self, s):
        for c in s:
            self.apply(self.t.char(c))
        return self

    def back(self, n):
        for _ in range(n):
            self.t.backspace(); self.text = self.text[:-1]
        return self

    def hand(self):
        self.apply(self.t.manual()); return self


def typed(keys, thai=False):
    return Box(thai).keys(keys).text


# the same cases as the Windows live test
check("thai typed in english", typed("l;ylfu8iy["), "สวัสดีครับ")
check("english typed in thai", typed("hello world", True), "hello world")
check("english left alone", typed("hello world good morning"), "hello world good morning")
check("thai left alone", typed("l;ylfu8iy[", True), "สวัสดีครับ")
b = Box(True).keys("l;ylfuokpdragonball"); check("nothing changes in the middle of a run", b.text, "สวัสดีนาย" + convert("dragonball", True))
check("by hand it still swaps only the end", b.hand().text, "สวัสดีนายdragonball")
check("naruto by itself", typed("oki^F9t"), "นารูโตะ")
b = Box().keys("good git").hand(); check("by hand: only the last word", b.text, "good เระ")
b = Box().keys("l;ylfu").hand(); check("undo an auto swap", b.text, "l;ylfu")
check("whole run though ok is a word", typed("ok-okf"), "นาขนาด")
b = Box(True).keys("l;ylfuokp"); check("typed in thai, english on the screen as it should", b.text, "สวัสดีนาย")
# memory: teach a word, then it swaps by itself
b = Box().keys("gml"); before = b.text
b.hand(); e.remember(b.t.last_to, b.t.run_thai)
check("taught word swaps next time", typed("gml"), "เทส")
check("before teaching it stayed", before, "gml")
check("hand swap gave", b.text, "เทส")
# a remembered English word must not break the Thai words that start with the same keys
for w in ("mew", "gpu", "mega"):
    e.remember(w, False)
for w in ("ทำไม", "ทำไมไม่ได้", "ทำไงดี", "ทำเฟสถัดไป", "เยี่ยม"):
    check("left alone though mew/gpu/mega are remembered", typed(convert(w, False), True), w)
check("the remembered word still swaps, at the space", typed("mew gpu ", True), "mew gpu ")
# carrying on inside a word is no new word: deleted back into "กระ", then typed on
b = Box(True).keys(convert("กระ ทำ", False)).back(3).keys(convert("งหยิบ", False)); check("typing on inside a word", b.text, "กระงหยิบ")
b.keys(" hello"); check("guessing is back after a space", b.text, "กระงหยิบ hello")
b = Box().keys("good ").back(5).back(1).keys("l;ylfu"); check("Thai in the English layout is still caught after deleting", b.text, "สวัสดี")

# the engine over whole word lists, against the Windows numbers
def type_word(w, thai_now):
    for i in range(1, len(w) + 1):
        if e.wrong(w[:i], thai_now, False):
            return i
    return len(w) + 1 if e.wrong(w, thai_now, True) else 0


def run(name, path, thai, limit_win):
    words = [l.split("\t")[0].split(",")[0].strip() for l in open(path, encoding="utf-8")]
    words = [w for w in words if len(w) >= 3]
    bad = sum(1 for w in words if type_word(w, thai) > 0)
    hit = sum(1 for w in words if type_word(convert(w, not thai), not thai) > 0)
    print("%s: %d words | right but swapped %.2f%% (Windows %s) | wrong and caught %.1f%%" % (name, len(words), 100.0 * bad / len(words), limit_win, 100.0 * hit / len(words)))
    return 100.0 * bad / len(words)

lists = sys.argv[1:]   # optional: thai-common.txt english-test.txt
if len(lists) == 2:
    if run("Thai common", lists[0], True, "0.21%") > 0.3: fails.append("thai rate")
    if run("English", lists[1], False, "0.75%") > 1.0: fails.append("english rate")

print("\nALL PASSED" if not fails else "\nFAILED: " + ", ".join(fails))
sys.exit(1 if fails else 0)
