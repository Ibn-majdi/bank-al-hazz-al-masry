# SETUP — خطوات صاحب المشروع مرة واحدة

الهدف: GitHub يبني APK اللعبة على سيرفراته بـ GameCI، وانت تنزّله على موبايلك وتجربه.
الـ workflow جاهز في `.github/workflows/build-android.yml`. اللي ناقص رخصة Unity بس.

الخطوات دي متطابقة مع التوثيق الرسمي لـ GameCI، نسخة 22 ديسمبر 2026، مقروءة من المصدر:
`docs/03-github/02-activation.mdx` في <https://github.com/game-ci/documentation>

> **محتاج تدخل على كمبيوتر مرة واحدة بس.** ملف الرخصة لازم يتولّد من Unity Hub. مفيش طريقة أوتوماتيكية — طريقة الـ `.alf` القديمة Unity وقّفتها، والـ action بتاعها بيرد دلوقتي برسالة
> `This action is no longer supported`.
>
> **بس الكمبيوتر ممكن يكون أي كمبيوتر وأي نظام.** الرخصة **مش مربوطة بنظام ولا بنسخة Unity**، فتقدر تعملها على ويندوز وتستعملها في بناء على لينكس. أي جهاز تقدر توصله يمشي الحال.

---

## ١. طلّع ملف الرخصة — من كمبيوتر، مرة واحدة

1. نزّل **Unity Hub** من <https://unity.com/download>. الـ Hub بس، من غير الـ Editor.
2. سجّل دخول بحساب Unity بتاعك (أو اعمل حساب مجاني).
3. **فعّل الرخصة:** `Preferences` ← `Licenses` ← اضغط زرار **`Add`** ← اختار **Get a free personal license**.

   > ⚠️ **دي أهم نقطة، وعلى الأرجح دي اللي عطّلتنا.**
   > التوثيق الرسمي بيقول بالنص: حتى لو لقيت رخصة **ظاهرة** قدامك في الـ Hub، ملف الـ `.ulf` ممكن يكون **ما اتعملش**. لازم تضغط **`Add`** وتكمّل خطوات التفعيل لحد الآخر عشان الملف يتكتب. ما تتخطاش الخطوة دي.

4. **دوّر على الملف** حسب نظامك:

   | النظام | المسار |
   |---|---|
   | Windows | `C:\ProgramData\Unity\Unity_lic.ulf` |
   | Mac | `/Library/Application Support/Unity/Unity_lic.ulf` |
   | Linux | `~/.local/share/unity3d/Unity/Unity_lic.ulf` |

   **لو لسه مش لاقيه:**
   - اتأكد إنك عملت خطوة ٣ كاملة (ضغطت `Add` وكمّلت).
   - **الفولدرات دي مخفية افتراضيًا.** فعّل «إظهار الملفات المخفية» في مستكشف الملفات.
   - جرّب على جهاز تاني أو نظام تاني. الرخصة شغالة على أي نظام.

5. افتح الملف بأي محرر نصوص وانسخ **كل اللي فيه** من أول `<?xml` لآخر سطر.

6. **اعمل Sign out من Unity Hub بعد ما تنسخ الملف.** من نسخة Hub 3.7.0 وطالع، مفيش زرار «Return license» لرخص Personal، والـ Sign out هو طريقة Unity عشان ترجّع المقعد. من غير كده جهازك هيفضل ماسك مقعد وممكن يمنع البناء.

## ٢. حط الـ Secrets التلاتة — من المتصفح، ينفع من الموبايل

في الريبو: **Settings** ← **Secrets and variables** ← **Actions** ← **New repository secret**.

| الاسم | القيمة |
|---|---|
| `UNITY_LICENSE` | محتوى ملف الـ `.ulf` كله |
| `UNITY_EMAIL` | إيميل حساب Unity |
| `UNITY_PASSWORD` | باسورد حساب Unity |

**الباسورد ما يتبعتش في أي شات. مكانه الـ Secrets بس.**

> **لو البناء وقف برسالة `HTTP 400` أو `HTTP 401` أو `Access token is unavailable`:** Unity رفضت تسجيل الدخول. اتأكد إن الإيميل هو نفس إيميل Unity Hub، وإن الباسورد باسورد **Unity** نفسه. لو بتدخل بزرار Google فالحساب غالبًا مالوش باسورد: اعمل واحد من <https://id.unity.com> وحدّث الـ Secrets.

GameCI ما بياخدش ولا بيخزّن الإيميل ولا الباسورد ولا الرخصة. دول بيتستعملوا لحظة تفعيل الرخصة أثناء البناء بس.

## ٣. أول بناء

1. تبويب **Actions** ← **Build Android APK** ← **Run workflow**.
2. استنى البناء يخلص. دقايق، مش ثواني.
3. من صفحة التشغيل نزّل الـ Artifact اسمه `bank-al-hazz-apk`، جواه ملف الـ APK.
4. انقل الـ APK لموبايلك وثبّته وجربه.

لو البناء فشل، ابعت لكلود لينك صفحة التشغيل وهو يصلح.

---

## ٤. مفتاح السيرفر — مرة واحدة، من المتصفح

سيرفر اللعبة (كود `Server/`) بيترفع على خدمة Unity Cloud Code من GitHub. الرفع محتاج مفتاح من حساب Unity بتاعك.

> **لو Unity طلبت بيانات دفع أو كارت في أي خطوة: وقف وما تكتبش حاجة، وقول لكلود.** الاتفاق إن التجربة من غير تكلفة. توثيق Unity بيقول إن بعض الخدمات بتطلب بيانات دفع قبل ما تفتح وبعضها لأ ([المصدر](https://docs.unity.com/en-us/services/pricing-and-billing))، ومش مكتوب صراحة Cloud Code من أنهي نوع.

1. افتح <https://cloud.unity.com> وسجّل دخول.
2. من قائمة الحساب اختار **Manage organization**، وبعدها من قائمة **Administration** اختار **Service Accounts**.
3. اضغط **Create service account**. الاسم: `github`.
4. في جزء **Project roles** اضغط **Add project role**، اختار مشروع اللعبة، وعلّم على دورين بس:
   - `Cloud Code Editor`
   - `Unity Environments Admin`
5. في جزء **Keys** اضغط **Create key**. هيظهر **Key ID** و**Secret key**. سيب الصفحة مفتوحة لحد ما تخلص الخطوة الجاية.
6. في الريبو على GitHub: **Settings** ← **Secrets and variables** ← **Actions** ← **New repository secret**، واعمل اتنين:

   | الاسم | القيمة |
   |---|---|
   | `UGS_CLI_SERVICE_KEY_ID` | الـ Key ID |
   | `UGS_CLI_SERVICE_SECRET_KEY` | الـ Secret key |

**المفتاحين ما يتبعتوش في أي شات. مكانهم الـ Secrets بس.** بعد كده كلود يشغّل **Deploy game server** من Actions، ويجرّب عليه ماتش بلاعبين.

أسماء القوائم من [توثيق Unity](https://services.docs.unity.com/docs/service-account-auth/)، والأدوار من [جدول أدوار UGS CLI](https://services.docs.unity.com/guides/ugs-cli/latest/general/troubleshooting/project-roles/).

---

## لو حصلت مشاكل

- **«لو زرار التفعيل مش موجود أصلًا»:** واجهة رخص Personal بتختلف من نسخة للتانية. التوثيق الرسمي بيحوّل للحالة دي على [مجتمع GameCI على Discord](https://discord.gg/KcF25qStJU). قول لكلود الأول.
- **«no available seats» أو الرخصة مستهلكة:** حرّر التفعيل القديم من حسابك على <https://id.unity.com/>. رخص Personal بقت بمقاعد، فجهاز ماسك مقعد بيمنع البناء.
- **ما تضيفش خطوة ترجيع رخصة للـ workflow.** `unity-builder` بيرجّع الرخصة اللي فعّلها لوحده لما الـ job يخلص، والترجيع اليدوي «مش ضروري غالبًا» حسب التوثيق.

## ملحوظات

- نسخة Unity في الـ workflow لازم تفضل `6000.6.10f1`، نفس نسخة المشروع.
- نسخة Google Play الموقعة هتحتاج Secrets إضافية للـ keystore. دي خطوة وقت النشر، مش دلوقتي.
- **اختبارات القواعد (`Rules Tests`) مش محتاجة رخصة خالص** وبتشتغل لوحدها على كل push. يعني فيه فحص شغال على المشروع من دلوقتي.
