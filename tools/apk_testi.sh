#!/bin/bash
# Deneme APK'sini sanal telefona kurar, acar, sahte bilgisayarla baglantiyi dener. Kullanim: apk_testi.sh <apk>
mkdir -p cikti; P=$("$(ls -d $ANDROID_HOME/build-tools/* | sort -V | tail -1)"/aapt2 dump packagename "$1"); echo "TEST paket $P"
echo "TEST kurulum: $(adb install "$1" 2>&1 | tail -1)"
adb install -r yardimci.apk >/dev/null 2>&1 && adb shell pm grant com.fd.yardimci android.permission.POST_NOTIFICATIONS
adb logcat -c
timeout 60 adb shell am start -n $P/com.winterdeveloper.floatingdock.LinkActivity </dev/null | grep -E "Status|Error" | sed 's/^/TEST ac: /'
sleep 5
python3 -m pip install -q --break-system-packages cryptography
timeout 300 python3 tools/sahte_bilgisayar.py $P </dev/null || echo "TEST HATA zaman asimi"
timeout 30 adb logcat -d -s AndroidRuntime:E | grep -v beginning | head -40 | sed 's/^/TEST cokme: /'
exit 0
