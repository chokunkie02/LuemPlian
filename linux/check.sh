#!/bin/sh
# Finds out where ลืมเปลี่ยน stops working. Prints settings and errors only, never what you type.
L="${XDG_CACHE_HOME:-$HOME/.cache}/luemplian.log"
echo "== system";   . /etc/os-release; echo "$PRETTY_NAME | $XDG_SESSION_TYPE $XDG_CURRENT_DESKTOP | $(gnome-shell --version 2>/dev/null) | ibus $(ibus version 2>/dev/null)"
echo "== sources";  gsettings get org.gnome.desktop.input-sources sources; gsettings get org.gnome.desktop.input-sources mru-sources
echo "== switch";   gsettings get org.gnome.desktop.wm.keybindings switch-input-source
echo "== im env";   echo "GTK_IM_MODULE=$GTK_IM_MODULE QT_IM_MODULE=$QT_IM_MODULE XMODIFIERS=$XMODIFIERS"
echo "== ibus sees it"; ibus list-engine | grep -i luem || echo "NOT LISTED"
echo "== current engine (switch to ก first)"; ibus engine
echo "== engine process"; pgrep -af ibus_engine.py || echo "NOT RUNNING"
echo "== files";    ls -l /usr/share/ibus/component/luemplian.xml /usr/local/share/luemplian/luemplian/ 2>&1
echo "== python can load it"; python3 -c "import sys; sys.path.insert(0,'/usr/local/share/luemplian'); import luemplian.ibus_engine; print('ok')" 2>&1 | tail -3
echo "== key test: switch to ก, click a text box, type 5 letters and Shift+Backspace within 15 s"
rm -f "$L"; touch "${XDG_CACHE_HOME:-$HOME/.cache}/luemplian-debug"; sleep 15
rm -f "${XDG_CACHE_HOME:-$HOME/.cache}/luemplian-debug"
echo "== log (keys are counted, letters are not written)"; cat "$L" 2>/dev/null || echo "EMPTY: no key reached ลืมเปลี่ยน"
