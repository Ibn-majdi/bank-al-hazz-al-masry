#!/bin/bash
# Runs inside .github/workflows/device-check.yml. Taps match the 1080x1920 layout.
APK=$(find apk -name '*.apk' | head -1); APP=com.ibnmajdi.bankalhazz; mkdir -p shots
ls -la "$APK"
AAPT=$(ls "$ANDROID_HOME"/build-tools/*/aapt2 | tail -1)
"$AAPT" dump badging "$APK" | grep -E "^package|sdkVersion|targetSdk|permission|application-label:|native-code"
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell wm size 1080x1920; adb shell wm density 420
adb install -r "$APK" || exit 1
# A phone with a camera hole, like most: the picture must go behind it.
"$AAPT" dump xmltree "$APK" --file AndroidManifest.xml | grep -iE "activity|theme|cutout|aspect|orientation|meta-data|name\(" | cut -c1-170 | head -60
"$AAPT" dump resources "$APK" | grep -iA8 "style/.*\(Unity\|Game\)" | cut -c1-170 | head -60
adb shell cmd overlay enable com.android.internal.display.cutout.emulation.tall || adb shell cmd overlay list | grep -i cutout
adb logcat -c
if [ "${STARTS:-0}" -gt 0 ]; then
  bad=0
  for n in $(seq "$STARTS"); do
    adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null; sleep 28
    if adb shell pidof $APP >/dev/null; then echo "start $n ok"; else echo "start $n CLOSED"; bad=$((bad+1)); fi
    adb shell am force-stop $APP; sleep 1
  done
  echo "RESULT: $bad of $STARTS starts closed"
  adb logcat -b crash -d | cut -c1-260 | grep -E "Fatal signal|name:|#0[0-9] pc|Abort" | head -80
  exit 0
fi
adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null
shot() {
  adb exec-out screencap -p > shots/$1.png
  python3 -c "
import base64,io,sys
from PIL import Image
i=Image.open('shots/$1.png').convert('RGB');print('size',i.size);i.thumbnail((540,1200));b=io.BytesIO();i.save(b,'JPEG',quality=72)
s=base64.b64encode(b.getvalue()).decode()
print('SHOT-BEGIN $1');[print('S:'+s[k:k+4000]) for k in range(0,len(s),4000)];print('SHOT-END')"
}
tap() { adb shell input tap $1 $2; }
sleep 40; shot 0-first
if adb shell uiautomator dump /sdcard/u.xml >/dev/null 2>&1 && adb shell cat /sdcard/u.xml | grep -q "hardware requirements"; then
  tap 775 1240; sleep 30                        # "Continue" on Unity's emulator warning
fi
shot 1-menu
adb shell dumpsys window windows | grep -A30 "$APP" | grep -iE "cutout|mFrame|frame=|fl=|sim=" | cut -c1-240 | head -20
tap 710 1720; sleep 12; shot 2-table          # start
tap 540 1657; sleep 3; shot 3-dice            # roll
sleep 9; shot 4-landed
tap 760 1390; sleep 4; shot 5-paying          # buy, if offered
sleep 10; shot 6-after
tap 540 1657; sleep 25; shot 7-computer       # end turn
echo "alive: $(adb shell pidof $APP)"
adb logcat -d | grep -E " Unity |OpenGL|GLES|eglCreate|AndroidRuntime|FATAL|DEBUG  *:|libc  *: Fatal" | cut -c1-260 | head -120
if ! adb shell pidof $APP >/dev/null; then
  echo "=== the game closed: everything the phone wrote around it"
  PID=$(adb logcat -d | grep -E " Unity +: Context Type" | tail -1 | awk '{print $3}')
  adb logcat -d | grep -E " $PID |bankalhazz|tombstone|ndk_translation|berberis|lowmemorykiller" | cut -c1-300 | tail -150
  echo "=== crash buffer"; adb logcat -b crash -d | cut -c1-300 | tail -80
  exit 1
fi
