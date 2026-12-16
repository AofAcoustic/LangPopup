# LangPopup

แสดงป้ายบอกภาษากลางจอแล้วค่อยๆ จางหายไป ทุกครั้งที่เปลี่ยนภาษาคีย์บอร์ดบน Windows (เช่น ไทย ⇄ English)

Shows a badge in the middle of the screen that fades away whenever you switch the keyboard language on Windows.

## ความสามารถ / Features

- ป้ายขึ้นแบบนุ่มนวล (เฟดเข้า + ซูม แล้วเฟดออก) ไม่ขโมยโฟกัส และคลิกทะลุได้
- ขึ้นบนจอที่กำลังใช้งานอยู่ (รองรับหลายจอ)
- หน้าตั้งค่า: ขนาด, สีพื้นหลัง, สีตัวอักษร, ความทึบของพื้นหลัง, เวลาเฟดเข้า / ค้าง / เฟดออก พร้อมดูตัวอย่างทันที
- เปิดโปรแกรมอัตโนมัติเมื่อเปิดเครื่อง
- หน้าตั้งค่าเลือกภาษาได้ ไทย / English

---

- Smooth fade + zoom animation; never steals focus and is click-through
- Shows on the monitor you are using
- Settings: size, background colour, text colour, background opacity, fade-in / hold / fade-out times, with live preview
- Start automatically with Windows
- Settings UI in Thai or English

## ดาวน์โหลด / Download

ดาวน์โหลด `LangPopup.exe` จากหน้า [Releases](../../releases) แล้วดับเบิลคลิกเพื่อเปิด

Download `LangPopup.exe` from [Releases](../../releases) and double-click it.

> Windows SmartScreen อาจเตือนเพราะไฟล์ไม่ได้เซ็นชื่อ กด "More info" → "Run anyway"
> Windows SmartScreen may warn because the file is unsigned: click "More info" → "Run anyway".

## วิธีใช้ / Usage

- ไอคอนจะอยู่ที่ System Tray (มุมขวาล่าง) — ดับเบิลคลิกเพื่อเปิดหน้าตั้งค่า, คลิกขวาเพื่อทดสอบหรือปิดโปรแกรม
- The icon lives in the system tray — double-click for Settings, right-click to test or exit.

ค่าที่ตั้งไว้จะบันทึกใน `settings.ini` ข้างไฟล์ `LangPopup.exe`
Settings are saved to `settings.ini` next to `LangPopup.exe`.

## Build จากซอร์สโค้ด / Build from source

ไม่ต้องติดตั้งอะไรเพิ่ม ใช้คอมไพเลอร์ C# ที่มากับ Windows (.NET Framework 4.x)
No extra tools needed: it uses the C# compiler that ships with Windows (.NET Framework 4.x).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

ติดตั้งไว้ที่ `%USERPROFILE%\LangPopup` และตั้งให้เปิดเองตอนเปิดเครื่อง:
Install to `%USERPROFILE%\LangPopup` and start with Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

## ข้อจำกัด / Limitations

ในหน้าต่าง Command Prompt / Terminal บางตัว Windows ไม่แจ้งการเปลี่ยนภาษาให้โปรแกรมอื่นรู้ ป้ายจึงอาจไม่ขึ้น

In some console windows (Command Prompt / Terminal) Windows does not report the language change to other programs, so the badge may not appear.
