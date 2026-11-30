#!/bin/sh
# Installerar PingMonitor för den inloggade användaren (inget root/sudo behövs).
# Programmet, loggfilerna och rapporterna hamnar i ~/.local/share/PingMonitor,
# och PingMonitor läggs till i startmenyn.
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/.local/share/PingMonitor"
APPS="$HOME/.local/share/applications"

mkdir -p "$DEST" "$APPS"
cp "$HERE/PingMonitor" "$DEST/PingMonitor"
chmod +x "$DEST/PingMonitor"
cp "$HERE/pingmonitor.png" "$DEST/pingmonitor.png"

cat > "$APPS/pingmonitor.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=PingMonitor
Comment=Ping up to three hosts side by side
Exec="$DEST/PingMonitor"
Icon=$DEST/pingmonitor.png
Terminal=false
Categories=Network;Utility;
StartupWMClass=PingMonitor
DESKTOP
chmod +x "$APPS/pingmonitor.desktop"
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$APPS" >/dev/null 2>&1 || true

echo "PingMonitor is installed in $DEST"
echo "Start it from the menu (Internet or Accessories), or run: $DEST/PingMonitor"
