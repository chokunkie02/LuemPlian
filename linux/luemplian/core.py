# ลืมเปลี่ยน (LuemPlian): the guessing logic and the typing state, with no IBus or OS calls,
# so both can be tested anywhere. Ported 1:1 from Engine.cs / App.cs of the Windows version.
import bisect, os

MIN, MAX = 3, 8
PUNCT = ".,;:!?'\"()"
EN_KEYS = "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?"
TH_KEYS = "_ๅ/-ภถุึคตจขชๆไำพะัีรนยบลฃฟหกดเ้่าสวงผปแอิืทมใฝ%+๑๒๓๔ู฿๕๖๗๘๙๐\"ฎฑธํ๊ณฯญฐ,ฅฤฆฏโฌ็๋ษศซ.()ฉฮฺ์?ฒฬฦ"
assert len(EN_KEYS) == len(TH_KEYS)
TO_TH = dict(zip(EN_KEYS, TH_KEYS))
TO_EN = dict(zip(TH_KEYS, EN_KEYS))


def convert(s, to_thai):
    m = TO_TH if to_thai else TO_EN
    return "".join(m.get(c, c) for c in s)


def is_mark(c):
    return c == "ั" or "ิ" <= c <= "ฺ" or "็" <= c <= "๎"


class Words:
    """A word list that answers "is this a word" and "does some word start with this"."""

    def __init__(self, words, min_len=2):
        self.sorted = sorted({w.strip().lower() for w in words if len(w.strip()) >= min_len})

    def __len__(self):
        return len(self.sorted)

    def has(self, s):
        i = bisect.bisect_left(self.sorted, s)
        return i < len(self.sorted) and self.sorted[i] == s

    def starts(self, s):
        i = bisect.bisect_left(self.sorted, s)
        return i < len(self.sorted) and self.sorted[i].startswith(s)


def _lines(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as f:
        return f.read().splitlines()


class Engine:
    def __init__(self, data_dir, user_dir):
        self.user_dir = user_dir
        self.th = Words(w for w in _lines(os.path.join(data_dir, "thai.txt")) if w and all("ก" <= c <= "๎" for c in w))
        en = _lines(os.path.join(data_dir, "english.txt")) + _lines(os.path.join(data_dir, "extra-english.txt"))
        self.en = Words(w.split("/")[0] for w in en if all(ord(c) < 128 and (c.isalpha() or c in "'-") for c in w.split("/")[0]))
        self.load_user()

    def load_user(self):
        self.uth = Words(_lines(os.path.join(self.user_dir, "my-thai.txt")))
        self.uen = Words(_lines(os.path.join(self.user_dir, "my-english.txt")))

    def remember(self, word, thai):
        word = word.strip(" .,;:!?\"()").lower()
        if len(word) < 2 or (self.uth if thai else self.uen).has(word):
            return
        os.makedirs(self.user_dir, exist_ok=True)
        path = os.path.join(self.user_dir, "my-thai.txt" if thai else "my-english.txt")
        lead = ""
        if os.path.exists(path):
            with open(path, encoding="utf-8") as f:
                old = f.read()
            lead = "\n" if old and not old.endswith("\n") else ""
        with open(path, "a", encoding="utf-8") as f:
            f.write(lead + word + "\n")
        self.load_user()

    def _th_has(self, p):
        return self.th.has(p) or self.uth.has(p)

    def _th_starts(self, p):
        return self.th.starts(p) or self.uth.starts(p)

    # how well a string fits Thai / English: 0 not at all, 1 could still become a word, 2 whole word(s)
    def fit_th(self, s):
        if not s or is_mark(s[0]):
            return 0
        n = len(s); at = [False] * (n + 1); at[0] = True; opened = False
        for i in range(n):
            if not at[i] or (i > 0 and is_mark(s[i])):   # a piece can't open with a mark that hangs on the letter before
                continue
            for j in range(i + 2, n + 1):
                p = s[i:j]
                if self._th_has(p):
                    at[j] = True
                if not self._th_starts(p):
                    break
            if self._th_starts(s[i:]):
                opened = True
        return 2 if at[n] else 1 if opened else 0

    # Thai made only of two-letter scraps is weak evidence: many English names turn into that
    def long_word(self, s):
        for i in range(len(s)):
            for j in range(i + 3, len(s) + 1):
                if self._th_has(s[i:j]):
                    return i == 0 or not is_mark(s[i])
        return False

    def fit_en(self, s):
        s = s.lower(); t = s.rstrip(PUNCT).lstrip("(\"'")
        if not t:
            return 0
        if self.en.has(t) or self.uen.has(t):
            return 2
        return 1 if len(s) == len(s.rstrip(PUNCT)) and (self.en.starts(t) or self.uen.starts(t)) else 0

    # typed = what is on the screen; ended = a space followed. True when it was meant in the other language.
    def wrong(self, typed, thai_now, ended):
        if len(typed) < MIN:
            return False
        other = convert(typed, not thai_now); key = other.lower(); cur = typed.lower()
        if (self.uth if thai_now else self.uen).has(cur):
            return False                                   # you said this one is right
        now = self.fit_th(typed) if thai_now else self.fit_en(typed)
        if (self.uen if thai_now else self.uth).has(key) and (now < 2 if ended else now == 0):
            return True                                    # you taught it this one; while typing, not if it may still
                                                           # become a word here ("ทำไ" is mew, but also ทำไม)
        if now > 0 and not (ended and now == 1):
            return False
        alt = self.fit_en(other) if thai_now else self.fit_th(other)
        if ended:
            return (alt == 2 and now == 0) or (alt == 2 and len(typed) >= 4)
        if len(typed) > MAX or typed.isdigit():
            return False
        if not thai_now and len(typed) >= 4 and alt == 2 and typed.find("^") > 0:
            return True                                    # nobody has ^ inside an English word, it is ู
        if len(typed) >= 4:
            return alt > 0 and (thai_now or (alt == 1 and self.th.starts(other)) or self.long_word(other))
        return alt == 2

    # places where everything before is whole Thai words
    def thai_cuts(self, s):
        at = [False] * (len(s) + 1); at[0] = True
        for i in range(len(s)):
            if at[i] and not (i > 0 and is_mark(s[i])):
                for j in range(i + 2, len(s) + 1):
                    p = s[i:j]
                    if self._th_has(p):
                        at[j] = True
                    if not self._th_starts(p):
                        break
        return at

    # a right beginning with a wrong end ("สวัสดีนาย" + "กพฟเ" = drag): where the wrong part starts, or -1.
    # Only used for a swap by hand: the app never changes the middle of a run by itself.
    def wrong_tail(self, s, thai_now):
        if (self.fit_th(s) if thai_now else self.fit_en(s)) > 0:
            return -1
        cuts = self.thai_cuts(s) if thai_now else None
        for i in range(2, len(s) - 1):
            if thai_now:
                if not cuts[i]:
                    continue
            elif not (self.en.has(s[:i].lower()) or self.uen.has(s[:i].lower())):
                continue
            tail = s[i:]; o = convert(tail, not thai_now)
            if len(tail) < 4 or tail.isdigit():
                continue
            if thai_now:
                if self.fit_en(o) > 0 and self.fit_th(tail) == 0:
                    return i
            elif i >= 3 and self.fit_th(o) > 0 and self.long_word(o) and self.fit_en(tail) == 0:
                return i
        return -1

    # Shift+Backspace: where to swap from. The whole run, unless a real beginning is clearly there.
    def hand_cut(self, s, thai_now):
        whole = convert(s, not thai_now)
        if (self.fit_en(whole) if thai_now else self.fit_th(whole)) > 0:
            return 0
        at = self.wrong_tail(s, thai_now)
        if at >= 4:
            return at
        if not thai_now:
            return 0
        cuts = self.thai_cuts(s)
        for i in range(4, len(s) - 3):
            if cuts[i] and self.fit_en(convert(s[i:i + 4], False)) > 0:   # a misspelt end still starts like a word
                return i
        for i in range(len(s) - 2, 3, -1):
            if cuts[i] and self.fit_th(s[:i]) == 2:
                return i
        return 0


class Typist:
    """What is being typed and what to do about it. Feed it keys; it returns actions:
    ("type", text) to commit, ("swap", delete_count, text, to_thai) to replace the end of the run."""

    def __init__(self, engine):
        self.e = engine
        self.thai = False          # the language the engine types in now
        self.auto = True
        self.clear()

    def clear(self):
        self.run = ""; self.run_thai = self.thai; self.decided = self.editing = False
        self.mid = False           # typing goes on inside a Thai word, so there is no word start to judge by
        self.last_from = self.last_to = ""; self.last_swap_manual = False

    def toggle(self):
        self.thai = not self.thai; self.clear()

    def char(self, ch_us):
        """A printable key, as the US layout gives it. Returns the actions."""
        ch = convert(ch_us, True) if self.thai else ch_us
        if ch == " ":
            if not self.run or self.run.endswith(" "):
                self.clear(); return [("type", " ")]
            if self._guessing() and self.e.wrong(self.run, self.run_thai, True):
                return [self._swap(0, " ", False)]
            self.run += " "
            return [("type", " ")]
        if self.run.endswith(" "):
            self.clear()
        if not self.run:
            self.run_thai = self.thai
        self.run += ch
        acts = [("type", ch)]
        if len(self.run) > 200:
            self.clear(); self.mid = True; return acts
        if self._guessing() and len(self.run) <= MAX and self.e.wrong(self.run, self.run_thai, False):
            acts.append(self._swap(0, "", False))
        return acts

    def _guessing(self):
        return self.auto and not self.decided and not self.editing and not (self.mid and self.run_thai)

    def backspace(self):
        if not self.run:
            self.mid = True                          # deleted back into what was there before
            return
        self.run = self.run[:-1]; self.editing = True
        if not self.run:
            mid = self.mid; self.clear(); self.mid = mid

    def manual(self):
        """Shift+Backspace. Returns the actions (empty when there is nothing to swap)."""
        if not self.run:
            return []
        body = self.run.rstrip(" ")
        at = 0 if (self.decided or self.editing) else self.e.hand_cut(body, self.run_thai)
        return [self._swap(at, "", True)]

    def _swap(self, at, tail, manual):
        part = self.run[at:]                     # what is replaced; the part before it stays
        to_thai = not self.run_thai
        frm = part + tail                        # the tail (a space) has not been typed yet
        to = convert(frm, to_thai)
        self.run = to; self.run_thai = self.thai = to_thai
        self.decided = True
        self.last_from, self.last_to, self.last_swap_manual = frm.strip(), to.strip(), manual
        return ("swap", len(part), to, to_thai)
