# Kart masası (deney, `experiment/card-table`)

Durum: **DENEY**. Kurallar değişmedi (`V5_DESIGN.md`, `V5_ENGINE_SPEC.md`, kural kimliği `v5.3-kayit`); bu belge yalnızca
sunumu anlatır. Eski ofis sunumu `-office` başlatma argümanıyla açılır; bu dalda varsayılan masadır.

## 1. Neden?

- Oyun yeterince eğlenceli bulunmadı; ofis kısmı fazla karmaşık geldi. Her oyuncu kendi ofisinde tek başına: bilgisayar
  ve uygulamaları, masa telefonu, kasa kutusu, nöbet çizelgesi, kasetçalar, mantar pano. Bütün bunlar görev başına
  **tek bir seçim** için.
- Oyun testlerinde eğlence toplantı odasından geldi: oturan karakterler, tepkiler, yaramazlıklar, projektör.
- Deney: **herkes maç boyunca toplantı masasında oturur ve kararlar kartla verilir.**

## 2. İki fiil

1. **Elindeki kartları oyna.** Ekranın altında bir el var. Kart oynamak mevcut bir fiildir (görev seçimi, dosya aç / yırt,
   kayıt, sızdırma).
2. **Bir arkadaşına tıkla.** Oturan bir arkadaşına bakıp E (ya da sol tık): küçük bir menü açılır: **Ara**, **Prim
   gönder** (1 / 2 / 3 / 5, onaylı), **Mesaj**.

Kontroller (masada):

| Tuş | Ne yapar |
|---|---|
| Fare | Bak (oturduğun yerden, ±55°; projektöre kadar dönebilirsin) |
| 1 … 9 | Elinden kart seç (el kalkar, imleç serbest kalır) |
| Enter | Seçili kartı oyna (dosyada önce soru) |
| Backspace | Görev kartını geri al ve değiştir / soruyu iptal et |
| Delete | Seçili dosyayı yırt (önce soru) |
| E / sol tık | Arkadaşa: kişi menüsü. Boşluğa: elini kaldır / indir (oylamada pusula) |
| Sağ tık | Elini kaldır / indir |
| Y / N | Gelen aramayı cevapla / reddet; N görüşmeyi kapatır |
| R | Görüşmedeyken kaydı başlat (Kayıt kartıyla aynı) |
| Q / Tab | Klasör (bilgi) / projektöre yakından bak |
| G, V, Esc | Yaramazlık çarkı, bas-konuş, geri / menü (değişmedi) |

Bir botla görüşürken 1 / 2 / 3 botun sorularıdır (eskisi gibi); el kartları o sırada fareyle seçilir.

## 3. Akış

Girişten Sonuç'a kadar bütün aşamalar toplantı odasında, oturarak oynanır: görevler, açıklamalar, molalar, Hafta Sonu
Nöbeti ve Kriz telefonları dahil. Ofis sahnesi masa kipinde hiç kullanılmaz.

- **Giriş:** müdür haftanın gündemini söyler (köşede not); projektörde gündem.
- **Görev:** müdür görevi duyurur: görev kartı birkaç saniye ekranın ortasında büyük durur ("Müşteri Bonusu · havuz 6",
  seviye, "Ortağın: Sarı"), sonra sol kenara yerleşir. El kendiliğinden kalkar; iki seçim kartından biri kapalı oynanır.
  Açıklanana kadar geri alınıp değiştirilebilir (motor yeniden göndermeye zaten izin veriyor).
- **Masada:** kartını oynayan herkesin önünde kapalı bir kart belirir (herkes görür; `LinePlayerView.Submitted` zaten
  herkese açık). Projektörde "Kapalı kart: 3/4" ve kim oynadı.
- **Açıklama:** grubundakilerin kartları (masada ve görev kartında) döner ve primin yazılır; diğer grupların kartları
  dönmeden toplanır. Herkese açık sonuç projektörde: "2 kişi hepsini aldı", kasa, nöbet listesi. Hafta Sonu Nöbeti'nde
  herkesin kartı döner, çünkü liste zaten herkese açık.
- **Mola, Kriz telefonları:** masada; aramalar kişi menüsünden. Görüşen iki karakter herkesin önünde telefonu kulağına
  götürür; ne konuşulduğu gizli kalır (ses eskisi gibi 1'e 1). Hat panosu projektörde: "Sarı — Mavi 0:40".
- **Toplantı, Kriz oylaması, Final, Sonuç:** eskisi gibi (pusula, savunma, masa açılışı, tören).

## 4. Kartlar

| Kart | Ne zaman | Ne yapar (mevcut fiil) |
|---|---|---|
| Görev seçimi (2 kart): Paylaş / Hepsini al · Kasaya dokunma / Kasadan al · Nöbet tutarım / Tutmam | Görev süresince | `SubmitTask` (kapalı; değiştirilebilir). Kartta kısa kural ve maçın sayısı (+3, +5, −1 suç…) |
| **Dosya** (kırmızı): "Dosya: Sarı · Müşteri Bonusu · Aç: +4 suç" | Açıklamadan Kriz telefonlarının sonuna kadar | **Aç** (`FileOpen`) ya da **Yırt** (`FileShred`), ikisi de onaylı |
| Hakkında dosya var: Sarı (gri, oynanmaz) | Biri senin hakkında dosya tutarken | Sadece bilgi (yalnızca hedef görür) |
| **Kayıt** (bir kullanımlık) | Bağlı bir görüşmede oynanır | `Record` |
| **Kaydı sızdır: Sarı ile görüşme** | Toplantı ve final tartışması (önceden soluk) | `Leak` |

Ayrıca sağ alt köşede kendi primin: çip destesi ve sayı (yalnızca sen görürsün). Her arkadaşın önünde masa kenarında küçük
bir isimlik: adı, herkese açık suçu (• işaretleri ve sayı), ADAY / KOVULDU, "telefonda". Suç tahtası duvarda duruyor.

## 5. Bilgi kuralları (sızıntı yok)

- Kimin elinde dosya olduğu hiçbir zaman herkese gösterilmez; yalnızca isimsiz sayaç ("Açılmamış dosya: N") herkese açık.
  Dosya kartı yalnızca tutanın elinde, "hakkında dosya var" kartı yalnızca hedefin elinde.
- Ortağın açılan kartı yalnızca grup üyelerine gösterilir (görünüm zaten yalnızca grubun seçimlerini taşır); diğerleri
  kartları dönmeden kaldırılırken görür. Eşleşmeler de herkese açık değil: "Ortağın: X" yalnızca senin görev kartında.
- Projektör ve isimlikler yalnızca herkese açık bilgiyi gösterir (kapalı kart sayısı, hat panosu, suç, nöbet listesi).

## 6. Masa kipinde gizlenenler

- Ofis sahnesi ve ofis arayüzü: bilgisayar (KOVA OS), masa telefonu, kasa kutusu, nöbet çizelgesi, kasetçalar, mantar
  pano, çekmece, yürüme, ofis kısayolları (Q bilgisayar, Tab telefon) ve ofis ipuçları.
- Klasör (Q) yalnızca bilgi: **Sohbet**, **Dosya** (toplantının herkese açık kaydı, sonuçta tam açılış) ve **Kurallar**.
  Eylemler, Havale ve Yaramazlıklar sekmeleri gizli (eylemler elde ve kişi menüsünde; yaramazlıklar G çarkında).
- "Nasıl oynanır": 2. sayfa (masada oyun: iki hamle), 8. sayfa (telefon, kayıt) ve 12. sayfa (yaramazlıklar) masa
  sürümüyle değişir; `-office` eskilerini gösterir.

## 7. `-office`

`BirimizKovulacak.exe -office` eski sunumu açar: görevler, molalar ve Kriz telefonları ofiste (`LaunchArgs.Office`). Ofis
mock'ları (`-uimock "v5.office*"`, `"v5.task*"`, `"v5.files_office*"`) de `-office` ile alınmalı. Masa ve ofis aynı ağ
protokolünü kullanır; karışık bir masa (biri ofiste) çalışır ama yalnızca test içindir (bakış yönü o zaman görev
aşamalarında paylaşılmaz).

## 8. Kod

| Dosya | Ne |
|---|---|
| `Scripts/Boot/LaunchArgs.cs` | `-office`, `LaunchArgs.Table` |
| `Scripts/Net/LineDrivers.cs` | Masa kipinde her aşama toplantı odasında; masadaki kartlar ve telefondakiler (`TableProps`); ekran görüntüsü planı |
| `Scripts/Net/HostLineController.cs` | Bakış yönü görev aşamalarında da paylaşılır |
| `Scripts/Rooms/MeetingRoom.Cards.cs`, `SeatedBean.cs` | Masadaki kartlar (kapalı / dönen / toplanan); kolu kulağa kaldıran "Phone" katmanı |
| `Scripts/UI/Meeting/TableHand.cs` | El (`TableHand`) ve görev kartı (`TableTask`) |
| `Scripts/UI/Meeting/TablePeople.cs` | Kişi menüsü ve arama ekranı (zil kartı, görüşme hapı, bot balonu) |
| `Scripts/UI/Meeting/TableSeats.cs`, `TableText.cs` | İsimlikler; masa cümleleri |
| `Scripts/UI/Meeting/MeetingUi.cs`, `MeetingFolder.cs`, `MeetingProjector.cs`, `MeetingText.cs` | Bağlantılar; bilgi klasörü; projektörün masa slaytı; masa cümleleri |
| `UI/Resources/ui/styles/table.uss` | Görünüm |
| `Scripts/UI/Dev/TableMock.cs` | Mock'lar: `-uimock "v5.table*"` |
| `StreamingAssets/Localization/*.v5.json` (`v5.table.*`), `tr/en.json` (`howto.table.*`) | Metinler (TR + EN) |

Ayrıca: `UIRoot` toplantı odasında da "E / tık nişangâhtakine" izin verir (önceden ofisin yürüme bayrağına bağlıydı, bu
yüzden toplantıda bir arkadaşa ya da projektöre E ile tıklamak çalışmıyordu).

## 9. Doğrulama (2026-12-06)

- Kural motoru (`Core/Line`) değişmedi: dört test takımı aynen geçiyor (375 / 51 / 20 / 109). LineSim standart komutla
  yeniden üretildi; çıktı yalnızca "Wall seconds" satırında farklı (dosya geri alındı, işlenmedi).
- `compile_check.py --rsp`, `loc_check.py`, `loc_parity_meeting.py`: OK. `Tools/build.ps1`: OK.
- Mock'lar: `Builds/mock/c1_1920`, `Builds/mock/c1_1600` (13 senaryo, 0 hata).
- Bot koşuları (`-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`): `Builds/runs/c1_p4`,
  `Builds/runs/c1_p6`, `verify_logs.py` PASS (Dürüst botlar hiç yalan söylemedi). Ekran görüntüleri `shots/` altında.

## 10. Bilinen eksikler

- Masadaki kartların yüzü sadece renk (yeşil / kırmızı); yazı yok. Ne oynandığı görev kartında yazıyor.
- Kart oynamak için imleç serbest kalır, bakmak için elin inmesi gerekir (E, sağ tık, Esc). Görev başında el kendiliğinden
  kalkar.
- Ayarlar'daki tuş listesi hâlâ ofis tuşlarını sayıyor (bilgisayar, telefon, yürü).
- Karton paravan yok (isteğe bağlıydı).
- Toplantıda yaramazlık çarkı aynı; görev ve molada çark açılsa da yaramazlıklar motor gereği çalışmaz.
- Bot görüşmesindeyken 1 / 2 / 3 botun soruları; el kartları fareyle.
- "Telefonunu çaldır" yaramazlığının tepkisi controller'da olmayan bir "Phone" durumunu istiyor, oynamıyor (eski bir
  hata; masadaki telefon kolu ayrı katmanı kullanır).
- Uzun başlıklı kartlarda (iki satır) kural satırı 1600 genişlikte bazen kırpılıyor.
