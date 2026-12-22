#!/bin/sh
# Removes ลืมเปลี่ยน. Your other input sources stay. Run as yourself: sh uninstall.sh
U="${XDG_DATA_HOME:-$HOME/.local/share}/luemplian"
python3 - <<'PY'
import ast, subprocess
key = ["org.gnome.desktop.input-sources", "sources"]
cur = subprocess.run(["gsettings", "get", *key], capture_output=True, text=True).stdout.strip().replace("@a(ss) ", "")
items = [i for i in (ast.literal_eval(cur) if cur not in ("", "[]") else []) if i != ("ibus", "luemplian")]
if not items:
    items = [("xkb", "us"), ("xkb", "th")]
subprocess.run(["gsettings", "set", *key, "[" + ", ".join("('%s', '%s')" % i for i in items) + "]"])
print("แป้นตอนนี้:", items)
PY
# the first version cleared GNOME's Windows+Space; put it back if it is still empty
for k in switch-input-source switch-input-source-backward; do
  [ "$(gsettings get org.gnome.desktop.wm.keybindings $k)" = "@as []" ] && gsettings reset org.gnome.desktop.wm.keybindings $k
done
rm -f "$U/gnome-before.txt"
sudo rm -f /usr/share/ibus/component/luemplian.xml
sudo rm -rf /usr/local/share/luemplian
ibus write-cache 2>/dev/null; ibus restart 2>/dev/null
echo "ถอนแล้ว  คำที่จำไว้ยังอยู่ที่ $U ถ้าไม่ใช้แล้วลบโฟลเดอร์นี้ได้"
