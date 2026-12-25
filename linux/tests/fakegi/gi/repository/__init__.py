import types, enum, tempfile
class _Flag(int): pass
class ModifierType:
    SHIFT_MASK=1; LOCK_MASK=2; CONTROL_MASK=4; MOD1_MASK=8; MOD4_MASK=64; SUPER_MASK=1<<26; HYPER_MASK=1<<27; META_MASK=1<<28; RELEASE_MASK=1<<30
class _Text(str): pass
class Text:
    @staticmethod
    def new_from_string(s): return _Text(s)
class Engine:
    def __init__(self, **kw): self.out=[]
    def commit_text(self, t): self.out.append(("commit", str(t)))
    def delete_surrounding_text(self, off, n): self.out.append(("delete", off, n))
    def forward_key_event(self, kv, kc, st): self.out.append(("fwd", kv, st))
    def register_properties(self, p): self.out.append(("props", [x.kw.get("key") for x in p.items]))
class PropList:
    def __init__(self): self.items=[]
    def append(self, p): self.items.append(p)
class Property:
    def __init__(self, **kw): self.kw=kw
class Capabilite: SURROUNDING_TEXT=32
class InputPurpose: FREE_FORM=0; PASSWORD=8; PIN=9
class PropType: NORMAL=0; TOGGLE=1
class PropState: UNCHECKED=0; CHECKED=1
IBus=types.SimpleNamespace(ModifierType=ModifierType, Text=Text, Engine=Engine, PropList=PropList, Property=Property,
  Capabilite=Capabilite, InputPurpose=InputPurpose, PropType=PropType, PropState=PropState,
  KEY_BackSpace=0xff08, KEY_space=0x20, KEY_Return=0xff0d, KEY_Left=0xff51, KEY_Right=0xff53, KEY_Delete=0xffff, KEY_KP_Space=0xff80, KEY_KP_9=0xffb9,
  KEY_Shift_L=0xffe1, KEY_Shift_R=0xffe2, KEY_Control_L=0xffe3, KEY_Control_R=0xffe4, KEY_Caps_Lock=0xffe5,
  KEY_Meta_L=0xffe7, KEY_Meta_R=0xffe8, KEY_Alt_L=0xffe9, KEY_Alt_R=0xffea, KEY_Super_L=0xffeb, KEY_Super_R=0xffec,
  KEY_ISO_Level3_Shift=0xfe03, KEY_Num_Lock=0xff7f,
  keyval_to_unicode=lambda k: k if 0x20<=k<0x7f else 0)
_tmp=tempfile.mkdtemp()
GLib=types.SimpleNamespace(get_user_data_dir=lambda:_tmp, get_user_cache_dir=lambda:_tmp, idle_add=lambda f:f())
GObject=types.SimpleNamespace()
