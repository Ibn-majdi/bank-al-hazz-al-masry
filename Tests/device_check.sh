#!/bin/bash
# Runs inside .github/workflows/device-check.yml. Taps are worked out from the size of the display.
APK=$(find apk -name '*.apk' | head -1); APP=com.ibnmajdi.bankalhazz; mkdir -p shots
ls -la "$APK"
AAPT=$(ls "$ANDROID_HOME"/build-tools/*/aapt2 | tail -1)
"$AAPT" dump badging "$APK" | grep -E "^package|sdkVersion|targetSdk|permission|application-label:|native-code"
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell wm size; adb shell wm density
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
i=Image.open('shots/$1.png').convert('RGB');print('size',i.size);i.thumbnail((1170,1170));b=io.BytesIO();i.save(b,'JPEG',quality=72)
s=base64.b64encode(b.getvalue()).decode()
print('SHOT-BEGIN $1');[print('S:'+s[k:k+4000]) for k in range(0,len(s),4000)];print('SHOT-END')"
}
tap() { adb shell input tap $1 $2; }
sleep 36
# The emulator itself sometimes stops the game while it opens (see TASKS.md): try again.
for again in 1 2 3; do
  adb shell pidof $APP >/dev/null && break
  echo "closed while opening, try $again"; adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null; sleep 36
done
shot 0-first
if adb shell uiautomator dump /sdcard/u.xml >/dev/null 2>&1 && adb shell cat /sdcard/u.xml | grep -q "hardware requirements"; then
  # Unity's emulator warning: press its last button
  tap $(adb shell cat /sdcard/u.xml | python3 -c "
import re,sys
b=re.findall(r'class=\"android.widget.Button\"[^>]*bounds=\"\[(\d+),(\d+)\]\[(\d+),(\d+)\]',sys.stdin.read());print('buttons',b,file=sys.stderr)
x,y,X,Y=map(int,b[-1]);print((x+X)//2,(y+Y)//2)"); sleep 30
fi
shot 1-menu
W=$(python3 -c "from PIL import Image;print(Image.open('shots/1-menu.png').width)"); H=1080; C=$((W/2+30))
SIDE=$((W/4)); [ $SIDE -lt 475 ] && SIDE=475; [ $SIDE -gt 560 ] && SIDE=560
if [ -n "$ONLINE" ]; then
  # A real room on the real service: the phone joins a script's room, becomes its
  # host when the script leaves, and plays a match with the script as a guest.
  python3 -I Tests/online_player.py shots/code.txt > shots/player.txt 2>&1 &
  write() { adb shell input text "$1"; sleep 2; adb shell input keyevent 66; sleep 3; }
  half=$((C-SIDE))
  tap $((half-256)) 916; sleep 4; shot 1-online
  tap $half 284; sleep 4; shot 2-keyboard; write Omar
  tap $half 424; sleep 8; shot 3-own-room
  tap $((half-288)) 71; sleep 4
  tap $half 610; sleep 4; write "$(cat shots/code.txt)"; shot 4-code
  tap $half 740; sleep 7; shot 5-joined
  sleep 14; shot 6-now-host
  tap $half 861; sleep 12; shot 7-match
  for n in $(seq 8); do tap $((W-229)) 1004; sleep 8; shot 8-turn$n; done
  echo "alive: $(adb shell pidof $APP)"
  wait %1; sed 's/^/PLAYER /' shots/player.txt
  adb logcat -d | grep -E " E Unity|Exception|FATAL" | cut -c1-260 | head -40
  exit 0
fi
adb shell dumpsys window windows | grep -A30 "$APP" | grep -iE "cutout|mFrame|frame=" | cut -c1-240 | head -8
tap $((C-SIDE+78)) 96; sleep 4; shot 1a-store      # the store and back
tap $((C-790)) 78; sleep 4
tap $((C-SIDE+176)) 916; sleep 12; shot 2-table           # start
tap 431 1004; sleep 2; shot 2a-hand                 # my helper cards
tap $C 1040; sleep 2
tap $((W-229)) 1004; sleep 3; shot 3-dice           # roll
sleep 9; shot 4-landed
tap $((C+465)) 460; sleep 4; shot 5-paying          # buy, if offered
sleep 8; tap $((C-150)) 1015; sleep 2; shot 6-news  # everything that happened
tap $C 600; sleep 2
tap $((W-229)) 1004; sleep 20; shot 7-computer      # end turn
echo "alive: $(adb shell pidof $APP)"
adb logcat -d | grep -E " Unity |OpenGL|GLES|eglCreate|AndroidRuntime|FATAL|DEBUG  *:|libc  *: Fatal" | cut -c1-260 | head -120
if ! adb shell pidof $APP >/dev/null; then
  echo "=== the game closed: everything the phone wrote around it"
  PID=$(adb logcat -d | grep -E " Unity +: Context Type" | tail -1 | awk '{print $3}')
  adb logcat -d | grep -E " $PID |bankalhazz|tombstone|ndk_translation|berberis|lowmemorykiller" | cut -c1-300 | tail -150
  echo "=== crash buffer"; adb logcat -b crash -d | cut -c1-300 | tail -80
  exit 1
fi
