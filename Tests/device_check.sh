#!/bin/bash
# Runs inside .github/workflows/device-check.yml. Taps are worked out from the size of the display.
APK=$(find apk -name '*.apk' | head -1); APP=com.ibnmajdi.bankalhazz; mkdir -p shots
ls -la "$APK"
AAPT=$(ls "$ANDROID_HOME"/build-tools/*/aapt2 | tail -1)
"$AAPT" dump badging "$APK" | grep -iE "^package|sdkVersion|targetSdk|permission|application-label:|native-code"
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell settings put global hide_error_dialogs 1 # a slow launcher must not cover the game
adb shell wm size; adb shell wm density
adb install -r "$APK" || exit 1
# A phone with a camera hole, like most: the picture must go behind it.
"$AAPT" dump xmltree "$APK" --file AndroidManifest.xml | grep -iE "activity|theme|cutout|aspect|orientation|meta-data|name\(" | cut -c1-170 | head -60
"$AAPT" dump resources "$APK" | grep -iA8 "style/.*\(Unity\|Game\)" | cut -c1-170 | head -60
adb shell cmd overlay enable com.android.internal.display.cutout.emulation.tall || adb shell cmd overlay list | grep -i cutout
adb logcat -c
if [ "${STARTS:-0}" -gt 0 ]; then
  bad=0; covered=0
  # Android's clock and battery over the game: they take the taps along the top edge.
  bar() {
    adb shell dumpsys window | tr -d '\r' > shots/window.txt
    adb exec-out screencap -p > shots/$1.png
    if grep -E "InsetsSource .*type=statusBars" shots/window.txt | grep -q "visible=true"; then echo "$1 BAR SHOWS"; covered=$((covered+1)); else echo "$1 no bar"; fi
    [ "$1" = 1-open ] && grep -iE "statusBars|requestedVisibleTypes|mCurrentFocus" shots/window.txt | cut -c1-220 | sort | uniq -c | head -30
  }
  for n in $(seq "$STARTS"); do
    adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null; sleep 28
    if adb shell pidof $APP >/dev/null; then echo "start $n ok"; else echo "start $n CLOSED"; bad=$((bad+1)); fi
    bar $n-open
    adb shell cmd statusbar expand-notifications; sleep 2; adb shell cmd statusbar collapse; sleep 6; bar $n-after-notifications
    adb shell input keyevent 3; sleep 2; adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null; sleep 7; bar $n-returned
    adb shell am force-stop $APP; sleep 1
  done
  echo "RESULT: $bad of $STARTS starts closed; the bar shows $covered times of $((STARTS*3))"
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
# The emulator's slow launcher can put "isn't responding" over the game: press Wait.
for again in 1 2 3 4; do
  adb shell uiautomator dump /sdcard/u.xml >/dev/null 2>&1 && adb shell cat /sdcard/u.xml | grep -q "responding" || break
  tap $(adb shell cat /sdcard/u.xml | python3 -c "
import re,sys
b=re.findall(r'class=\"android.widget.Button\"[^>]*bounds=\"\[(\d+),(\d+)\]\[(\d+),(\d+)\]',sys.stdin.read())
x,y,X,Y=map(int,b[-1]);print((x+X)//2,(y+Y)//2)"); echo "pressed Wait on a system message"; sleep 8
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
  # If the game closes, say why, open it again and return to the room.
  adb shell settings put secure show_ime_with_hard_keyboard 0
  closes=0; half=$((C-SIDE))
  write() { adb shell pidof $APP >/dev/null || return; adb shell input keycombination 113 29; adb shell input text "$1"; sleep 2; adb shell input keyevent 66; sleep 3; }
  alive() {
    adb shell pidof $APP >/dev/null && return 0
    closes=$((closes+1)); echo "=== CLOSED $closes, before: $1"
    adb logcat -b crash -d | cut -c1-220 | grep -E "Fatal signal|Cause|Abort|name:|FATAL|Exception|#[0-9]+ pc" | tail -24
    adb logcat -b crash -c; adb logcat -d | grep -E " (E|F) (Unity|DEBUG|libc)|lowmemorykiller|bankalhazz.*(died|kill)" | cut -c1-240 | tail -20
    for again in 1 2 3; do adb shell monkey -p $APP -c android.intent.category.LAUNCHER 1 >/dev/null; sleep 34; adb shell pidof $APP >/dev/null && break; done
    tap $((half-256)) 916; sleep 4; return 1
  }
  ready=
  for try in 1 2 3 4; do
    tap $((half-256)) 916; sleep 4; shot 1-online
    tap $half 284; sleep 4; write Omar; alive "typing the name" || continue
    tap $half 424; sleep 8; shot 3-own-room; adb shell dumpsys window | grep -E "type=statusBars.*visible=|mCurrentFocus" | cut -c1-200 | sort -u; alive "making a room" || continue
    tap $((half-288)) 71; sleep 4; ready=1; break
  done
  python3 -I Tests/online_player.py shots/code.txt > shots/player.txt 2>&1 &
  for n in $(seq 15); do [ -s shots/code.txt ] && break; sleep 1; done
  tap $half 610; sleep 4; write "$(cat shots/code.txt)"; shot 4-code
  tap $half 740; sleep 7; shot 5-joined
  sleep 14; shot 6-now-host
  tap $half 861; sleep 12; shot 7-match
  for n in $(seq 24); do
    alive "turn $n" || { tap $half 889; sleep 12; shot 9-returned$closes; }
    tap $((C+300)) 828; sleep 1; tap $((C+465)) 460; sleep 1; tap $((W-229)) 1004; sleep 4
    [ $((n % 4)) = 0 ] && shot 8-turn$n
  done
  echo "alive: $(adb shell pidof $APP), closed $closes times"
  wait %1; sed 's/^/PLAYER /' shots/player.txt
  adb logcat -d | grep -E " E Unity|AndroidRuntime" | cut -c1-260 | head -40
  exit 0
fi
if [ -n "$TRAINING" ]; then
  # The guided lesson. Only the right button is accepted, so each round tries every
  # place the lesson can point at; early rounds show the first houses and the hotel.
  half=$((C-SIDE)); L=164
  clear() { tap $((W-50)) 560; sleep 1; tap $((W-50)) 560; sleep 1; } # beside any card that is open: closes it
  tap $((half-92)) 916; sleep 14; shot 1-lesson
  for n in $(seq 20); do
    adb shell pidof $APP >/dev/null || { echo "CLOSED in round $n"; adb logcat -b crash -d | cut -c1-220 | tail -30; break; }
    tap $((C+465)) 456; sleep 1; tap $((C+535)) 606; sleep 1            # buy, bid
    for city in 378 620 135; do                                          # three cities: first and second button
      clear; tap $L 1001; sleep 1; tap $((C+city)) 496; sleep 1; [ $n -le 9 ] && [ $city = 378 ] && shot 2-round$n
      tap $((C+479)) 367; sleep 1; tap $((C+479)) 498; sleep 1; tap $C 575; sleep 1 # the last: an auction at the full price
    done
    clear; tap 398 1001; sleep 1; tap $((C-480)) 783; sleep 1; tap $((C+610)) 540; sleep 1; clear # a card
    tap $((W-229)) 1004; sleep 5; shot 3-round$n                         # roll or end
  done
  echo "alive: $(adb shell pidof $APP)"
  adb logcat -d | grep -E " E Unity|AndroidRuntime" | cut -c1-260 | head -40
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
