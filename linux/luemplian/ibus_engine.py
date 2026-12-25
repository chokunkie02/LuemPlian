#!/usr/bin/python3
# ลืมเปลี่ยน (LuemPlian) as an IBus input method: it types Thai (Kedmanee) or English (US) itself and
# fixes words typed in the wrong one. Started by ibus-daemon with --ibus. Nothing typed is written
# anywhere except words the user chooses to remember; nothing goes over the network.
import os, subprocess, sys, threading, traceback

import gi
gi.require_version("IBus", "1.0")
from gi.repository import GLib, GObject, IBus

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
from luemplian.core import Engine, Typist

DATA = os.path.join(os.path.dirname(HERE), "data")
USER = os.path.join(GLib.get_user_data_dir(), "luemplian")
LOG = os.path.join(GLib.get_user_cache_dir(), "luemplian.log")
M = IBus.ModifierType
BLOCKERS = M.CONTROL_MASK | M.MOD1_MASK | M.SUPER_MASK | M.MOD4_MASK | M.HYPER_MASK | M.META_MASK
MODIFIER_KEYS = {IBus.KEY_Shift_L, IBus.KEY_Shift_R, IBus.KEY_Control_L, IBus.KEY_Control_R, IBus.KEY_Alt_L,
                 IBus.KEY_Alt_R, IBus.KEY_Super_L, IBus.KEY_Super_R, IBus.KEY_Meta_L, IBus.KEY_Meta_R,
                 IBus.KEY_Caps_Lock, IBus.KEY_ISO_Level3_Shift, IBus.KEY_Num_Lock}
ENGINE = None   # the word lists are loaded once and shared by every text box


def log(msg):
    try:
        os.makedirs(os.path.dirname(LOG), exist_ok=True)
        with open(LOG, "a", encoding="utf-8") as f:
            f.write(msg + "\n")
    except OSError:
        pass


def debug(msg):
    # only while check.sh runs: what kind of key arrived, never which letter
    if os.path.exists(os.path.join(GLib.get_user_cache_dir(), "luemplian-debug")):
        log(msg)


def T(s):
    return IBus.Text.new_from_string(s)


class LuemPlianEngine(IBus.Engine):
    __gtype_name__ = "LuemPlianEngine"
    paused = False      # shared by all text boxes
    auto = True
    thai = False

    def __init__(self, **kw):
        super().__init__(**kw)
        global ENGINE
        if ENGINE is None:
            ENGINE = Engine(DATA, USER)
        self.t = Typist(ENGINE)
        self.t.thai = LuemPlianEngine.thai
        self.t.clear()
        self.surrounding = False
        self.password = False
        self.eat_backspace_release = False
        self.props = None
        debug("engine object made (text box connected)")

    # ---- what the text box tells us
    def do_set_capabilities(self, caps):
        self.surrounding = bool(caps & IBus.Capabilite.SURROUNDING_TEXT)
        debug("capabilities: surrounding text %s" % self.surrounding)

    def do_set_content_type(self, purpose, hints):
        self.password = purpose in (IBus.InputPurpose.PASSWORD, IBus.InputPurpose.PIN)
        self.t.clear()

    def do_focus_in(self):
        debug("focus in, language %s" % ("thai" if LuemPlianEngine.thai else "english"))
        self.t.thai = LuemPlianEngine.thai
        self.t.clear()
        self._show_props()

    def do_focus_out(self):
        self.t.clear()

    def do_reset(self):
        self.t.clear()

    def do_enable(self):
        self.t.clear()

    # ---- keys
    def do_process_key_event(self, keyval, keycode, state):
        if not state & M.RELEASE_MASK:
            kind = "letter" if 0x20 < keyval < 0x7f else "space" if keyval == 0x20 else "backspace" if keyval == IBus.KEY_BackSpace else "other key"
            debug("key: %s shift=%s ctrl=%s alt=%s super=%s password=%s paused=%s" % (kind, bool(state & M.SHIFT_MASK), bool(state & M.CONTROL_MASK),
                  bool(state & M.MOD1_MASK), bool(state & (M.SUPER_MASK | M.MOD4_MASK)), self.password, LuemPlianEngine.paused))
        try:
            return self._key(keyval, keycode, state)
        except Exception:
            log(traceback.format_exc())
            self.t.clear()
            return False

    def _key(self, keyval, keycode, state):
        if state & M.RELEASE_MASK:
            if keyval == IBus.KEY_BackSpace and self.eat_backspace_release:
                self.eat_backspace_release = False
                return True
            return False
        if keyval in MODIFIER_KEYS:
            # Alt+Shift switches language (the key itself still goes on, for anything else that wants it)
            if (keyval in (IBus.KEY_Shift_L, IBus.KEY_Shift_R) and state & M.MOD1_MASK) or \
               (keyval in (IBus.KEY_Alt_L, IBus.KEY_Alt_R) and state & M.SHIFT_MASK):
                self._toggle()
            return False
        if keyval == IBus.KEY_space and state & (M.SUPER_MASK | M.MOD4_MASK) and not state & (M.CONTROL_MASK | M.MOD1_MASK):
            self._toggle()                       # Windows key + Space, like before
            return True
        if state & BLOCKERS:                     # shortcuts: leave them alone
            self.t.clear()
            return False
        if keyval == IBus.KEY_BackSpace:
            if state & M.SHIFT_MASK and self.t.run and self._fixing():
                self._apply(self.t.manual())
                self.eat_backspace_release = True
                return True
            self.t.backspace()
            return False
        ch = chr(IBus.keyval_to_unicode(keyval) or 0)
        if keyval >= IBus.KEY_KP_Space and keyval <= IBus.KEY_KP_9 or ch == "\0" or ord(ch) < 32 or ord(ch) == 127:
            self.t.clear()                       # Enter, Tab, arrows, Esc, keypad ...
            self.t.mid = keyval in (IBus.KEY_Left, IBus.KEY_Right, IBus.KEY_Delete)   # may leave the caret inside a word
            return False
        if not self._fixing():
            from luemplian.core import convert
            self.commit_text(T(convert(ch, True) if self.t.thai else ch))
            self.t.clear()
            return True
        self.t.auto = LuemPlianEngine.auto
        self._apply(self.t.char(ch))
        return True

    def _fixing(self):
        return not (LuemPlianEngine.paused or self.password)

    def _toggle(self):
        self.t.toggle()
        LuemPlianEngine.thai = self.t.thai
        self._show_props()

    def _apply(self, acts):
        for a in acts:
            if a[0] == "type":
                self.commit_text(T(a[1]))
                continue
            _, n, to, to_thai = a
            debug("swap: deleted %d by %s" % (n, "surrounding text" if self.surrounding else "backspace keys"))
            if n:
                if self.surrounding:
                    self.delete_surrounding_text(-n, n)
                else:                            # e.g. terminals: send real Backspaces
                    for _ in range(n):
                        self.forward_key_event(IBus.KEY_BackSpace, 14, 0)
                        self.forward_key_event(IBus.KEY_BackSpace, 14, M.RELEASE_MASK)
            self.commit_text(T(to))
            LuemPlianEngine.thai = to_thai
            self._show_props()
            if self.t.last_swap_manual and self.t.last_to:
                ask_remember(self.t.last_from, self.t.last_to, to_thai)

    # ---- the menu in the top bar's input-source menu
    def _show_props(self):
        th = self.t.thai
        props = IBus.PropList()
        props.append(IBus.Property(key="InputMode", prop_type=IBus.PropType.NORMAL,
                                   label=T("ภาษา: ไทย" if th else "ภาษา: English"), symbol=T("ก" if th else "A"),
                                   tooltip=T("กดเพื่อสลับภาษา (Windows + Space)"), sensitive=True, visible=True))
        props.append(IBus.Property(key="pause", prop_type=IBus.PropType.TOGGLE, label=T("หยุดแก้คำชั่วคราว"),
                                   state=IBus.PropState.CHECKED if LuemPlianEngine.paused else IBus.PropState.UNCHECKED,
                                   sensitive=True, visible=True))
        props.append(IBus.Property(key="auto", prop_type=IBus.PropType.TOGGLE, label=T("สลับให้อัตโนมัติ"),
                                   state=IBus.PropState.CHECKED if LuemPlianEngine.auto else IBus.PropState.UNCHECKED,
                                   sensitive=True, visible=True))
        for key, label in (("open-th", "คำไทยที่จำไว้"), ("open-en", "คำอังกฤษที่จำไว้"), ("reload", "โหลดคำที่แก้ใหม่")):
            props.append(IBus.Property(key=key, prop_type=IBus.PropType.NORMAL, label=T(label), sensitive=True, visible=True))
        self.props = props
        self.register_properties(props)

    def do_property_activate(self, name, state):
        if name == "InputMode":
            self._toggle()
        elif name == "pause":
            LuemPlianEngine.paused = state == IBus.PropState.CHECKED
        elif name == "auto":
            LuemPlianEngine.auto = state == IBus.PropState.CHECKED
        elif name in ("open-th", "open-en"):
            os.makedirs(USER, exist_ok=True)
            path = os.path.join(USER, "my-thai.txt" if name == "open-th" else "my-english.txt")
            if not os.path.exists(path):
                open(path, "a").close()
            subprocess.Popen(["gio", "open", path], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        elif name == "reload":
            ENGINE.load_user()
        self._show_props()


def ask_remember(frm, to, thai):
    """After Shift+Backspace: a notification with two buttons. Runs beside the typing, never blocks it."""
    def run():
        try:
            out = subprocess.run(["notify-send", "-a", "ลืมเปลี่ยน", "-i", os.path.join(DATA, "luemplian.png"),
                                  "-t", "8000", "--action=yes=จำคำนี้", "--action=no=ไม่ต้อง",
                                  "%s  →  %s" % (frm, to), "ครั้งหน้าให้ถือว่า \"%s\" ถูกไหม?" % to],
                                 capture_output=True, text=True, timeout=30).stdout.strip()
            if out == "yes":
                GLib.idle_add(lambda: (ENGINE.remember(to, thai), False)[1])
        except Exception:
            log(traceback.format_exc())
    threading.Thread(target=run, daemon=True).start()


def main():
    debug("engine process started: %s" % " ".join(sys.argv[1:]))
    IBus.init()
    bus = IBus.Bus()
    if not bus.is_connected():
        print("IBus is not running", file=sys.stderr)
        sys.exit(1)
    loop = GLib.MainLoop()
    bus.connect("disconnected", lambda *_: loop.quit())
    factory = IBus.Factory.new(bus.get_connection())
    factory.add_engine("luemplian", GObject.type_from_name("LuemPlianEngine"))
    if "--ibus" in sys.argv:
        bus.request_name("org.freedesktop.IBus.LuemPlian", 0)
    else:   # started by hand, for testing: register ourselves
        comp = IBus.Component(name="org.freedesktop.IBus.LuemPlian", description="LuemPlian", version="1.0",
                              license="MIT", author="", homepage="", command_line="", textdomain="")
        comp.add_engine(IBus.EngineDesc(name="luemplian", longname="ลืมเปลี่ยน", description="Thai/English",
                                        language="th", license="MIT", author="", icon="", layout="us"))
        bus.register_component(comp)
        bus.set_global_engine_async("luemplian", -1, None, None, None)
    loop.run()


if __name__ == "__main__":
    main()
