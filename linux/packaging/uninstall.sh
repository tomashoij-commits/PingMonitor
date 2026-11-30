#!/bin/sh
# Tar bort PingMonitor från startmenyn och programmet.
# Loggfiler (ping-*.csv) och rapporter (ping-report-*.html) sparas om du inte svarar ja.
set -e
DEST="$HOME/.local/share/PingMonitor"
rm -f "$HOME/.local/share/applications/pingmonitor.desktop"
rm -f "$DEST/PingMonitor" "$DEST/pingmonitor.png"
if ls "$DEST"/ping-*.csv "$DEST"/ping-report-*.html >/dev/null 2>&1; then
  printf "Also delete the log files and reports in %s? [y/N] " "$DEST"
  read -r answer
  case "$answer" in [yY]*) rm -f "$DEST"/ping-*.csv "$DEST"/ping-report-*.html ;; esac
fi
rmdir "$DEST" 2>/dev/null || true
echo "PingMonitor has been removed. Settings remain in ~/.config/PingMonitor."
