# v6 taslağı: Ortak odalar, "Kasa Sayımı" ve "Nöbet Panosu" (deney dalı `experiment/shared-rooms`)

> **Durum: DENEY (v2).** Kurallar `V5_DESIGN.md` (v5.3, `v5.3-kayit`) üzerine kurulu; bu belge **ortak odaları** ve iki
> görevi anlatır: 2. görevde **Kasa Sayımı** (Kasa Odası), 3. görevde **Nöbet Panosu** (Ortak Salon). Her şey lobi anahtarı
> **`SharedRooms`** ("Ortak odalar") arkasında; bu dalda varsayılan **açık**. Kapalıyken oyun, testler ve LineSim v5.3 ile
> birebir aynıdır. Motorun kesin kuralları: `V5_ENGINE_SPEC.md` §24.

## 1. Yön ve neden

Bugün herkes kendi ofisinde yalnız: görevler bir tık (paylaş / al), ortaklık yalnızca telefonda yaşanıyor. Yeni yön:
**ortak mekân**. v1 dilimi (küçük oda, iki tezgâh) "orada olma" hissini kanıtladı ama oda dardı, elde yapacak iş azdı.
v2 odaları **büyük, dolu ve oynanabilir**: abartılı, çizgi film tadında bir ofis; her yerde dokunulacak, alınacak,
fırlatılacak bir şey var. İş (kasayı açmak, desteleri taşımak, panoya yazmak) ellerle yapılıyor; oyuncaklar (pota, zil,
yazıcı, sebil, döner sandalye, langırt, kahve, otomat) hem eğlence hem **dikkat dağıtma**.

Kanıt yine kişiye özel: herkes yalnızca kendi gözüyle (ya da kasa kamerasının monitöründe) gördüğünü bilir. Toplantı yalnızca
toplam eksiği duyar.

## 2. Görev tarifi

Her ortak oda görevi üç parçadan oluşur:

1. **Ortak, elle yapılan bir iş:** iyi yapılırsa bütün odaya kazandırır.
2. **İş sırasında gizli bir ayartma:** bencil hamle sana prim getirir, işi bozar ya da birini yakar.
3. **Kanıt = kim neyi gördü:** o an sana bakan (ya da monitörden izleyen) görür. Gören bunu yalnızca kendisi bilir ve
   Dosya sistemiyle (`V5_DESIGN.md` §6) kullanır; asla herkese açık gösterilmez.

## 3. Eller: kontroller

Ortak odada fare bakışı, WASD yürüyüş (duvarlara ve eşyalara çarparak). Ekranın ortasındaki nişangâh neye bakıyorsan onu
gösterir; altında **ne yapacağını** söyleyen bir istem çıkar ("E · Desteyi al", "E (basılı tut) · Kilidi çevir", ikinci satırda
kırmızı "R (basılı tut) · Cebine bir banknot").

| Tuş | Ne yapar |
|---|---|
| **E (bas)** | al / bırak / kullan: desteyi, kâğıt topu, ördeği al; makineye koy; zile bas, yazıcıyı çalıştır, su iç, kahve yap, otomat, langırt, sandalyeyi döndür; elindekini bırak |
| **E (basılı)** | kasanın kilidi (iki kişi aynı anda), kasa kamerasını duvara çevir / geri çevir (2 sn), panoya adını yaz / sil (1 sn) |
| **R (basılı)** | gizli hamle: taşıdığın desteden cebine bir banknot (1,5 sn), panodan başkasının adını sil (2 sn) |
| **Sol tık** | elindekini fırlat (kâğıt top, ördek, deste) |

Tutuş sürerken nişangâhın çevresinde bir **halka** dolar: sarı (normal), yeşil (ortak kilit: iki kilidin ortak ilerlemesi),
kırmızı (gizli hamle). Elinde bir şey varken sağ altta bir **taşıma kartı** ("Elinde: deste · makineye bak, E: koy · Sol tık:
fırlat"); kendi elindeki şey kameranın önünde, başkalarınınki ellerinde görünür. Oda içinde R telefon kaydını başlatmaz
(yalnızca gizli hamle mümkünken).

## 4. Kasa Odası (2. görev: Kasa Sayımı)

**Odalar.** 2. görevde her görev grubu kendi Kasa Odası'na girer (ikili; tek sayıda oyuncuda bir oda üçlü). Her oda ayrı,
uzak bir yerde (45 m arayla): odalar birbirini görmez, duymaz. Oda çalışma anında oda kitinden kurulur
(`Resources/RoomKit.asset`: Blender'da yapılmış `Models/Kit/*` + mevcut ofis eşyaları).

**Düzen (≈ 14 × 10 m).** Güney duvarında kapı (girdiğin yer). Kuzey duvarında dev **kasa**: iki ayrı kilit (solda ve sağda,
2,2 m arayla), ortada çarklı kapı; içinde raflarda desteler. Ortada **sayma makinesi** (huni, ekran "k/N", döner ışık,
silindirler, çıkış tepsisi). Batı duvarında köşede **kasa kamerası**, kasayı ve makineyi görür; doğu duvarında kameranın
**monitör masası** (canlı yayın, saniyede ~12 kare). Saklanacak yerler: iki bölme (partition), iki raf dolabı, bir sütun,
büyük saksılar. Oyuncaklar: kâğıt sepeti + **pota** (sayaçlı), yazıcı (3 sn, kâğıtlar uçuşur), **masa zili**, **lastik ördek**,
**su sebili** (içerken "glu glu"), 4 **döner sandalye** (itilir, E ile döner), dosya dolabı, mantar pano, saat, halı.

**İş.**
1. **Kasayı aç:** iki kişi iki kilide bakıp aynı anda **E basılı** tutar; ~1 sn ortak dönüşte kasa açılır (kapı 1,6 sn'de
   ağır ağır açılır, konfeti; kapı sol kilidin önüne doğru açılır, oradaki kişi kapının çevresinden dolaşır). Üçlü odada
   herhangi ikisi (üçüncü bot kasanın önünde bekler, bir kilit 6 sn boş kalırsa onu tutar). Odada tek kişi kaldıysa tek
   kilit 3 sn'de açar.
2. **Desteleri taşı:** rafta bir desteye bak, **E**: deste elinde (%18 yavaş yürürsün). Fırlatılabilir, bırakılabilir.
3. **Makineye koy:** makineye bak, **E**: deste huniye; makine her desteyi **2 sn**'de sayar, **en çok 3** deste kuyrukta.
   Ekranda "k/N"; her deste "ding".
4. **Mühür:** makine odanın **bütün** destelerini sayınca kasa mühürlenir (fanfar, konfeti, "N/N OK"): odadaki herkes
   **+2 prim** (`CountBonus`). Sayılmamış deste kalırsa o odada kimse bonus almaz. Bütün odalar mühürlenince görev 3 sn
   sonra biter.

Deste sayısı haftanın gündeminden: ikili oda **6 / 8 / 10** (küçük / orta / büyük), üçlü oda 1,5 katı.

**Ayartma: cebe koymak.**
- Elinde bir deste varken **R'yi 1,5 sn basılı tut**: desteden bir banknot cebine (+1 prim, açılışta ödenir). Deste yine
  makineye gider ve sayılır (makine eksiği söylemez).
- Oyuncu başına en çok **3** banknot, her desteden en çok **1** (kim alırsa alsın).
- Bu sırada elin cebe gider (banknot elden kalçaya); bu hareketi yalnızca **o an seni gören** oda arkadaşları görür.

**Kamera ve monitör.** Kasa kamerası kasayı ve makineyi görür (yatay ±42°, dikey ±32°, 15 m). Monitörün başındaki (ekrana
≤ 4 m, ekran bakış konisinde, arada eşya yok) biri, kameranın gördüğü bir cebe koymayı **monitörde görür**. Kamerayı
**E basılı 2 sn** ile duvara çevirebilirsin (ya da geri). Çevirmek suç değil ama **iz**: monitörde duvar görünür, panelde
"kamera duvara dönük" yazar, çeviren o sırada görülebilir.

**Dikkat dağıtma.** Zil, yazıcı, potaya atış, sebil, fırlatılan ördek ses yapar; botlar sesin olduğu yere döner (Dürüst
%80, Karışık %60, Açgözlü %40 ihtimalle, 1,2 sn). Açgözlü bot cebe koymadan önce zili çalabilir ya da kamerayı çevirebilir.

**Tanık ve dosya.** Bir tutuş sürerken seni (doğrudan ya da monitörde) gören oda arkadaşı tanık olur. Hırsıza söylenmez.
Tanığa özel bildirim: **"Gördün: {0} kasadan cebine para koydu."** ya da **"Monitörde gördün: {0} kasadan cebine para
koydu."** Görev açıklanınca tanığın elinde hırsız hakkında bir **dosya** olur (açılırsa +3 suç; aynı tanık–hırsız çifti tek
dosya). Toplantıda yalnızca **bütün odaların toplam eksiği**: "Kasalardan toplam N prim eksik." Oda, isim, kanal yok.

**Açılış kartı.** Herkes yalnızca kendi odasını öğrenir: "Oda: bonus +2 · Senin cebin: +1", gördüklerin.

## 5. Ortak Salon (3. görev: Nöbet Panosu)

**Oda (≈ 18 × 14 m).** Bütün ekip aynı salonda. Kuzey duvarında büyük **pano** ("HAFTA SONU NÖBETİ — {N} kişi lazım",
2 sütun × 4 satır el yazısı isimler). Çevrede: kahve köşesi (kahve makinesi, mikrodalga, kupalar, zil), buzdolabı,
**otomat**, su sebili, iki kanepe, puflar, koltuk, sehpa (ördek), duvar TV'si, **langırt**, **pota**, kâğıt sepeti, mutfak
masası ve döner sandalyeler, kupa rafı, portmanto, saksılar, iki sütun.

**İş.** Panoya bak, **E basılı 1 sn**: adın panoya yazılır (kendi renginde, el yazısı, ilk boş hücreye; her isim yazıldığı
hücrede kalır, silinen yerinde leke bırakır, liste kaymaz). Yine E basılı: kendi adını silersin.
Süre bitimine **5 sn** kala pano toplanır: **"Kalemler bırakılsın!"** ve "TOPLANDI" damgası; o an panoda yazılı isimler
**nöbet listesidir** (sonrası Hafta Sonu Nöbeti'nin v5.3 kuralı: liste dolarsa tutmayan +prim, dolmazsa tutmayana suç).

**Ayartma: başkasının adını silmek.** Bir isme bakıp **R basılı 2 sn**: o isim silinir (silik bir leke kalır). Maç başına en
çok **1** silme. Silinen kişiye **söylenmez** (panoya bakarsa görür). Seni o an gören tanıktır: **"Gördün: {0} panodan
{1} adını sildi."** ve açılışta silen hakkında dosya (**+3 suç**, `ShiftEraseBlame`).

## 6. "Kim neyi gördü"

Host'ta, bir tutuş sürdükçe her oda arkadaşı için (`SharedRoom.Witness`):
- **Doğrudan:** hedefin gövdesi (1,05 m) ya da başı gözlemcinin bakış konisinde (yarı açı **35°**), **12 m**'den yakın, arada
  eşya yok (odanın çarpıştırıcılarına ışın; karakterler engel değil).
- **Monitörde (yalnız Kasa Odası):** gözlemci monitöre ≤ **4 m**, ekran konisinde ve görünür; hırsız kameranın görüş
  alanında ve kameradan görünür; kamera duvara çevrilmemiş.
- Bir tutuşun en az yarısı görülmüş olmalı; tutuş bittikten sonraki **0,35 sn** içinde gören de tanık (ekranlar 0,15 sn
  geriden çizer).
- Tutuşun işareti (el cebe gidiyor, isim siliniyor) oda arkadaşlarına yalnızca **o an gördükleri sürece** gönderilir.
- Motor, host'un `ReportSeen(gözlemci, aktör, kaynak)` bildirimiyle deterministik kalır (`LineWitness.Direct / Monitor`).

## 7. Ağ ve fizik

- **Pozlar** (güvenilmez, 15 Hz): istemci kendi pozunu gönderir (konum, bakış, bayraklar, hareket, söz); host odanın
  içinde ve hız sınırında (3,4 m/sn) tutar, gizli hamleyi yalnızca görenlere iletir. İstemciler arkadaşları 0,15 sn geriden,
  ara değerle çizer.
- **Oda durumu** (güvenilmez, 15 Hz, host → odanın üyeleri): kasa, kilitler, kamera, eşyalar (konum, taşıyan, makinede),
  sandalyeler, pota sayacı, yazıcı.
- **Komutlar** (güvenilir, istemci → host): al, bırak, fırlat, kullan. **Sesler** (güvenilir, host → oda): 19 tür, odada
  çalınır (3B).
- **Fizik host'ta:** fırlatılan eşyalar yerçekimi, duvar / tavan / eşya sekmesi, sürtünme (3 alt adım); potadan geçen top
  sayaca yazılır; sandalyeler gövdelerle itilir. İstemci ara değerle çizer. Unity rigidbody kullanılmıyor.
- **Motor (Core/Line)** yalnızca prim / suç / dosya / sonucu değiştiren şeyleri bilir: destelerin durumu, makine, cep,
  pano, tanık. Oyuncaklar ve sesler hiçbir zaman prim / suç değiştirmez.

## 8. Botlar

Bot kararlarını motordaki `LineBot` verir (oda algısı: odada mı, ne taşıyor, makinede / panoda mı, izleniyor mu, kamerada
mı, kasa açık mı); bedeni Unity'deki `RoomAgent` yürütür (0,25 m'lik ızgarada A* yol, birbirinden 0,55 m uzak durma,
takılınca kımıldama; 1,75 m/sn, deste elindeyken 1,45 m/sn, insanlar 2 m/sn).

- **Kasa:** en düşük koltuk sol kilide, sonraki sağa gider ("Öbür kilidi biri tutsun!"); üçlü odada üçüncüsü bekler. Kasa açılınca en yakın desteyi
  alır, makineye götürür (kuyrukta yan yana). **Dürüst** asla cebe koymaz, ara sıra dönüp bakar, vakit varken monitöre
  gider, duvara çevrilmiş kamerayı geri çevirir ("Kamerayı kim çevirdi bunu?"). **Açgözlü** (en çok 3) ve **Karışık** (yazı
  tura, 1–2) cebe koymak isterken önce kamerayı çevirebilir (Açgözlü %60, Karışık %30) ya da zili çalabilir (%45); taşırken
  biri ya da kamera görüyorsa 7 sn'ye kadar sessiz bir köşeye gider; kimse görmüyorken durur ve R'yi tutar.
- **Salon:** gönüllü olan bot panoya yürür ve adını yazar (silinirse yeniden yazar). Açgözlü (Karışık yazı turayla), pano
  kilitlenmeden önceki son anlarda isimler ≤ gereken iken bir rakibin adını, izlenmiyorken siler. Dürüst asla silmez.
- **Oyuncaklar:** işi yokken (ya da kasa mühürlüyken) potaya atar (balistik atış), su içer, sandalye döndürür, zile basar,
  kahve yapar ("Önce kahve."), otomattan alır, langırt çevirir. Sesleri duyunca dönüp bakar.
- **Oda cümleleri** (16 tane, TR + EN, `v5.room.say.*`): "Sayıyorum, sayıyorum…", "Üçlük geliyor!", "Hafta sonu kim
  kalıyor?", "Ben bir şey silmedim!" … Hiçbiri iddia değil (kanıt sayılmaz).
- Kısa koşularda (`-DurationScale`) oyun süresi tabanları: Kasa ≥ 60 sn, Pano ≥ 50 sn (`RoomCountMinPlay`,
  `RoomBoardMinPlay`), yoksa botlar yürüyüp işi bitiremez.

## 9. `SharedRooms` anahtarı

- Lobide "Ortak odalar" kutusu; otomatik koşular için `-sharedrooms on|off`. Bu dalda varsayılan **açık**.
- Motorda `LineSetup.SharedRooms` (varsayılan **kapalı**): kapalıyken 2. görev Küçük Kasa, 3. görev masadaki çizelge;
  maç v5.3 ile aynıdır. LineSim'in standart çıktısı Command ve Wall satırları dışında `v5-sim.txt` ile aynıdır.
- Protokol 11, ayar sürümü 11. Kural kimliği `v5.3-kayit`; ortak odalı maç sonuçta `SharedRooms = true` taşır, host günlüğü
  `rooms=on v=2` yazar.

## 10. Doğrulama (v2)

- **Testler:** CoreTests 427 (`LineCashCountTests`, `LineBoardTests` dahil), TelemetryTests 51, MusicTests 20,
  VoiceTests 109; hepsi geçiyor. `compile_check.py --rsp`: Core, Game, Editor temiz. `loc_check.py` (1304 anahtar, TR = EN)
  ve `loc_parity_meeting.py` OK.
- **Anahtar kapalı = eski oyun:** LineSim standart komutu (`--matches 1000`) Command ve Wall satırları dışında
  `Tools/LineSim/v5-sim.txt` ile birebir aynı.
- **Botlu koşular** (`-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`, `verify_logs.py`):
  - `Builds/runs/r2_p4` (4 kişi; iki ikili Kasa Odası, orta hafta: 8'er deste): kasalar başlangıçtan 8–9 sn sonra
    açıldı; 16 destenin 13'ü sayıldı, mühür yok (60 sn yetmedi); 4 cep (Açgözlü 3, Karışık 1), 2 doğrudan tanık, 2 dosya
    (ikisi de açıldı), kamera 2 kez duvara döndü. Pano: 2 kişi lazım, 3 yazma (silinen yeniden yazdı), 2 silme, 4 silme
    tanığı, 4 dosya; kilitte 1 isim, nöbet eksik. 4/4 süreç aynı sonuç hash'i (3160797296419554701).
  - `Builds/runs/r2_p5` (5 kişi; bir üçlü + bir ikili oda, büyük hafta: 15 + 10 deste): üçlü odanın kasası 8 sn'de
    açıldı (bu turun ilk koşusunda üçüncü bot ilk botla aynı kilide yürüyor, ikisi birbirini itiyor ve kasa hiç açılmıyordu:
    düzeltildi); 25 destenin 16'sı sayıldı, mühür yok; 7 cep, 4 doğrudan tanık, 4 dosya (3'ü açıldı), kamera 4 kez döndü.
    Pano: 3 kişi lazım, 3 yazma, 2 silme, 2 tanık; kilitte 1 isim. 5/5 aynı hash (15325770877760567930).
  - `Builds/runs/r2_p6` (6 kişi; üç ikili oda, orta hafta): 24 destenin 24'ü makineye girdi, bir oda mühürlendi (+2 bonus;
    diğer ikisinde son desteler süre bitmeden sayılamadı); 9 cep, 3 doğrudan tanık, 3 dosya (3'ü açıldı), kamera 4 kez
    döndü. Pano: 3 kişi lazım, 4 isim yazıldı, silme yok (isimler gerekenden fazlaydı), nöbet tutuldu. 6/6 aynı hash
    (18071314920066476558).
  - Üç koşuda da: süreç hatası 0, bot iddia denetimi uyumsuzluğu 0, Dürüst bot hiç cebe koymadı / silmedi; kasa
    açılışları, desteler (taşı → makine), cepler, tanıklar ve pano satırları host günlüğüyle dosya listesi arasında
    tutarlı (`verify_logs.py` yeni Kasa v2 / pano denetimleri). Salonda oyuncaklar kullanıldı (atış 1–9, pota, zil,
    kahve, otomat, langırt, döner sandalye). Monitörden tanıklık bu koşularda hiç oluşmadı (birim testleri kapsıyor).
  - Bu turun önceki derlemesiyle yapılan bir 4 kişilik koşuda (küçük hafta, 6'şar deste) bir oda mühürlendi ve bonusu
    aldı; ikinci odada son deste makinedeyken süre bitti.
- **Ekran görüntüleri:** `Builds/mock/r2_1920`, `Builds/mock/r2_1600` (`-uimock "v5.rooms*"` ve `"v5.hall*"`: oda genel
  görünüşü, kasa kilidi ve açılışı, taşıma, makine ve mühür, cep, monitör, kamera, pota, tanık bildirimleri, açılış kartı,
  dosya; salon, pano, silme, silme tanığı, "Kalemler bırakılsın!", nöbet sonucu; İngilizce örnekler) ve koşuların
  `shots/*count_*`, `shots/*hall_*`, `shots/*board_*` dosyaları.
- **Görsel düzeltmeler (bu turda):** kit eşyaları yatık duruyordu (FBX kökündeki eksen dönüşümü, `KitFix` / `Rebase`);
  isim etiketleri başın 1,5 m üstündeydi (artık baş kemiğine bağlı, tepenin hemen üstünde; yakındakiler küçülür ve
  söner); bildirimler ekranın ortasını kapatıyordu (üste alındı), pano kilidi bandı tanık bildirimiyle çakışıyordu (alta
  alındı); tavan lambaları tavanı beyaza boyuyordu; panoda silinen isim listeyi kaydırıyordu (isimler hücresinde kalıyor);
  beyaz tahta parlıyordu (mat).

## 11. İnsan testinden sonra ayarlanacaklar

| Sayı | Şimdi | Nerede | Neye bakılacak |
|---|---|---|---|
| Kasa oyun süresi | 90 sn (≥ 60) | `Durations.RoomCount`, `RoomCountMinPlay` | 4 kişi 8–12 desteyi taşıyıp oynamaya vakit buluyor mu? |
| Pano oyun süresi | 75 sn (≥ 50), son 5 sn kilit | `Durations.RoomBoard`, `BoardLockSeconds` | Silme için son anlarda gerilim var mı, çok mu uzun? |
| Makine | 2 sn / deste, kuyruk 3 | `CountMachineSeconds`, `CountMachineQueue` | Makinenin başında bekleme sıkıcı mı? |
| Cep tutuşu | 1,5 sn | `CountPocketHold` | Kimse bakmazken yapılabiliyor mu, yoksa hep mi görülüyor? |
| Cep sınırı | 3 / oyuncu, 1 / deste | `CountPocketMax`, `CountPocketPerBundle` | |
| Yazma / silme tutuşu | 1 sn / 2 sn | `BoardWriteHold`, `BoardEraseHold` | Silme fark edilecek kadar uzun mu? |
| Silme sınırı, bedeli | 1, +3 suç | `ShiftEraseMax`, `ShiftEraseBlame` | |
| Görüş | 35° yarı açı, 12 m | `RoomSightHalfAngle`, `RoomSightRange` | Büyük odada "görüldüm" adil mi? |
| Monitör | ≤ 4 m, kamera ±42° / ±32°, 15 m | `RoomMonitorRange`, `SharedRoom.CamHalfH/V` | Monitör başında beklemek değer mi? |
| Kilit | iki kişi 1 sn, tek kişi 3 sn | `HostRooms.Vault` | Kasayı açmak eğlenceli mi, engel mi? |
| Kamera çevirme | 2 sn | `HostRooms.Vault` | Çok ucuz mu (her açgözlü çeviriyor mu)? |
| Ses tepkisi | Dürüst %80 / Karışık %60 / Açgözlü %40, 1,2 sn | `RoomAgent.Hear` | Zil gerçekten dikkat dağıtıyor mu? |
| Taşıma hızı | deste elindeyken × 0,82 | `RoomsPresenter.WalkShared` | Taşımak "ağır" mı, sıkıcı mı? |
| Top hakkı | sepetten 1,5 sn'de bir, 6 top döner | `HostRooms.TakeBall` | |
| İsim etiketi | baş kemiğinin 0,8 m üstü; 3 m'den yakında küçülür, 1 m'de söner | `SharedRoom.TagOverHead`, `Near` | Kalabalıkta okunuyor mu? |
| Deste sayısı | ikili oda 6 / 8 / 10, üçlü × 1,5 | `CountBillsSmall / Normal / Big` | Büyük haftada 10 deste 90 sn'ye sığıyor mu? (botlar 60 sn'de 10'un 7–8'ini sayabildi) |
| Silme kuralı (bot) | isimler ≤ gereken iken son 12 sn | `LineBot` | Açgözlü botlar dürüstlerin adını silince pano çoğu kez boş kalıyor: insanlar da böyle mi oynuyor? |

## 12. Bilinen eksikler

- Odalar çalışma anında kitten kuruluyor (`SharedRoom.Build.cs`); pişmiş ışık yok, birkaç nokta ışık ve ortam ışığı var.
- Kit FBX'lerinin kökünde Blender eksen dönüşümü duruyor; oda kurulurken alt parçalar ve mesh kopyaları çalışma anında
  döndürülüyor (`KitFix` / `Rebase`, bu yüzden kit mesh'leri "Read/Write" açık içe alınıyor). Doğrusu kiti eksenleri
  pişirilmiş olarak dışa aktarmak (`build_shared_kit.py`, `bake_space_transform`).
- Cebe koyma hareketi eldeki animasyon (kurcalama) + kodla taşınan bir banknot; gerçek bir el-cep animasyonu yok.
  Birinci şahısta kendi ellerini görmüyorsun (yalnızca taşıdığın şey kameranın önünde).
- Yürüme istemci yetkili; host oda sınırını ve hız sınırını denetliyor. Gövdeler birbirini itmiyor (sandalyeleri itiyor).
- Görme = kameranın yönü: göz ucuyla görme, ayak sesiyle fark etme yok. Sesler odada 3B çalıyor ama duvar arkası
  boğulmuyor.
- Görülen hırsız / silen bunu görev açılışında (dosya listesinde) öğrenir; görev sırasında öğrenmez.
- Pano 2 × 4 = 8 hücre (oyuncu sınırı 6, yetiyor). Dolu bir panoda silinen hücre leke sönene kadar boş sayılmaz.
- LineSim Kasa Sayımı v2'yi ve panoyu oynamıyor (varsayılan görevler değişmedi); sayılar yalnızca botlu koşulardan.
- `DurationScale 0.3` koşularında taban süreler (Kasa 60 sn, Pano 50 sn) devrede; gerçek sürede (90 / 75 sn) botlar
  oyuncaklara ve izlemeye daha çok vakit bulur.
- Aynı odada telefonla da konuşulabiliyor (oda arkadaşını aramak engellenmedi).
- Kural kimliği değişmedi (`v5.3-kayit`); analizde ortak odalı maçlar `SharedRooms` alanıyla ayrılmalı.

## 13. Sonraki görevler (aynı tarifle)

- **İnsan testi** (en önemlisi): 4–6 kişi, bir maç ortak odalar açık, bir maç kapalı. Bakılacaklar §11'de.
- **Müşteri Teklifi (ikili):** iki kişi aynı masada bir teklif dosyasını sayfa sayfa hazırlar; iyi teklif ikisine prim.
  Ayartma: sayfaları kendi adına imzalamak ya da rakip firmaya fotoğrafını çekmek. Kanıt: kim kimin kalemini gördü.
- **Doğum Günü Zarfı (grup):** bütün ekip müdürün hediyesi için zarfa para koyar; zarf dolarsa herkes prim alır.
  Ayartma: koyuyormuş gibi yapıp koymamak ya da zarftan almak. Kanıt: sıradakinin gördüğü.
- **Kaos olayları** (görev sırasında, odalara gelen): **Elektrik Kesildi** (ışıklar birkaç saniye söner, görme kuralı
  çalışmaz), **Müdür Geçiyor** (o an cebe atan müdüre görünür), **Sıcak Dosya** (görev bitince kimin elindeyse +1 suç).
- Kitin eksenlerini Blender'da pişirip `Rebase`'i kaldırmak; gerçek bir "cebe koyma" animasyonu.
