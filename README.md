Eski adı FPSMonitor / Formerly FPSMonitor

<p align="center"><img src="docs/logo.png" width="96" alt="PeekFPS logo"></p>

# PeekFPS

A dead-simple in-game overlay: FPS, CPU and GPU usage/temperature, GPU power (W), VRAM and RAM — in the corner you choose.
Think RivaTuner, without the 200 settings. Works on NVIDIA, AMD and Intel.
Available in English, Türkçe, Deutsch, Español, Français, Italiano, Português, Русский, 中文 and 日本語.

**İndir / Download:** [PeekFPS-Setup (latest release)](../../releases/latest) — Windows 10/11, 64-bit

```
GPU   97%  71°C
VRAM  18.2 / 24.0 GB
CPU   34%  62°C
RAM   14.1 / 64.0 GB
FPS   144  6.9 ms
```

## Kullanım (TR)
1. [Releases](../../releases/latest) sayfasından `PeekFPS-Setup-x.y.z.exe`'yi indir, çalıştır ve kur. Masaüstüne ve Başlat menüsüne kısayol eklenir. Kurulumda **Windows açılınca arka planda başlat** seçeneği de sorulur (varsayılan işaretli): bilgisayar açılınca tepside sessizce başlar, UAC sormaz. Başka bir şey (.NET vb.) kurman gerekmez; CPU sıcaklığı için gereken PawnIO sürücüsü de kurulur (kurulumda ayrı seçenek, varsayılan işaretli; internet gerekir). Uygulama yönetici izni ister (FPS ölçümü için gerekli).
2. Oyunu aç (tam ekran ya da pencereli): overlay kendiliğinden görünür. Varsayılan kısayol **Ctrl+Shift+O** ile istediğin an kapat ve geri aç: kısayol **Ne zaman görünsün?** seçimini **Gösterme** yapar, bir daha basınca önceki seçime (*Oyun açıkken* ya da *Hep göster*) döner. Penceredeki işaret de buna göre değişir, pencereden yaptığın seçim her zaman hemen geçerlidir; kısayol ayarlardan değiştirilebilir (**Göster / gizle kısayolu** kutusuna tıklayıp yeni kombinasyona bas).
3. Açılan pencereden ayarla (kapatınca tepside çalışmaya devam eder; geri açmak için tepsi simgesine çift tıkla):
   - **Ekranda nerede dursun?** Hazır köşelerden birini seç ya da **Sürükleyerek taşı**'ya basıp penceredeki küçük ekranda göstergeyi sürükle (overlay ekrandaysa o da anında birlikte kayar). Hazır konumlar overlay'i boşluksuz, ekranın kenarına tam bitişik koyar (her monitörde ve ölçeklemede); sürükleyerek koyduğun konum olduğu gibi kalır, hazır bir konum seçince onun yerini alır.
   - **Neler görünsün?** Hangi değerlerin görüneceği. 1% low: son 30 saniyedeki en yavaş %1 karenin ortalaması (kare tabanlı, CapFrameX/FrameView yöntemi). **Uyarı renkleri** (varsayılan kapalı): GPU 85 °C ve üstü, CPU 90 °C ve üstü kırmızı; 1% low, son 30 saniyenin ortalama FPS'inin yarısının altındaysa sarı. Renk, değer 2 °C (1% low için ortalama FPS'in %5'i) geri inene kadar sürer.
   - **Standart / Gelişmiş** (pencerenin üstünde, ortada): *Standart* sade. *Gelişmiş* pencereyi sağa genişletip **Sensörler** listesini açar: CPU, GPU ve RAM sensörlerinden (çekirdek başına sıcaklık, MHz, Watt, yük vb.) işaretlediğin overlay'de hemen görünür. Liste donanıma (CPU, GPU, RAM), onun altında açılır-kapanır türlere (Sıcaklık, Güç, Saat hızı, Yük, Bellek, Diğer) ayrılır; **Ara** kutusu kapalı gruplarda da arar ve eşleşen grubu açar.
   - **Dil**: sağ üstteki listeden seç (10 dil). İlk açılışta Windows'un dili kullanılır.
   - **Ne zaman görünsün?** *Oyun açıkken* (varsayılan), *Hep göster* ya da *Gösterme*; aynı anda yalnızca biri seçili olabilir.
   - **Yazı boyutu**: overlay yazısını büyütüp küçült.
   - **Arka plan** ve **Yazı rengi** (alt satır): overlay'in arka plan saydamlığını (%0-100) ve rengini seç (Renkli, Beyaz, Sarı, Yeşil, Camgöbeği, Kırmızı).

**CPU sıcaklığı "—" mi görünüyor?** CPU sıcaklığı (Intel ve AMD) PawnIO sürücüsü gerektirir. Kurulumda kurulmadıysa (internet yoktuysa ya da seçeneğin işaretini kaldırdıysan) penceredeki **PawnIO'yu kur** butonuna bas; yeniden başlatmaya gerek yok. Elle kurmak istersen: `winget install namazso.PawnIO -e`

**Windows ile başlatmayı değiştirmek:** kurulum dosyasını yeniden çalıştır → **Onar** → kutuyu işaretle ya da kaldır. Ya da Görev Yöneticisi → **Başlangıç uygulamaları** → PeekFPS → Devre dışı bırak / Etkinleştir.

**Kurulum dosyası PeekFPS kuruluyken açılırsa** üç seçenek sunar: **Onar** (aynı sürümü yeniden kurar, ayarlar korunur), **Kaldır**, **Güncelle** (kurulum dosyası daha yeni bir sürümse). Açık PeekFPS'i kendisi kapatır.

**Kaldırma:** Windows Ayarları → Uygulamalar → PeekFPS. PawnIO sürücüsü kalır (başka uygulamalar da kullanabilir); onu da kaldırmak için: `winget uninstall namazso.PawnIO -e`

## Usage (EN)
Download `PeekFPS-Setup-x.y.z.exe` from [Releases](../../releases/latest) and run it (adds desktop and Start menu shortcuts, asks whether to "Start in the background with Windows" (checked by default: it starts silently in the tray at logon, no UAC prompt), also installs the PawnIO driver needed for CPU temperature, a setup option checked by default; nothing else such as .NET is needed; uninstall from Windows Settings). The app needs admin for FPS capture. Start a game and the overlay appears; the default hotkey **Ctrl+Shift+O** turns it off and on any time (it sets "When to show it?" to Never and, pressed again, back to the previous choice; the window shows the change and a choice made there always applies at once) and can be changed in the settings (click the shortcut box and press a new combination). Settings live in the app window (closing it keeps PeekFPS in the tray; double-click the tray icon to reopen): position (pick a preset, or press "Drag to move" and drag the preview on the mini screen; the real overlay follows live if it is showing; presets put it flush against the screen edge with no gap, on any monitor and scaling; a dragged position stays as it is until you pick a preset), language (10 languages, picked from Windows on first run), when to show it (While gaming, Always, or Never), metrics, overlay background opacity and text color, Standard/Advanced at the top of the window (Advanced widens the window with a Sensors list: check any CPU, GPU or RAM sensor, such as per-core temps, clocks, power or load, and it shows on the overlay right away; the list is split by hardware, then into groups that open and close: Temperature, Power, Clock, Load, Memory, Other; Search also looks in closed groups and opens the ones with a match). 1% low: the average of the slowest 1% of frames over the last 30 seconds (frame-based, the CapFrameX/FrameView method). Warning colors (off by default): GPU at 85 °C or more and CPU at 90 °C or more turn red, a 1% low under half the average FPS of the last 30 seconds turns yellow; the color holds until the value is 2 °C (5% of the average FPS for the 1% low) back.
To change start with Windows later: run the setup again → Repair → check or uncheck the box, or Task Manager → Startup apps → PeekFPS → Disable / Enable. If PeekFPS is already installed, the setup offers Repair (same version again, settings kept), Uninstall, and Update (when the setup is newer); it closes a running PeekFPS itself. Start with `--tray` to skip the window.
CPU temperature (Intel and AMD) needs the PawnIO driver: the installer installs it unless its option is unchecked (needs internet), or press "Install PawnIO" in the window, or run `winget install namazso.PawnIO -e`. CPU usage and RAM are read directly from Windows and work on any CPU. Uninstalling PeekFPS keeps the PawnIO driver (other apps may use it); remove it with `winget uninstall namazso.PawnIO -e`.

## Limitations
- Old **exclusive fullscreen** games (some DX9 titles) may draw over the overlay. Borderless/windowed and most modern fullscreen games work.
- FPS is captured with Microsoft ETW via PresentMon. Nothing is injected into the game, so the app is anti-cheat safe. PawnIO is a signed kernel driver; very strict anti-cheats may still react to drivers.
- A game is any app in front that keeps drawing (10+ FPS) and is not a known desktop app (browsers, Discord, Steam, Office, editors...). An unlisted app that animates constantly may be treated as a game.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run ("More info" → "Run anyway"). See the [code signing policy](CODE_SIGNING.md).

## Code signing policy
Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/). No release is signed yet. Signed files, team roles and privacy policy: [CODE_SIGNING.md](CODE_SIGNING.md).

## Sorun bildirme / Reporting problems
Bir hata olursa ayrıntılar `%APPDATA%\PeekFPS\error.log` dosyasına yazılır; bu dosyayı gönder (Win+R → `%APPDATA%\PeekFPS`).
Errors are written to `%APPDATA%\PeekFPS\error.log`; send that file.

## Sürüm notları / Changelog

### 1.9.1
TR:
- Açılış animasyonu daha temiz: "Peek" yazısının çevresindeki parlamada köşeli kutu, "k" harfinin ucundaki kesik, ışının uçlarındaki koyu çizgi ve grafik başlamadan beliren silik "0" kalktı; sayaç sonda halkaya değmiyor. Animasyon daha az işlemci ve ekran kartı kullanıyor.
- Metin düzeltmeleri: kurulumda ve uygulamada birkaç dilde yazım ve terim birliği (ör. Türkçe sensör grubu artık "Saat hızı").

EN:
- Cleaner opening animation: no square box in the glow around "Peek", no cut at the end of the "k", no dark line at the ends of the light beam and no faint "0" before the graph starts; the counter no longer touches the ring at the end. The animation uses less CPU and GPU.
- Text fixes in the setup and the app: spelling and consistent terms in several languages.

### 1.9.0
TR:
- PeekFPS'i açınca ayar penceresinden önce kısa bir açılış animasyonu görünüyor. Yalnızca uygulamayı kendin açtığında çıkar; Windows açılışında arka planda başlarken görünmez.
- Tıklayarak ya da Esc ile geçilir. Windows'ta animasyon efektleri kapalıysa yerine kısa süre sabit logo görünür.

EN:
- Opening PeekFPS now shows a short animation before the settings window. Only when you open the app yourself; it does not show when PeekFPS starts in the background with Windows.
- Click or press Esc to skip it. If animation effects are off in Windows, a static logo is shown briefly instead.

### 1.8.0
TR:
- Overlay'in arka planı hazır konumlarda ekranın ilk pikselinden başlıyor: kenara değen köşeler artık yuvarlak değil, köşedeki küçük boşluk kalktı.
- "Windows açılınca arka planda başlat" artık kurulumda soruluyor (varsayılan işaretli); penceredeki kutu kalktı. Görev Yöneticisi → Başlangıç uygulamaları'nda "PeekFPS" olarak görünüyor ve oradan devre dışı bırakılabiliyor. Güncellemede mevcut seçim korunuyor.
- Kurulum dosyası PeekFPS kuruluyken açılınca Onar, Kaldır ve Güncelle seçeneklerini sunuyor. Onar'da Windows ile başlatma kutusu mevcut duruma göre geliyor ve değiştirilebiliyor.
- Kurulum ve kaldırma açık PeekFPS'i kendisi kapatıyor, "uygulamayı kapatın" uyarısı çıkmıyor.
- Standart ↔ Gelişmiş geçişinde pencere ortasını koruyor, iki yana eşit büyüyüp küçülüyor; ekrandan taşacaksa içeri kayıyor.
- Sensör aramasındaki metin, liste yeniden yüklenince de uygulanıyor.
- Göster / gizle kısayolu artık "Ne zaman görünsün?" seçimini değiştiriyor: Gösterme yapıyor, bir daha basınca önceki seçime dönüyor; pencere ve tepsi menüsü hemen güncelleniyor. Kısayol kullanıldıktan sonra penceredeki seçimin etkisiz kalması düzeldi.

EN:
- The overlay background starts at the screen's first pixel in the presets: corners touching the edge are no longer rounded, so the small gap in the corner is gone.
- "Start in the background with Windows" is now asked in the setup (checked by default); the box in the window is gone. It shows as "PeekFPS" in Task Manager → Startup apps and can be disabled there. Updates keep the current choice.
- If PeekFPS is already installed, the setup offers Repair, Uninstall and Update. Repair shows the start with Windows box as it is now and lets you change it.
- Setup and uninstall close a running PeekFPS themselves; no "close the application" message.
- Switching Standard ↔ Advanced keeps the window's center: it grows and shrinks equally to both sides and moves back inside the screen if it would stick out.
- The sensor search text also applies when the list is reloaded.
- The show/hide hotkey now changes "When to show it?": it sets Never and, pressed again, goes back to the previous choice; the window and the tray menu follow at once. Fixed: after using the hotkey, the choice in the window had no effect.

### 1.7.1
TR:
- Hazır konumlar (Sol üst, Üst orta, Sağ üst, Sol alt, Sağ alt) overlay'i artık boşluksuz, ekranın kenarına tam bitişik koyuyor; çoklu monitörde ve ekran ölçeklemesinde de. Penceredeki önizleme de aynısını gösteriyor.
- Sürükleyerek taşı ile koyduğun konum olduğu gibi kalıyor. Hazır bir konum seçince sürüklenmiş konumun yerini alıyor.

EN:
- The presets (Top left, Top center, Top right, Bottom left, Bottom right) now put the overlay flush against the screen edge with no gap, also on multiple monitors and with display scaling. The preview in the window shows the same.
- A position set with "Drag to move" stays as it is. Picking a preset replaces it.

### 1.7.0
TR:
- Pencerenin üstünde yeni Standart / Gelişmiş seçici. Gelişmiş'te sensörler artık ayrı pencerede değil, ayarların sağındaki panelde: donanıma ve türe göre gruplu (Sıcaklık, Güç, Saat, Yük, Bellek, Diğer), aranabilir. İşaretlediğin sensör overlay'de hemen görünür; Standart'a dönünce gizlenir.
- "Kenarda küçük boşluk bırak" seçeneği kaldırıldı: overlay her zaman ekran kenarından biraz içeride durur.
- FPS gelmediğinde sebebi bulmak daha kolay: PresentMon kare vermezse (oyun öndeyken 10 sn ya da oyun tanınmasa bile GPU 30 sn yükteyken) veya ETW olaylarının kaybolduğunu bildirirse bu `error.log` dosyasına yazılır. Uygulama eskisi gibi çalışır.

EN:
- New Standard / Advanced switch at the top of the window. In Advanced, sensors are no longer in a separate window but in a panel to the right of the settings, grouped by hardware and kind (Temperature, Power, Clock, Load, Memory, Other) and searchable. A ticked sensor shows on the overlay right away and hides in Standard.
- The "Leave a small gap at the edge" option is gone: the overlay always keeps a small gap from the screen edge.
- Easier to find out why FPS is missing: if PresentMon gives no frames (10 s while a game is in front, or 30 s while the GPU is busy even when no game is recognized) or reports lost ETW events, this is written to `error.log`. The app works as before.

### 1.6.1
TR:
- Kurulumda PawnIO artık ayrı bir seçenek (varsayılan işaretli). İşareti kaldırırsan kurulmaz; sonradan penceredeki **PawnIO'yu kur** butonuyla kurabilirsin.

EN:
- PawnIO is now a separate option in setup (checked by default). Untick it to skip the driver; the **Install PawnIO** button in the window can install it later.

### 1.6.0
TR:
- Yeni ad: PeekFPS (eski adı FPSMonitor). Güncellemede ayarlar ve Windows ile başlatma kendiliğinden yeni ada taşınır.
- Windows ile başlatma görevi artık uygulamanın başka bir kopyası açılınca kaybolmuyor.

EN:
- New name: PeekFPS (formerly FPSMonitor). On update, settings and start with Windows move to the new name by themselves.
- The start with Windows task no longer disappears when another copy of the app is opened.

### 1.5.0
TR:
- GPU gücü: GPU satırında ekran kartının çektiği güç Watt olarak görünebiliyor (varsayılan kapalı, "Neler görünsün?" bölümünden açılır).
- 1% low: FPS satırında son 30 saniyedeki en yavaş %1 karenin FPS'i görünebiliyor; takılmaları ortalama FPS'ten daha iyi gösterir (varsayılan kapalı).
- Uyarı renkleri: GPU 85 °C, CPU 90 °C ve üstünde kırmızı; 1% low son 30 saniyenin ortalama FPS'inin yarısının altına düşerse sarı (varsayılan kapalı). Uyarı rengi satırın kendi rengiyle aynıysa diğer uyarı rengi kullanılır (sarı yerine kırmızı, kırmızı yerine sarı).
- Birden çok çizim zinciri (swapchain) kullanan oyunlarda FPS artık doğru: FPS, oyunun en çok kare çizen asıl görüntüsünü izliyor; ek pencere ya da katmanların kareleri FPS'e karışmıyor.
- FPS ölçümü PresentMon'un farklı sürümlerine karşı daha sağlam: sütun adları büyük/küçük harf ve boşluk farkı gözetmeden eşleniyor; gereken bir sütun yoksa sessizce bozulmak yerine hata kaydına bir kez yazılıyor.

EN:
- GPU power: the GPU line can show the graphics card's power draw in watts (off by default, turn it on under "What to show?").
- 1% low: the FPS line can show the FPS of the slowest 1% of frames over the last 30 seconds; it shows stutter better than average FPS (off by default).
- Warning colors: GPU at 85 °C and CPU at 90 °C or more turn red; a 1% low under half the average FPS of the last 30 seconds turns yellow (off by default). When the warning color is the line's own color, the other warning color is used (red instead of yellow, yellow instead of red).
- Correct FPS in games that use more than one swap chain: FPS follows the game's main picture (the one drawing the most frames); frames from extra windows or layers no longer mix in.
- FPS capture copes better with different PresentMon versions: column names are matched ignoring case and spaces, and a missing required column is written to the error log once instead of failing silently.

### 1.4.1
TR:
- Oyunlarda FPS'in "--" olup kaybolması düzeltildi: FPS ve kare süresi PresentMon'un kare saatinden hesaplanıyor; "--" yalnızca 2 saniye hiç kare gelmezse görünüyor.
- Göster/gizle kısayolu artık değiştirilebiliyor (varsayılan Ctrl+Shift+O).
- PawnIO sürüm kontrolü: 2.1.0'dan eskiyse tek tıkla güncelleme öneriliyor (eski sürümler FACEIT ile çalışmıyor), güncelse uyarı çıkmıyor. Güncellemeden önce sensörler kapatılıyor; "yeniden başlatınca geçerli olur" sonucu hata sayılmıyor.
- Hatalar oyunu bölen bir pencere yerine hata kaydına yazılıyor; her hata için bir kez tepsi bildirimi çıkıyor.
- Ayarlar açılışta denetleniyor: geçersiz değerler varsayılana dönüyor, bozuk ayar dosyası `.bak` olarak yedekleniyor.
- PeekFPS çökse ya da kapatılsa da PresentMon arka planda açık kalmıyor.
- PeekFPS kapanınca arkasında izleme (ETW) oturumu bırakmıyor. Kalan oturum FPS ölçümünü engelleyebiliyordu.
- Ayarlar penceresi her dilde 768p ekrana sığıyor; Gelişmiş mod ipucu CPU, GPU ve RAM sensörlerini sayıyor.
- Lisans bildirimleri tamamlandı: pakete dahil tüm üçüncü taraf bileşenler [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) içinde.

EN:
- Fixed FPS turning into "--" and disappearing in games: FPS and frame time now follow PresentMon's frame clock; "--" shows only after 2 seconds without frames.
- The show/hide hotkey can be changed (default Ctrl+Shift+O).
- PawnIO version check: below 2.1.0 a one-click update is offered (older versions don't work with FACEIT); no prompt when it is current. Sensors are closed before the update, and "takes effect after a restart" is no longer reported as a failure.
- Errors go to the error log instead of a dialog that interrupts the game, with one tray notification per error.
- Settings are checked on load: invalid values fall back to the defaults and a broken settings file is kept as `.bak`.
- PresentMon no longer keeps running when PeekFPS crashes or is closed.
- PeekFPS no longer leaves a tracing (ETW) session behind when it closes. A leftover session could block FPS measurement.
- The settings window fits a 768p screen in every language; the Advanced-mode hint lists CPU, GPU and RAM sensors.
- Complete license notices: every bundled third-party component is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

### 1.4.0
- Yeni görünüm ayarları: **Arka plan** saydamlığı (%0-100) ve **Yazı rengi** (Renkli, Beyaz, Sarı, Yeşil, Camgöbeği, Kırmızı). Overlay'e ve önizlemeye anında yansır.
- Alt satır sadeleşti: açıklama yazısı ve Hata kaydını aç butonu kaldırıldı, sağda yalnızca sürüm numarası duruyor. Hata kaydı yine `%APPDATA%\PeekFPS\error.log` dosyasına yazılıyor.

### 1.3.0
- Dil seçimi: English, Türkçe, Deutsch, Español, Français, Italiano, Português, Русский, 中文, 日本語. Sağ üstteki listeden seçilir; ilk açılışta Windows'un dili kullanılır.
- Dil değiştirince pencere, tepsi menüsü ve sensör penceresi anında değişir; yeniden başlatmak gerekmez.
- Kurulum da Windows diline göre 9 dilde açılır (Çince için İngilizce).
- Kısayol meşgulken gösterilen uyarı artık var olmayan butonu değil tepsi menüsünü gösteriyor.

### 1.2.0
- Yeni **Ne zaman görünsün?** seçimi: *Oyun açıkken*, *Hep göster* ya da *Gösterme*. Aynı anda yalnızca biri seçili olabilir; eski "Oyun yokken de göster" kutusunun yerini aldı.
- Penceredeki "Overlay'i göster / gizle" butonu kaldırıldı (Ctrl+Shift+O kısayolu ve tepsi menüsü duruyor).
- Kurulum PawnIO sürücüsünü artık sormadan, her zaman kuruyor; CPU sıcaklığı kurulumdan hemen sonra çalışır.

### 1.1.0
- Veriler çok daha anlık: overlay saniyede 4 kez yenileniyor, FPS son yarım saniyeye göre hesaplanıyor, sensörler yarım saniyede bir okunuyor.
- Gecikmeler ve takılmalar giderildi: sensörler artık arka planda okunuyor (her okuma ~100 ms sürüp pencereyi kilitliyordu). Sadece gösterilen ekran kartı okunduğu için işlemci yükü artmadı.
- Tüm ayar değişiklikleri (göstergeler, konum, mod, yazı boyutu) overlay'e ve penceredeki önizlemeye anında yansıyor. Yazı boyutu kaydırıcısının geç değişme hatası düzeltildi.
- Sürükleyerek taşı butonuna basınca göstergeyi penceredeki küçük ekranda sürükleyebiliyorsun; overlay ekrandaysa o da anında birlikte kayıyor, kapalıysa kapalı kalıyor. Gerçek ekranda sürükleme kaldırıldı.
- Yeni seçenek: Kenarda küçük boşluk bırak (açıkken overlay ekran kenarına yapışmaz, kapatınca tam kenarda durur).
- Uzun süre açık kalınca biriken küçük kaynak sızıntıları giderildi.

### 1.0.1
- CPU kullanımı bazı sistemlerde (özellikle AMD) 0'da kalıyordu: artık doğrudan Windows'tan okunuyor, her işlemcide çalışır. RAM de Windows'tan okunuyor.
- AMD Ryzen, AMD Radeon ve Intel Arc için ek sensör desteği: sıcaklık ve VRAM daha fazla sistemde görünür.
- Kurulum, CPU sıcaklığı için PawnIO sürücüsünü de kurabiliyor (varsayılan olarak işaretli).
- Pencerede Çıkış butonu kaldırıldı; kapatmak için tepsi simgesine sağ tıkla, Çıkış'ı seç.

### 1.0.0
- İlk sürüm: FPS, kare süresi, CPU/GPU kullanımı ve sıcaklığı, VRAM, RAM.
- Oyun açılınca otomatik görünme (tam ekran ve pencereli), Ctrl+Shift+O kısayolu.
- Konum seçici (küçük ekran, hazır köşeler, sürükle-bırak), Standart ve Gelişmiş mod.
- Windows ile başlatma, yazı boyutu, hata kaydı, kurulum dosyası.

## Build
Requires the .NET 10 SDK and [Inno Setup 6](https://jrsoftware.org/isdl.php).
```
powershell -ExecutionPolicy Bypass -File build.ps1
```
Runs the tests and builds `dist/PeekFPS-Setup-<version>.exe` and its `.sha256` (version from `src/FPSMonitor/FPSMonitor.csproj`).
Releases: a `v*` tag makes GitHub Actions run the same `build.ps1` and upload the setup to a draft release;
check it with `tools\release-check.ps1 -Tag <tag>`, then publish the draft by hand.

The tests also draw every window in all 10 languages to `tests/FPSMonitor.Tests/bin/Debug/net10.0-windows/screenshots/`
and fail if the settings window is taller than a 768p screen or a label is cut off.
Add `-SelfTest` to run `PeekFPS.exe --selftest` after publishing (asks for admin): it checks PresentMon, sensors,
the hotkey, the startup task and the settings file, and writes `%APPDATA%\PeekFPS\selftest.txt`.

### Yayın öncesi elle kontrol / Manual check before a release
These need a real screen and a clean PC, so they are not automated:
- [ ] Overlay appears by itself on top of a real game, windowed and fullscreen, with plausible FPS; the hotkey (default `Ctrl+Shift+O`) hides and shows it, and a new one picked in the settings works at once.
- [ ] Installer on a clean PC (no PawnIO): setup downloads and installs PawnIO, then CPU temperature shows a value.
- [ ] Kill `PeekFPS.exe` in Task Manager (End task): `PresentMon.exe` disappears from the process list too.
- [ ] Desktop shortcut starts the app after one UAC prompt; "Start in the background with Windows" brings it to the tray after a restart.

## License
MIT. PresentMon (MIT), LibreHardwareMonitorLib (MPL-2.0) ve diğer bileşenler pakete dahildir; bkz. [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

MIT. Bundles PresentMon (MIT), LibreHardwareMonitorLib (MPL-2.0) and other components; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
