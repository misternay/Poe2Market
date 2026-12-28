# Poe2Market 1.5.4 | Item Price Check

Default listing type is Instant Buyout (Trade status: securable). Change Listing type in the plugin settings or Trade filters.

แตก ZIP ลง GameHelper/Plugins แล้วเลือก Reload all plugins เปิด Poe2Market แล้วชี้ไอเทมในเกม กด Ctrl+C ครั้งเดียวเพื่อค้นราคาและแสดงข้างเมาส์ 7 วินาที คลิกซ้ายหรือกด Esc เพื่อซ่อน ระบบส่งข้อมูลตัวกรองไป PoE2 Trade อัตโนมัติ หากต้องการใช้แบบเดิม ปิด Ctrl+C quick price overlay แล้วเปิด Show item price window

กด Test price เพื่อทดสอบการค้นหา Ruby Ring ตัวอย่างโดยไม่ใช้คลิปบอร์ด ตรวจว่าเลขเวอร์ชันใน GameHelper และหน้าต่างปลั๊กอินเป็น 1.5.4 ก่อนทดสอบ

1. ตรวจลีก ชี้ไอเทมในเกม กด Ctrl+C แล้วกด Read item + price ใช้ข้อความไอเทมภาษาอังกฤษ ระบบส่งชื่อฐาน ความหายาก ลีก ม็อดที่เลือก และชื่อ Unique ไปยังตลาด PoE2 เพื่อค้นหาประกาศ
2. ดู Suggested ใต้ชื่อไอเทม ถ้ามีเพียง 1–2 ประกาศจะเห็นราคาตั้งขายแทน หากไม่มีให้กด Drop last mod แล้ว Check selected mods ดู ช่วงราคาและจำนวนตัวอย่าง เลือก Asking prices เพื่อดูราคาแต่ละประกาศ
3. เปิด Trade filters เพื่อเลือกม็อดและปรับ Min แล้วกด Check selected mods ค่าเริ่มต้นใช้ 85% ของค่าตัวเลขเดี่ยว ปัดลง ค่า 0 ค้นหาม็อดโดยไม่กำหนดขั้นต่ำ ตรวจว่าม็อดสำคัญถูกเลือก บรรทัดที่จับคู่ไม่ได้จะถูกข้าม
4. กด Copy Trade search link หลังค้นสำเร็จเพื่อคัดลอกลิงก์จากรหัสค้นหาของตลาดโดยตรง
5. ราคาแนะนำเป็นค่ากลางของประกาศราคาต่ำที่เข้าเงื่อนไขสูงสุด 10 รายการ ตัดผู้ขายซ้ำเมื่อมีข้อมูล ต้องมีอย่างน้อย 3 ราคา ใช้เรต LootValue ลีกเดียวกันที่อายุไม่เกิน 30 นาทีสำหรับแปลง Chaos/Divine/Exalted เมื่อทำได้ มิฉะนั้นใช้สกุลที่พบมากที่สุดเท่านั้น เป็นราคาตั้งขาย ไม่ใช่ราคาที่ขายได้จริง ระวังม็อดที่ไม่ได้เลือกและประกาศราคาหลอก

## English
Enable Poe2Market. Hover English equipment in the foreground game and press Ctrl+C once. This automatically sends the item filters to Trade. The price appears beside the cursor for seven seconds. Left-click or press Esc to hide it. For manual mode, disable Ctrl+C quick price overlay and enable Show item price window. Use Test price to check a sample Ruby Ring without reading the clipboard. Verify league, copy English equipment text with Ctrl+C, then select Read item + price. The plugin sends the selected trade filters to PoE2 Trade. Expand Trade filters to adjust the league, base or minimum rolls, then click Check selected mods. Copy Trade search link uses the returned search ID. Search starts immediately unless Trade has rate-limited requests. Suggested is the median of up to ten low asking prices, with a minimum of three comparable offers. Review the filters and sample before selling. One or two offers are shown without a recommendation. Local status.json records the last lookup status, selected Trade filters and counts without the raw clipboard text. No trades are submitted. Availability depends on the trade website.

## Development
Write the GameHelper directory to gamehelper.txt in UTF-8. Run dotnet build -c Release using .NET 10 SDK. Run dotnet run --project tests/Tests.csproj with a LootValue cache. Append -- --live for one online test. The stat index uses identifiers from https://www.pathofexile.com/api/trade2/data/stats and may require updates.



กด Ctrl+C บนไอเทมภาษาอังกฤษ แล้วกด Read item + price ระบบจะแยก Base type ของ Magic และ Normal จากรายชื่อฐานที่ฝังในปลั๊กอิน ถ้าช่องว่างให้กรอกชื่อฐานภาษาอังกฤษ เช่น Ruby Ring

For English Magic and Normal items, Read item + price detects the base from the bundled trade list (https://www.pathofexile.com/api/trade2/data/items). Check the Base type field under the item name and correct it if needed.


## ตั้งปุ่มลัดและประเภทประกาศ

เปิดหน้าตั้งค่า Poe2Market แล้วขยาย **Price hotkey** เพื่อเลือก **Modifiers** กับ **Key** รองรับ A–Z, 0–9 และ F1–F12 ค่าเริ่มต้นคือ Ctrl+C หากตั้งปุ่มอื่น ให้ชี้ไอเทมในเกมแล้วกดและปล่อยปุ่มลัด

เลือก **Listing type** เพื่อกำหนดประเภทประกาศที่ใช้คำนวณราคาและสร้างลิงก์ Trade ค่าเริ่มต้นคือ **Instant Buyout** ปลั๊กอินบันทึกการตั้งค่าไว้ใน settings.json ของ Poe2Market

In Poe2Market settings, expand **Price hotkey** and choose **Modifiers** and **Key**. Keys include A–Z, 0–9, and F1–F12. Hover an item and press and release your shortcut. **Listing type** controls both prices and Trade links. Settings are saved locally. The defaults are Ctrl+C and Instant Buyout.

ไอเทม Unique จะค้นจากโรลที่เลือกในระดับเดียวกับไอเทมขึ้นไป โดยคงสถานะ Corrupted และจำนวน Charm Slots ที่เลือก หากผลมีน้อย ระบบจะลองเทียบโรลใกล้เคียงที่ 90% และแสดงแยกเป็นราคาอ้างอิง ถ้ายังไม่มี จะคงม็อดทุกตัวไว้และผ่อนเกณฑ์ตัวเลขหนึ่งม็อด โดยยังบังคับจำนวน Charm Slots และสถานะ Corrupted
Unique lookups start with the selected rolls or better. When there are fewer than three comparable offers, the plugin checks nearby rolls at 90% and labels that price as a reference. If nearby rolls have no priced offers, all selected mods must still exist and one numerical threshold may be missed. Corruption and selected charm capacity stay in the search. The primary and reference links retain their own filters.

