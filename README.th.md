# Poe2Market

ชี้ไอเทมใน Path of Exile 2 แล้วกด **Ctrl+C** เพื่อดูราคาตั้งขายของชิ้นที่มีออฟใกล้กันตรงข้างเมาส์

[**ดาวน์โหลดสำหรับ Windows x64**](https://github.com/misternay/Poe2Market/releases/latest) · [English](README.md) · [ประวัติรุ่น](CHANGELOG.md)

![ตัวอย่าง Headhunter ที่มี Life 55, Strength 12, Dexterity 13 และ Stun Threshold 29%](docs/example.png)

*ตัวอย่างจากการทดสอบในลีก Conquerors of Wraeclast ตอนนั้นมี 10 ประกาศในช่วง 285–300 Divine ค่ากลางอยู่ที่ 292.5 Divine ราคาจริงเปลี่ยนตามตลาด*

## ติดตั้งผ่าน GameHelper 3.1.0 ขึ้นไป

ก่อนอัปเดตครั้งแรก ปิด GameHelper แล้วคัดลอก settings.json ในโฟลเดอร์ปลั๊กอินไปไว้ใน config/ ถ้ายังไม่มีไฟล์นั้น หรือแตก ZIP รุ่นนี้ทับของเดิมแล้วเปิดปลั๊กอินหนึ่งครั้งเพื่อย้ายค่าอัตโนมัติ ครั้งต่อไปตัวอัปเดตจะเก็บ config/ ไว้ให้

เปิด **Settings → Plugins → Add from GitHub** วาง https://github.com/misternay/Poe2Market แล้วเลือก **Use DLL** ยืนยันและเปิดปลั๊กอิน ครั้งต่อไปเลือก **Check for updates → Update**

## เช็กราคาชิ้นแรก

1. ดาวน์โหลด **Poe2Market-v1.6.4.zip** ในหัวข้อ Assets แล้วแตกไฟล์ลง `GameHelper/Plugins`
2. กด **Reload all plugins** เปิด **Poe2Market** แล้วตรวจลีกให้ตรงกับตัวละคร ปลั๊กอินดึงชื่อลีกและเรตแปลงสกุลเงินจาก LootValue หรือ poe.ninja ให้อัตโนมัติ
3. ชี้ไอเทม (อุปกรณ์, Tablet, Unique, Currency หรือ Gem — รองรับ 9 ภาษารวมไทยและอังกฤษ) แล้วกด **Ctrl+C** เลื่อนเมาส์เข้าหน้าต่างลอยเพื่อปรับม็อดและโหมดค้นหา หรือคลิกนอกกรอบ / กด **Esc** เพื่อปิด

> ลองกด **Try example item** ในหน้าปลั๊กอินเพื่อค้นหา Ruby Ring ตัวอย่างที่มี Life และ Strength ได้ทันที

## อ่านราคาอย่างไร

| ข้อความบนจอ | ความหมาย |
| --- | --- |
| **Low ask median** | ค่ากลางจากประกาศราคาต่ำที่เข้าเงื่อนไข 3–10 รายการ |
| **Only ask / Asks** | พบเพียง 1–2 ราคา ควรเปิดดูประกาศแต่ละชิ้นก่อนตั้งขาย |
| **Nearby rolls** | ราคาอ้างอิงของ Unique ที่ลดขั้นต่ำของออฟตัวเลขบางประเภทเหลือ 90% |
| **All mods present, one roll relaxed** | ต้องมีออฟครบ แต่ยอมให้ตัวเลขหนึ่งออฟต่ำกว่าเกณฑ์ใกล้เคียงได้ |

ตัวอย่าง Headhunter ด้านบนมี **Stun Threshold 29%** เป็น implicit เปิด **Trade filters** แล้วเช็กว่าเลือก Life, Strength และ Dexterity ครบ กด **Apply filters and check price** แล้วใช้ **Copy Trade link** เพื่อดูประกาศจริง ระบบเทียบ Unique จะคงสถานะ Corrupted และเงื่อนไข Charm Slots ที่เลือกไว้

## ปรับให้เข้ากับวิธีเล่น

- **Price hotkey** เลือก A–Z, 0–9 หรือ F1–F12 ร่วมกับ Ctrl, Shift หรือ Alt ได้ เมื่อปล่อยปุ่มลัดที่กำหนด ปลั๊กอินจะส่ง Ctrl+C
- **Listing type** เริ่มที่ Instant Buyout ใช้กับทั้งราคาและลิงก์
- **Max** กำหนดเพดานความเสียหายเมื่อบล็อกของ Svalinn ค่า 0 ต้องตรง 0% เท่านั้น **Exact** ใช้ระดับสกิลที่เลือก หากเห็น **Incomplete comparison** ให้ตรวจออฟที่ไม่รองรับหรือไม่รู้จัก และ Legacy ซ้ำใน Trade filters
- **Quick / Exact 100% / Broad -15% / Base** สลับโหมดบนหน้าต่างลอยได้ทันที ทั้งแบบเทียบเร็ว (พร้อม `[SUM]` ผลรวมต้านทาน/ชีวิต/ค่าสถานะ และ Q20 DPS), แบบเหมือนเป๊ะ 100% (ครบทุกม็อด ค่าโรลเต็ม พร้อมสถานะ Corrupted และ Sockets), แบบผ่อนโรล -15% และโหมด **Base** สำหรับฐานคราฟต์ โดย Tablet และ Unique เริ่มที่ **Exact 100%** อัตโนมัติ
- **Hover ดูม็อดในตาราง Listings + กรองสกุลเงิน/อายุประกาศ** เอาเมาส์ชี้แถวประกาศเพื่อดูม็อดเต็มของชิ้นนั้น กรองตามสกุลเงินและอายุ (`1d / 3d / 1w / 2w`) และกดเปิดเว็บ Trade ได้ตรงๆ
- **Min** เริ่มที่ค่าเต็ม 100% สำหรับ Unique และ Tablet (รวม **uses remaining** ของ Tablet) ส่วน Rare และ Magic ทั่วไปในโหมด Quick เริ่มที่ 85% ดาเมจแบบช่วงเทียบด้วยค่าเฉลี่ย ส่วนเลเวลสกิลและเลเวลเจมใช้ค่าเต็มเสมอ รองรับการคูณค่า Catalyst จาก `Ctrl+Alt+C` ให้ตรงกับเว็บ Trade อัตโนมัติ หรือเปิด **Start Rare/Magic gear at Exact (100%)** ในตั้งค่าได้ ตั้งเป็น 0 เพื่อค้นแค่การมีออฟนั้น
- **ไอคอนไอเทม & Custom Hotkey** เปิด/ปิดได้ในตั้งค่า (`Show item icons`, `Restore clipboard after custom hotkey`) ปุ่มลัดแบบกำหนดเองจะส่ง `Ctrl+Alt+C` เพื่อแสดงป้าย Tier และ `% Roll` พร้อมคืนคลิปบอร์ดให้อัตโนมัติ

<details>
<summary>ถ้าราคาไม่ขึ้น และข้อมูลที่ใช้ค้นหา</summary>

ตรวจว่าเปิด **Quick price overlay** แล้ว ลองคัดลอกอุปกรณ์แล้วกด **Price clipboard item** หากผลว่างให้ตรวจลีก ชื่อฐาน และม็อดที่เลือก หาก Trade จำกัดคำขอ ให้รอตามเวลาที่แจ้ง

ปลั๊กอินส่งลีก ชื่อฐาน ระดับความหายาก ชื่อ Unique และตัวกรองที่เลือกไปยัง PoE2 Trade ไฟล์ `status.json` ในเครื่องมีรายละเอียดการค้นหา หากจะแชร์ปลั๊กอินให้ส่ง ZIP จากหน้า Releases

</details>

[วิธีคอมไพล์](docs/BUILD.md) · [แจ้งปัญหา](https://github.com/misternay/Poe2Market/issues)
