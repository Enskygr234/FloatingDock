#!/bin/bash
# Deneme APK'sini sanal telefonda dener. Kullanim: apk_testi.sh <api>
mkdir -p cikti; P=com.winterdeveloper.floatingdock.deneme
echo "TEST eski: $(adb install eski.apk 2>&1 | tail -1)"
echo "TEST yeni (eskinin yanina): $(adb install yeni.apk 2>&1 | tail -1)"
echo "TEST paketler: $(adb shell pm list packages | grep floatingdock | tr '\r\n' '  ')"
adb logcat -c
adb shell am start -W -n $P/com.winterdeveloper.floatingdock.LinkActivity 2>&1 | sed 's/^/TEST ac: /'
sleep 8; adb exec-out screencap -p > cikti/bilgisayar.png
adb shell am start -W -n $P/com.winterdeveloper.floatingdock.SettingsActivity 2>&1 | sed 's/^/TEST ayar: /'
sleep 6; adb exec-out screencap -p > cikti/ayarlar.png
echo "TEST surec: $(adb shell pidof $P)"
adb logcat -d -s AndroidRuntime:E | grep -v beginning | head -40 | sed 's/^/TEST cokme: /'
exit 0
