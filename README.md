# MBR Bit Düzenleyici (Windows 7 Pro / 10 / 11)

Fiziksel disklerin (`\\.\PhysicalDriveN`) 0. sektöründeki **512 baytlık Master Boot Record (MBR)** verisini doğrudan okuyup **tek tek bit** veya **hex** düzeyinde manuel olarak düzenlemenizi sağlayan, sıfır harici bağımlılıklı Windows masaüstü aracı.

## Çıktılar ve Windows 7 Pro Uyumluluğu
- **`bin\MbrBitEditor.exe`** (`.NET Framework 4.0`, `AnyCPU`): Tek dosya olarak çalışır (`.config` gerektirmez). Windows 10/11 ve `.NET 4.x` yüklü Windows 7 Pro sistemlerde doğrudan çalışır.
- **`bin\MbrBitEditor_Win7_Net20.exe`** (`.NET Framework 2.0/3.5`, `AnyCPU`): `.NET 4` kurulu olmayan temiz/çevrimdışı Windows 7 Pro (32-bit ve 64-bit) sistemlerde kutudan çıktığı haliyle doğrudan çalışır.
- Gömülü UAC manifesti (`requireAdministrator`) ile açılışta otomatik olarak Yönetici yetkisi ister.

## Özellikler
- **Fiziksel Disk Erişimi (`\\.\PhysicalDriveN`)**: Tüm fiziksel diskleri model, boyut, sektör boyutu ve `[SİSTEM DİSKİ]` etiketiyle listeler.
- **512 Baytlık Renkli MBR Hex + ASCII Haritası**:
  - `0x000–0x1B7`: Bootstrap Kodu
  - `0x1B8–0x1BB`: Disk İmzası (NT Disk ID)
  - `0x1BC–0x1BD`: Ayrılmış / Kopya Koruma
  - `0x1BE–0x1FD`: 4 Bölüm Tablosu Kaydı (16'şar bayt)
  - `0x1FE–0x1FF`: Önyükleme İmzası (`0x55 0xAA`)
- **Manuel Bit Düzenleyici (`b7` → `b0`)**: Seçili baytın 8 bitini ayrı ayrı tıklayarak `0`/`1` çevirme, Hex/İkili/Onluk doğrudan giriş, `NOT`, `<<`, `>>`, `0x00`, `0xFF`, `Ctrl+Z` (baytı geri al).
- **Canlı MBR Yapı Çözümleyici**: Disk imzası, `0x55AA` geçerliliği, GPT Koruyucu MBR (`0xEE`) uyarısı ve 4 bölüm kaydının canlı LBA/tip/boyut tablosu.
- **Güvenlik Mekanizmaları**:
  - Her fiziksel disk yazımından önce diskin o anki sektör 0 verisini `backups\MBR_PhysicalDriveN_YYYYMMDD_HHMMSS.bin` olarak **otomatik yedekler** (yedek alınamazsa yazmayı iptal eder).
  - Yazmadan önce değişen her baytı ve her biti (`b7(1->0)`) gösteren onay ekranı + `"YAZ"` doğrulaması ister.
  - `FILE_FLAG_NO_BUFFERING | FILE_FLAG_WRITE_THROUGH` ve sayfa-hizalı (`VirtualAlloc`) tamponla yazar; yazma sonrası sektör 0'ı geri okuyup **512 bayt doğrulama** yapar.
  - 4K sektörlü (4Kn) disklerde 512..4095 arasındaki baytları korur.

## Derleme ve Test
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
