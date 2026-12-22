#!/bin/sh
# Installs ลืมเปลี่ยน for the current user on Debian with GNOME. Run as yourself (not with sudo):
#   sh install.sh
# Safe by design: it only ADDS ลืมเปลี่ยน as one more input source. Your Thai/English sources and
# Windows+Space stay as they are, so if ลืมเปลี่ยน fails you just switch back with Windows+Space.
set -e
cd "$(dirname "$0")"
[ "$(id -u)" -ne 0 ] || { echo "รันเป็นผู้ใช้ปกติ ไม่ต้องใส่ sudo นำหน้า (สคริปต์จะถาม sudo เอง)"; exit 1; }

echo "== 1/5 ทดสอบส่วนเดาภาษา"
python3 tests/test_core.py >/dev/null || { python3 tests/test_core.py; echo "ทดสอบไม่ผ่าน หยุด ไม่ได้เปลี่ยนอะไร"; exit 1; }
rm -rf tests/_user

echo "== 2/5 ลงแพ็กเกจที่ต้องใช้ (ถาม sudo)"
sudo apt-get install -y python3-gi gir1.2-ibus-1.0 libnotify-bin ibus

echo "== 3/5 เช็กว่า Python ต่อ IBus ได้"
python3 -c "import gi; gi.require_version('IBus','1.0'); from gi.repository import IBus; IBus.init(); assert IBus.Bus().is_connected(), 'IBus is not running'" \
  || { echo "Python ต่อ IBus ไม่ได้ หยุด ไม่ได้เปลี่ยนการตั้งค่าแป้นพิมพ์"; exit 1; }

echo "== 4/5 ติดตั้งไฟล์ (ถาม sudo)"
sudo rm -rf /usr/local/share/luemplian
sudo mkdir -p /usr/local/share/luemplian
sudo cp -r luemplian data check.sh /usr/local/share/luemplian/
sudo cp ibus/luemplian.xml /usr/share/ibus/component/luemplian.xml
sudo chmod -R a+rX /usr/local/share/luemplian /usr/share/ibus/component/luemplian.xml
U="${XDG_DATA_HOME:-$HOME/.local/share}/luemplian"; mkdir -p "$U"
touch "$U/my-thai.txt" "$U/my-english.txt"
ibus write-cache 2>/dev/null || true
ibus restart 2>/dev/null || true
sleep 3
ibus list-engine | grep -q luemplian || { echo "IBus ยังมองไม่เห็นลืมเปลี่ยน: ออกจากระบบแล้วเข้าใหม่ แล้วรัน sh install.sh อีกรอบ (ยังไม่ได้เปลี่ยนการตั้งค่าแป้นพิมพ์)"; exit 1; }

echo "== 5/5 เพิ่มลืมเปลี่ยนเป็นแป้นอีกตัว (แป้นเดิมยังอยู่)"
python3 - <<'PY'
import ast, subprocess
key = ["org.gnome.desktop.input-sources", "sources"]
cur = subprocess.run(["gsettings", "get", *key], capture_output=True, text=True, check=True).stdout.strip()
cur = cur.replace("@a(ss) ", "")
items = ast.literal_eval(cur) if cur not in ("", "[]") else []
if ("ibus", "luemplian") not in items:
    items.append(("ibus", "luemplian"))
    val = "[" + ", ".join("('%s', '%s')" % i for i in items) + "]"
    subprocess.run(["gsettings", "set", *key, val], check=True)
print("แป้นตอนนี้:", items)
PY

echo
echo "เสร็จแล้ว  กด Windows + Space ไปที่แป้น 'ก' (ลืมเปลี่ยน) แล้วลองพิมพ์ l;ylfu"
echo "ในแป้นลืมเปลี่ยน สลับไทย/อังกฤษด้วย Alt + Shift หรือคลิก ก/A ที่แถบด้านบน"
echo "ถ้าไม่สลับคำให้ รัน: sh /usr/local/share/luemplian/check.sh"
