# Checks the IBus part against a fake IBus (no Linux needed): python3 tests/fake_ibus_test.py tests/fakegi .
import sys, os
sys.path.insert(0, sys.argv[1]); sys.path.insert(0, sys.argv[2])
from gi.repository import IBus
import luemplian.ibus_engine as ie
asked=[]; ie.ask_remember=lambda f,t,th: asked.append((f,t))
M=IBus.ModifierType; fails=[]
class Box:
    def __init__(self, surround=True):
        self.e=ie.LuemPlianEngine(); self.e.do_set_capabilities(IBus.Capabilite.SURROUNDING_TEXT if surround else 0)
        self.e.do_focus_in(); self.text=""
    def press(self, kv, st=0):
        self.e.out=[]; eaten=self.e.do_process_key_event(kv, 0, st); self.e.do_process_key_event(kv, 0, st|M.RELEASE_MASK)
        for o in self.e.out:
            if o[0]=="commit": self.text+=o[1]
            elif o[0]=="delete": self.text=self.text[:len(self.text)-o[2]]
            elif o[0]=="fwd" and o[1]==IBus.KEY_BackSpace and not o[2]&M.RELEASE_MASK: self.text=self.text[:-1]
        if not eaten:   # the key went on to the app itself
            if kv==IBus.KEY_BackSpace: self.text=self.text[:-1]
            elif 0x20<=kv<0x7f and not st&(M.CONTROL_MASK|M.MOD1_MASK|M.SUPER_MASK): self.text+=chr(kv)
        return eaten
    def keys(self, s):
        for c in s: self.press(ord(c), M.SHIFT_MASK if c.isupper() or c in '~!@#$%^&*()_+{}|:"<>?' else 0)
        return self
def check(n,g,w):
    print(("ok   " if g==w else "FAIL ")+n+": "+repr(g)+("" if g==w else " want "+repr(w)))
    if g!=w: fails.append(n)
ie.LuemPlianEngine.thai=False
check("thai typed in english", Box().keys("l;ylfu8iy[").text, "สวัสดีครับ")
check("same in a terminal (backspaces)", Box(False).keys("l;ylfu8iy[").text, "สวัสดีครับ")
ie.LuemPlianEngine.thai=False
b=Box(); b.press(IBus.KEY_space, M.SUPER_MASK); check("Windows+Space switches to Thai", (ie.LuemPlianEngine.thai, b.text), (True, ""))
b.keys("hello world"); check("english typed in thai", b.text, "hello world")
ie.LuemPlianEngine.thai=False
b=Box(); b.keys("good git"); b.press(IBus.KEY_BackSpace, M.SHIFT_MASK); check("Shift+Backspace swaps last word", b.text, "good เระ"); check("asked to remember", asked[-1:], [("git","เระ")])
ie.LuemPlianEngine.thai=False
b=Box(); b.e.do_set_content_type(IBus.InputPurpose.PASSWORD,0); b.keys("l;ylfu"); check("password box untouched", b.text, "l;ylfu")
b.press(IBus.KEY_BackSpace, M.SHIFT_MASK); check("password: Shift+Backspace is a normal backspace", b.text, "l;ylf")
ie.LuemPlianEngine.thai=False
b=Box(); b.keys("l;y"); b.press(IBus.KEY_Left); b.keys("lfu"); check("after an arrow key, only the new run is looked at", b.text, "l;yสดี")
ie.LuemPlianEngine.thai=True
b=Box(); b.keys("di"); b.press(IBus.KEY_Left); b.keys("'spb["); check("typing on inside a Thai word after an arrow key", b.text, "กรงหยิบ")
ie.LuemPlianEngine.thai=False
b=Box(); check("Ctrl+C goes to the app", b.press(ord("c"), M.CONTROL_MASK), False)
ie.LuemPlianEngine.thai=False
b=Box(); b.press(IBus.KEY_Shift_L, M.MOD1_MASK); check("Alt+Shift switches", ie.LuemPlianEngine.thai, True)
ie.LuemPlianEngine.paused=True; ie.LuemPlianEngine.thai=False
check("paused: types, never swaps", Box().keys("l;ylfu").text, "l;ylfu"); ie.LuemPlianEngine.paused=False
b=Box(); b.e.do_property_activate("auto", IBus.PropState.UNCHECKED); ie.LuemPlianEngine.thai=False
check("auto off: no swap", Box().keys("l;ylfu").text, "l;ylfu"); ie.LuemPlianEngine.auto=True
print("ALL PASSED" if not fails else "FAILED: "+", ".join(fails))
