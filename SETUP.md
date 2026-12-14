# SETUP — خطوات صاحب المشروع مرة واحدة

الهدف: GitHub يبني APK اللعبة على سيرفراته بـ GameCI، وانت تنزّله على موبايلك وتجربه.
الـ workflow جاهز في `.github/workflows/build-android.yml`. اللي ناقص بيانات رخصة Unity بس.

## 1. حساب Unity والرخصة — من الكمبيوتر
1. نزّل **Unity Hub لوحده** من موقع Unity، من غير الـ Editor. هو خفيف.
2. اعمل حساب Unity مجاني أو سجل دخول بحسابك.
3. في Hub: ‏Preferences أو Settings ثم Licenses ثم Add ثم **Get a free personal license**.
4. دور على ملف الرخصة في المسار ده:
   `C:\ProgramData\Unity\Unity_lic.ulf`
   ولو مش ظاهر، دور كمان في:
   `C:\Users\اسمك\AppData\Local\VirtualStore\ProgramData\Unity`
5. لو الملف مش موجود خالص بعد التفعيل، وقف وقول لكلود، لأن الطريقة ممكن تكون اتغيرت ومحتاجين بديل قبل أي خطوة تانية.

## 2. الـ Secrets — من المتصفح، ينفع من الموبايل
في الريبو: Settings ثم Secrets and variables ثم Actions ثم New repository secret، واعمل التلاتة دول:
- `UNITY_LICENSE`: محتوى ملف `Unity_lic.ulf` كله. افتحه بالـ Notepad وانسخ كل اللي فيه.
- `UNITY_EMAIL`: إيميل حساب Unity.
- `UNITY_PASSWORD`: باسورد حساب Unity.

الباسورد ما يتبعتش في أي شات. مكانه الـ Secrets بس.

## 3. أول بناء
1. في الريبو افتح تبويب Actions.
2. اختار **Build Android APK** ثم Run workflow.
3. استنى البناء يخلص، دقايق مش ثواني.
4. من صفحة التشغيل نزّل الـ Artifact اللي اسمه `bank-al-hazz-apk`، جواه ملف الـ APK.
5. انقل الـ APK لموبايلك وثبّته وجربه.

لو البناء فشل، ابعت لكلود لينك صفحة التشغيل أو صورة الخطأ، وهو يصلح من عنده.

## بعدين، مش دلوقتي
نسخة Google Play الموقعة هتحتاج Secrets إضافية للـ keystore. دي خطوة وقت النشر بس.
