# v6 taslağı: Ortak odalar, "Müşteri Teklifi", "Kasa Sayımı" ve "Nöbet Panosu" (deney dalı `experiment/shared-rooms`)

> **Durum: DENEY (v3).** Kurallar `V5_DESIGN.md` (v5.3, `v5.3-kayit`) üzerine kurulu; bu belge **ortak odaları** ve üç
> görevi anlatır: 1. görevde **Müşteri Teklifi** (Müşteri Odası, §14), 2. görevde **Kasa Sayımı** (Kasa Odası), 3. görevde
> **Nöbet Panosu** (Ortak Salon), onun içinde **Elektrik Kesildi** olayı (karanlık ve makas, §15). Her şey lobi anahtarı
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
| **R (basılı)** | gizli hamle: taşıdığın desteden cebine bir banknot (1,5 sn), panodan başkasının adını sil (2 sn), Müşteri Teklifi'nde komisyonu kabul et (1,5 sn) |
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
   ağır ağır açılır, konfeti). v2b: kapının menteşesi sağda, kapı sağ duvara doğru 90° açılır; sağ kilit kapının dönüş
   alanının dışına taşındı, sol kilitteki kişinin önü boş kalır. Üçlü odada
   herhangi ikisi (üçüncü bot kasanın önünde bekler, bir kilit 6 sn boş kalırsa onu tutar). Odada tek kişi kaldıysa tek
   kilit 3 sn'de açar.
2. **Desteleri taşı:** rafta bir desteye bak, **E**: deste elinde (%10 yavaş yürürsün; v2: %18). Fırlatılabilir, bırakılabilir.
3. **Makineye koy:** makineye bak, **E**: deste huniye; makine her desteyi **2 sn**'de sayar, **en çok 3** deste kuyrukta.
   Ekranda "k/N"; her deste "ding".
4. **Mühür:** makine odanın **bütün** destelerini sayınca kasa mühürlenir (fanfar, konfeti, "N/N OK"): odadaki herkes
   **+2 prim** (`CountBonus`). Sayılmamış deste kalırsa o odada kimse bonus almaz. Bütün odalar mühürlenince görev 3 sn
   sonra biter.

Deste sayısı haftanın gündeminden: ikili oda **5 / 7 / 9** (küçük / orta / büyük; v2: 6 / 8 / 10), üçlü oda 1,5 katı
(7 / 10 / 13).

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
mı, kasa açık mı, oda arkadaşı deste taşıyor mu / kasanın girintisinde mi); bedeni Unity'deki `RoomAgent` yürütür (0,25 m'lik
ızgarada A* yol, birbirinden 0,55 m uzak durma, takılınca kımıldama; 1,75 m/sn, deste elindeyken 1,58 m/sn, insanlar 2 m/sn).
"İzleniyor" yalnızca doğrudan bakış (v2b; monitör kameranın işi: kamera kadrajındaki hırsızı monitörün başındaki görür).

- **Kasa:** en düşük koltuk sol kilide, sonraki sağa gider ("Öbür kilidi biri tutsun!"); üçlü odada üçüncüsü kasanın önünde
  bekler, 6 sn sonra sahibi durağından uzak olan (ve başkasının çevirmediği) kilidi alır, 8 sn tutar, sonra yeniden bakar
  (v3; v2'de kendi elini "tutuluyor" sayıp iki kilit arasında gidip geliyordu, §14.7). Kasa açılınca en yakın desteyi
  alır, makineye götürür (kuyrukta yan yana). **Dürüst** asla cebe koymaz, duvara çevrilmiş kamerayı geri çevirir
  ("Kamerayı kim çevirdi bunu?"). v2b: boş durup sürekli etrafa bakmaz; yalnızca oda arkadaşı makineden uzakta deste
  taşırken dönüp bakar (1,4–2,4 sn, sonra 5–9 sn ara) ve oda arkadaşı kasanın girintisindeyken (ya da deste taşırken %40,
  arkadaşın bir sonraki kasa yolundan önce %45) monitöre gider (v3: 6–10 sn, sonra 6–12 sn ara); ikisini de yalnızca odanın işi buna vakit bırakıyorsa yapar (havuzdaki
  desteler × 11 sn / kişi + 8 sn'den çok süre varsa: `LineBot.CountSpare`). **Açgözlü** (en çok 3) ve **Karışık** (yazı
  tura, 1–2) cebe koymak isterken önce kamerayı çevirebilir (Açgözlü %60, Karışık %30) ya da zili çalabilir (%45); taşırken
  biri görüyorsa (Açgözlü ve "dikkatli" Karışık: kamera da görüyorsa) 4 sn'ye kadar sessiz bir köşeye gider (v2: 7 sn);
  kimse görmüyorken durur ve R'yi tutar. v2b: Karışık botların bir kısmı (haftalık yazı tura; v3: %70, v2b'de %50)
  kameraya aldırmaz: kadrajda da cebe koyar, monitörün başındaki Dürüst onu görür.
- **Salon (v2b):** gönüllü olan bot panoya yürür ve adını yazar (silinirse yeniden yazar). Pano kilide 18 sn kala (oyunun
  en çok %40'ı) hâlâ eksikse **kurtarma imzası** gelir: Dürüst ("Ben yazmam" demediyse) her zaman, Açgözlü %60, Karışık
  %75 (haftalık yazı tura) panoya yürüyüp adını yazar (eksik nöbet herkese pahalı: tutmayana 0 prim + 2 suç, tutana −1
  suç). Panoda adı olan Dürüst, son 15 sn panonun yakınında durup arada bir panoya bakar (silineni görür, adı silinirse
  yeniden yazar). **Silme** artık seyrek ve hesaplı: yalnızca kendi adı panoda olan, panoda tam gereken kadar isim varken
  (bir isim eksilince nöbet eksik kalır, kendi adı kalır), son 10 sn'de (kilitten 1 sn öncesine kadar), kimse bakmıyorken
  ve haftalık yazı turası tutarsa (Açgözlü %50, Karışık %25) bir rakibin adını siler. Dürüst asla silmez.
- **Oyuncaklar:** işi yokken (ya da kasa mühürlüyken) potaya atar (balistik atış), su içer, sandalye döndürür, zile basar,
  kahve yapar ("Önce kahve."), otomattan alır, langırt çevirir. Sesleri duyunca dönüp bakar.
- **Oda cümleleri** (16 tane, Müşteri Odası'yla 22; TR + EN, `v5.room.say.*`): "Sayıyorum, sayıyorum…", "Üçlük geliyor!", "Hafta sonu kim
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

### v2b: v2 doğrulamasından sonra düzeltilenler (Brief 2, Aşama 0)

v2'yi oynanmış sayıp kendimiz ayarladık. Bulgular ve çözümler:

- **Tavanlar patlıyordu** (ekranın üst üçte biri beyaz): tavan malzemesi koyulaştırıldı (0,72 / 0,70 / 0,66), 1,2 m'lik
  asma tavan ızgarası (ince açık gri raylar, dokusuz), her lambanın yerinde bir armatür (gövde + parlak panel; parlaklık
  1,15) ve aşağı bakan geniş spot ışıklar (150°, gölgesiz). Zemin ve tavan tek parça (karo dikişleri koyu çizgi
  bırakıyordu).
- **Kasa kapısı sol kilidin önüne açılıyordu:** menteşe sağa alındı, kapı sağa 90° açılıyor; sağ kilit ve botların sağ
  kilit noktası kapının dönüş alanının dışına (`build_shared_kit.py`, `SharedRoom.Build.BuildVault`).
- **Kasa odaları zor mühürleniyordu** (r2: 0/2, 0/2, 1/3): deste sayısı 6 / 8 / 10 → **5 / 7 / 9** (üçlü 7 / 10 / 13),
  taşıma yavaşlığı × 0,82 → **× 0,9**; Dürüst bot artık boş durup bakmıyor (yalnızca arkadaşı makineden uzakta deste
  taşırken, iş vakit bırakıyorsa); hırsız sessiz köşede en çok 4 sn bekliyor (7 sn idi). Sayma makinesi (2 sn, kuyruk 3),
  kasa açılışı ve 60 sn taban aynı kaldı: hırsızsız bir oda bot hızında 60 sn'de rahat mühürlüyor (5–9 deste × ~10 sn
  gidiş-dönüş / 2 kişi + kilit ~8 sn), gerçek sürede (90 sn) daha da rahat; cebe koymak ise hâlâ zaman yiyor (köşe,
  tutuş, izleyen arkadaş).
- **Pano çok sık eksik kalıyordu** (r2_p5: kilitte 1 isim, 3 lazım): silme seyrek ve hesaplı (§8: yalnızca panoda adı
  olan, isimler tam gereken kadarken, son 10 sn, haftalık yazı tura), eksik pano son 18 sn'de kurtarma imzası alıyor,
  Dürüst imzacı son 15 sn panoya göz kulak oluyor ve silinen adını yeniden yazıyor.
  *Brief'ten sapma:* "Açgözlü nöbeti eksik bırakmak için siler" kuralı yalnızca **adı panoda olan** silen için anlamlı:
  adı panoda olmayan (tutmayan) biri silip nöbeti eksik bırakırsa kendi primini kaybedip +2 suç alır (eksik nöbette
  tutmayana 0 prim + 2 suç). Bu yüzden botlar yalnızca kendi adları panodayken siler.
- **Monitörden tanıklık hiç olmuyordu:** "izleniyor" monitörü de sayıyordu ve hırsızlar kamerada hiç cebe koymuyordu.
  Artık "izleniyor" yalnızca doğrudan bakış; Karışık hırsızların yarısı kameraya aldırmıyor; Dürüst arkadaşı kasanın
  girintisindeyken (ya da deste taşırken %40) monitöre gidiyor (5–8 sn).

Önce / sonra (aynı tohumlar, `-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`; `verify_logs.py`
üçünde de PASS):

| Koşu | r2 (v2) | r2b (v2b) |
|---|---|---|
| p4 kasa | 0/2 oda mühür (16 destenin 13'ü sayıldı) | **2/2** (14/14); 5 cep, 1 doğrudan tanık |
| p4 pano | 2 lazım, 2 silme, kilitte 1 isim: eksik | 2 lazım, 3 isim, silme yok: tuttu |
| p5 kasa | 0/2 (25'in 16'sı) | **1/2** (22'nin 21'i; üçlü odada Açgözlü + Karışık 4 kez cebe koydu, Dürüst onları izledi; 13. deste yetişmedi); 7 cep, 4 doğrudan tanık |
| p5 pano | 3 lazım, 2 silme, kilitte 1 isim: eksik | 3 lazım, 4 yazma, 1 silme (görüldü, dosya açıldı), kilitte 3 isim: tuttu |
| p6 kasa | 1/3 (24/24 makinede) | **2/3** (21/21 makinede; üçüncü odada Açgözlü 3 kez cebe koydu, üçü de görüldü, son deste süre bitmeden 1 sn önce makineye girdi); 9 cep, 4 doğrudan görme |
| p6 pano | 3 lazım, 4 isim: tuttu | 3 lazım, 3 isim: tuttu |
| Monitör tanığı | 0 | 0 |

`r2b_p4` 4/4, `r2b_p5` 5/5, `r2b_p6` 6/6 süreç aynı sonuç hash'i (13915102823241561356, 2317809504600791255,
520450280837767431). Mühürlenemeyen iki oda da cebe koyan + izleyen odalardı (cebin bedeli zaman: istenen bu). r2b'den
sonra iki ayar daha: Dürüstün "vakit var mı" hesabı deste başına 8 → 11 sn (+6 sn pay; izlemeyi daha erken bırakır) ve
monitöre gidiş taşırken de olabilir, daha uzun sürer (monitör tanığı r2b'de yine çıkmadı; r3 koşularına bakın).
Ekran görüntüleri: `Builds/mock/r2b_1920` (tavan, zemin, kasa kapısı).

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
| Taşıma hızı | deste elindeyken × 0,9 (v2: × 0,82) | `RoomAgent.CarrySlow` | Taşımak "ağır" mı, sıkıcı mı? |
| Top hakkı | sepetten 1,5 sn'de bir, 6 top döner | `HostRooms.TakeBall` | |
| İsim etiketi | baş kemiğinin 0,8 m üstü; 3 m'den yakında küçülür, 1 m'de söner | `SharedRoom.TagOverHead`, `Near` | Kalabalıkta okunuyor mu? |
| Deste sayısı | ikili oda 5 / 7 / 9, üçlü × 1,5 (v2: 6 / 8 / 10) | `CountBillsSmall / Normal / Big` | Büyük haftada 9 deste 90 sn'ye rahat sığıyor mu, cebe koyan oda yetişemiyor mu? (r2b: hırsızsız odalar 60 sn'de mühürledi) |
| Silme kuralı (bot) | panoda adı olan, isimler = gereken iken, son 10 sn, Açgözlü %50 / Karışık %25 | `LineBot.Eraser`, `BoardEraseSeconds` | İnsanlar silmeyi ne sıklıkla deniyor? Kurtarma imzası (son 18 sn) gerçekçi mi? |
| Dürüst izleme | taşıyan arkadaşa bakış; girintide / taşırken monitör 6–10 sn (v3) | `LineBot.CountStep`, `CountBundleSeconds` 11 | Monitörden tanıklık oyunda olabiliyor mu, insanlar monitöre gidiyor mu? |
| Teklif süresi | 90 sn (≥ 60) | `Durations.RoomOffer`, `RoomOfferMinPlay` | Giriş + not + sözleşme + zil 90 sn'ye rahat sığıyor mu? |
| Bütçe aralığı | 2–4 / 2–5 / 3–6 | `OfferBudget*Min/Max` | Anlaşma primi Kasa ve Pano ile dengede mi? |
| Komisyon | fark 2, +4 prim, dosya +4 suç | `OfferGap`, `OfferCommission`, `OfferFileBlame` | Analist kabul ediyor mu? Ediyorsa yakalanıyor mu (§14.3: yalan %25–53 tutuyor) |
| Sabır | 5 sn ilk rahat, sonra yalnız kalınan her 6 sn −1 | `OfferPatienceGrace`, `OfferPatienceSeconds` | Satışçının müşteriden ayrılıp dosyaya bakması gerçek bir bedel mi, cezası çok mu ağır? Bot Satışçı dosyayı 4,6 sn'de okuyup dönüyor (botlu koşularda hiç sabır düşmedi); insanlar da bu hızdaysa 6 → 4 sn denenmeli |
| Kahve | +1 bütçe, bir kez | `OfferCoffee` | Kahve götürmek değiyor mu? |
| Tutuşlar | giriş 2 sn, kabul 1,5 sn, not 1 sn, zil 0,6 sn | `OfferLoginHold`, `OfferAcceptHold`, `RoomHud.Offer` | Kabul edilirken omuzdan bakan yakalayabiliyor mu? |
| Okuma mesafesi | ekrana ≤ 4 m, dönük | `OfferScreenRange`, `SharedRoom.ReadsScreen` | Omuz noktası doğal mı, yoksa Analist "beni izliyor" diye hemen anlıyor mu? |
| Bot kontrolü | kuşkulu iddiada Dürüst %40 / Açgözlü %70 / Karışık %55 | `LineBot.Verify*` | İnsan Satışçılar ne sıklıkla kontrol ediyor? |
| Karanlık | 20 sn (≥ 8), oyunun %30–60'ında, kilitten ≥ 10 sn önce biter; olasılık 1 | `BlackoutSeconds`, `BlackoutMinSeconds`, `BlackoutStartMin/Max`, `BlackoutLockMargin`, `BlackoutChance` | 20 sn makası bulup iki kişiye yaklaşmaya yetiyor mu, yoksa sıkıcı mı? Her maçta olunca sürprizi kalıyor mu (0,5–0,7 denenebilir)? |
| Makas | kesme −2 / +2, en çok 2 kişi, R 0,8 sn, menzil 1,5 m | `SnipAmount`, `SnipMax`, `SnipHold`, `SnipRange` | Kurbanlar fark ediyor mu, tutan yakalanıyor mu? LineSim'de Açgözlü'nün payı değişmedi (§15.5); insanlar daha çok kesiyorsa `SnipAmount` 1 |
| Kuşku menzili | 2,5 m (kesme anında kurbanın yanı, ışıklar gelince kurbanın yanı) | `BlackoutSightRange` | Botlu koşularda kuşkuların hepsi kurbanlardan geldi; ÇAT'ı duyan üçüncü kişi neredeyse hiç kimseyi bulamıyor |
| Bot makas isteği | Açgözlü %90 / Karışık %45 / Dürüst %12 | `LineBot.Blackout` (`MakasChance`) | Makasın dibinde duran bot hemen alıyor (koşuların ikisinde Karışık); insanlar makasa koşuyor mu? |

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
- LineSim'in normal modu ortak odaları oynamıyor (v5 kimliği korunuyor); `--rooms` modu üç oda görevini soyut
  gövdelerle oynuyor (§14.3). Fizik, görüş ve yürüyüş orada olasılık ve yürüme süresi; gerçek sayılar botlu koşulardan.
- `DurationScale 0.3` koşularında taban süreler (Kasa 60 sn, Pano 50 sn) devrede; gerçek sürede (90 / 75 sn) botlar
  oyuncaklara ve izlemeye daha çok vakit bulur.
- Aynı odada telefonla da konuşulabiliyor (oda arkadaşını aramak engellenmedi).
- Kural kimliği değişmedi (`v5.3-kayit`); analizde ortak odalı maçlar `SharedRooms` alanıyla ayrılmalı.
- Elektrik Kesildi: isimler sunumda gizleniyor, ağ paketleri koltuk numarasını taşımaya devam ediyor (§15.9); karanlıkta
  otomatın camındaki ince şerit ve mikrodalganın ekranı yanık kalıyor; makas elde görünmüyor (tutanın kamerasında da).

## 13. Sonraki görevler (aynı tarifle)

- **İnsan testi** (en önemlisi): 4–6 kişi, bir maç ortak odalar açık, bir maç kapalı. Bakılacaklar §11'de.
- **Doğum Günü Zarfı (grup):** bütün ekip müdürün hediyesi için zarfa para koyar; zarf dolarsa herkes prim alır.
  Ayartma: koyuyormuş gibi yapıp koymamak ya da zarftan almak. Kanıt: sıradakinin gördüğü.
- **Kaos olayları** (görev sırasında, odalara gelen): ~~Elektrik Kesildi~~ (yapıldı: §15, Brief 3), **Müdür Geçiyor** (o an cebe atan müdüre görünür), **Sıcak Dosya** (görev bitince kimin elindeyse +1 suç).
- Kitin eksenlerini Blender'da pişirip `Rebase`'i kaldırmak; gerçek bir "cebe koyma" animasyonu.

## 14. Müşteri Teklifi (1. görev, Brief 2)

`SharedRooms` açıkken 1. görev artık Müşteri Bonusu (paylaş / al) değil, **Müşteri Teklifi**: ikili (tek sayıda oyuncuda
bir üçlü) aynı "Müşteri Odası"nda bir müşteriye fiyat verir. Hiçbir seçim ekranı yok; her şey odada elle yapılıyor.
Motorun kesin kuralları: `V5_ENGINE_SPEC.md` §24.4.

### 14.1 Kurallar

- **Roller** (oda başına rastgele, giriş kartında söylenir): **Analist** (üçlüde iki Analist) ve **Satışçı**.
- **Analist** terminalde E'yi 2 sn basılı tutup "Müşteri Dosyası"na girer: müşterinin kişi başı gerçek bütçesi `b` (canlı:
  sabır ve kahveyle değişir) ve teklif edildiyse gizli komisyon: "Fiyat {T} veya altında olursa sana gizlice +{K} prim."
  Dosya yalnızca Analist terminalin başında ekrana bakarken açıktır (uzaklaşınca ya da E ile kapanır; E ile yeniden açılır).
- **Satışçı** fiyatı `P` (kişi başı prim, 1–9) müşterinin masasındaki split-flap fiyat panosundan ayarlar (E ile + / −)
  ve anlaşma zilini çalar (bir kez; masada sözleşme yoksa zil çalmaz).
- **Sabır:** yanında (baş hizasından ≤ 3 m) Satışçı yokken müşterinin bütçesi her 6 sn'de 1 düşer (birikir, 1'in altına
  inmez; görevin ilk 5 sn'si mühlet). **Kahve:** kahve makinesinden alınıp masaya konan kahve bütçeyi bir kez +1 yapar.
- **Sözleşme:** Analist açık dosyadan yazdırır (E), yazıcıdan alıp masaya koyar (E). Zil sözleşme masadayken çalışır; bu
  Analist'i masaya getirir. Masadan geri alınan sözleşme sayılmaz.
- **Not panosu:** Analist panoya "Bütçe: N" yazar (E dokun: rakam, E basılı: yaz). Odanın gördüğü, botların okuduğu
  yapılandırılmış iddia budur; insanlar oda sesiyle de konuşabilir. Bütün iddialar (kim, ne zaman, o anki sabır ve kahve)
  kaydedilir; sonuçlarda her iddianın yanında o anki gerçek bütçe durur (yalanı `verify_logs` buradan sayar).
- **Omuz üstünden okuma:** ekranı ≤ 4 m'den, önünden, görüş konisinde ve arada eşya olmadan gören herkes açık dosyayı
  (bütçe ve komisyon satırı) görür. Host bunu motora bildirir (`ReportRoom(SawFile)`); okuma yalnızca okuyanın görünümüne
  girer (son okuma).
- **Komisyonu kabul:** açık dosyada R 1,5 sn basılı. O an ekranı okuyan özel bildirim alır: "Gördün: {0} müşterinin
  komisyonunu kabul etti." Ayrı dosya doğmaz (aşağıdaki otomatik dosya yeter).
- **Zil:** `P ≤ o anki bütçe` → anlaşma: odadaki herkes `P` prim. `P > bütçe` → müşteri kalkıp gider: herkese 0. Zil hiç
  çalmazsa anlaşma yok (0). Bütün odalar çalınca oyun 5 sn sonra biter.
- **Komisyon** ödenir: kabul edildi VE anlaşma oldu VE `P ≤ T` → o Analist'e gizlice +K. Ödendiyse odanın her Satışçısı
  sonuçta o Analist hakkında otomatik bir dosya ("müşterinin kayıtları") tutar: açılırsa Analist'e +F suç (herkese açık),
  Müşteri Bonusu'ndaki ihanet dosyası gibi.
- **Açılış:** odadaki herkes müşterinin gerçek bütçesini, zil anındaki bütçesini ve fiyatı görür; panodaki not kalır.
  Komisyon gösterilmez (yalnızca alan Analist ve dosya bilir). Toplantı 1. görev için bugünkü gibi (dosyalar açılabilir).

### 14.2 Sayılar (`line_config.json`, ConfigVersion 12)

| Sayı | Değer | Anahtar |
|---|---|---|
| Kişi başı bütçe (düz dağılım) | küçük hafta 2–4, normal 2–5, büyük 3–6 | `OfferBudgetSmallMin/Max`, `Normal…`, `Big…` (gündem permütasyonunda Bonus'un yeri) |
| Komisyon eşiği | `T = b − 2`; yalnızca `b − 2 ≥ aralığın alt sınırı` ise teklif edilir | `OfferGap` |
| Komisyon / dosya | +4 prim / +4 suç | `OfferCommission`, `OfferFileBlame` |
| Sabır | 6 sn'de −1 (ilk 5 sn mühlet), Satışçı ≤ 3 m | `OfferPatienceSeconds`, `OfferPatienceGrace`, `OfferNearRange` |
| Kahve | +1, oda başına bir kez | `OfferCoffee` |
| Tutuşlar | giriş 2 sn, kabul 1,5 sn | `OfferLoginHold`, `OfferAcceptHold` |
| Ekran okuma | ≤ 4 m | `OfferScreenRange` |
| Süre | 90 sn (≥ 60) | `Durations.RoomOffer`, `RoomOfferMinPlay` |

Kararlar (Brief'te açık bırakılanlar):
- Komisyonun RNG'si ayrı (`offer` tuzu): bütçe ve komisyon, maçın diğer zarlarını kaydırmıyor (v5 kimliği).
- Üçlüde iki Analist'in ikisi de kendi dosyasına girer, ikisine de ayrı komisyon teklif edilir (aynı `T`); bot Satışçı
  iki iddiadan **en yüksek ima edilen bütçeyi** seçer (dürüst ortak yalancıyı ele verir).
- "Seçim" yalnızca kayıt için: Kabul eden `Take`, diğerleri `Share`; görev açılışında yalnızca kendi satırın görünür
  (Kasa Sayımı gibi), kimin komisyon aldığı sızmaz.
- Komisyon dosyası Müşteri Bonusu'nun dosya hattını kullanır (görev = ClientOffer, sahibi Satışçı, hedef Analist).

### 14.3 LineSim `--rooms` ve ayar

`dotnet run -c Release --project Tools/LineSim/LineSim.csproj -- --rooms --matches 1000` (ya da `--sweep pSee=…`):
`SharedRooms` açık, üç oda görevi motorun fiilleri ve host çağrılarıyla, soyut gövdelerle oynanır (`Tools/LineSim/Rooms.cs`,
her olay modeli bir `IRoomModel`: `Step` / `Acted` / `Due`; yeni bir olay = yeni bir model sınıfı + `Models()` listesine bir
satır). Teklif: yürüme süreleri (kapı / müşteri / terminal / not / yazıcı / kahve), Satışçı terminaldeyken açık dosyayı okur
(girişte ve sözleşme için yeniden açılışta), uzaktayken sabır düşer. Kasa: her cep her oda arkadaşınca `pSee` ile görülür.
Pano: silme `pSee` ile görülür, silinen `pNotice` ile fark edip yeniden yazar. Sonuç: `Tools/LineSim/rooms-sim.txt`
(pSee 0,2 / 0,35 / 0,5 × 4–6 kişi × 4 karışım, hücre başı 1000 maç, 36 000 maç).

Hedefler ve sonuç (pSee 0,35; kazanma payı %, adil pay 4 kişide 25, 5'te 20, 6'da 16,7; Aşama 3'te Kasa botlarının
monitör ayarından sonra yeniden koşuldu: Teklif sütunları birebir aynı, Kasa ±0,1 cep, odaların %99,9–100'ü mühürleniyor,
5–6 kişi lobide paylar ±0,6 kaydı; üçlü odada zilin ikinci iddiayı beklemesi (§14.7) sonucu hiç değiştirmedi, LineSim'de
iki iddia da sözleşmeden önce geliyor):

| Hücre | Dürüst | Açgözlü (kovulma) | Karışık | Yalan tuttu | Doğrulama | Kurban kaybı |
|---|---|---|---|---|---|---|
| 4 kişi lobi | 5,5 | 28,9 (%69,8) | **60,1** | %53 | %52 kontrol, kontrol eden oda 1 bütçe kaybeder | 2,26 |
| 5 kişi lobi | 16,7 | 15,5 (%75,6) | **35,6** | %25 | %54 | 2,2 |
| 6 kişi lobi | 6,2 | 21,7 (%63,0) | **22,1** | %48 | %54 | 2,2 |
| 4 kişi yarı | 14,8 | 35,2 (%45,6) | – | %48 | %55 | 2,21 |
| 6 kişi yarı | 12,4 | 21,0 (%59,3) | – | %44 | %55 | 2,20 |
| tek açgözlü 4 / 5 / 6 | 29,5 / 24,1 / 18,3 | 11,6 / 3,5 / 8,3 (%88 / 96 / 88) | – | | | |

1. **Açgözlü ≤ adil pay + 3 ve en çok kovulan:** en çok kovulan her hücrede Açgözlü. Pay sınırı 5 kişide her yerde, pSee
   0,5'te 6 kişide de tutuyor; 6 kişi yarı / lobi (21,0 / 21,7, sınır 19,7) ve 4 kişi lobi (28,9, sınır 28) pSee 0,35'te
   1–1,5 puan aşıyor, 4 kişi yarı (35) yapısal: 4 kişide tek kovma var, iki Açgözlü'den biri kovulunca öbürü en zengin
   kalıyor (v5'te de %34,3). v5 tabanı (oda yok): 6 kişi lobi 17,6, 6 kişi yarı 18,2.
2. **Dürüst en iyi değil, karışık en iyi:** her lobide Karışık birinci (60 / 36 / 22), Dürüst sonuncu ya da sondan ikinci.
3. **Yalan bazen tutuyor, doğrulama bedava değil:** gerçekçi karışımda yalan 4 ve 6 kişide %48–53 tutuyor; 5 kişide %25
   (üçlü odada dürüst ikinci Analist'in yüksek iddiası yalanı ele veriyor: tasarım gereği). Kuşkulu iddiayı kontrol eden
   Satışçı odası ortalama 1 bütçe puanı kaybediyor (güvenen oda 0), kontrol edilen yalan tutmuyor.
4. **Kurban kaybı ≤ 3:** ihanete uğrayan Satışçı başına 2,2–2,4 prim (b − T = 2, artı arada kaybedilen sabır).
5. **Kasa ve Pano sayıları değişmedi.**

Sayılar başlangıç değerlerinde kaldı (önce → sonra: hepsi aynı). Neden — denenenler (pSee 0,35, hücre başı 1000 maç):
- Dosya +6 suç (`OfferFileBlame` 4 → 6): sonuçlar birebir aynı. Botlar "en zengini kov"la oy veriyor; Açgözlü zaten aday,
  fazla suç oyu değiştirmiyor.
- Fark 1, komisyon 3 (`OfferGap` 2 → 1, `OfferCommission` 4 → 3): yalan %86 tutuyor (hedef %30–60 dışı), reddedildi.
- `CountPocketMax` 3 → 2: 4 kişi lobide Açgözlü %36'ya çıktı (daha az suç → daha az kovulma), reddedildi.
- `CashWhistleBlame` 3 → 4: fark yok.
- Bot defteri (`LineBotLedger`) elde tutulan komisyon dosyasını da +K sayıyor (gizli gelir); sonuç değişmedi çünkü
  dosyalar toplantıdan önce hep açılıyor.
Kalan aşım oylama sezgisinden (en zengin aday) ve 4 kişideki tek kovmadan geliyor; Teklif'in sayılarıyla düzeltmek ancak
başka hedefleri bozarak mümkün. İnsan testinde Açgözlü'nün 6 kişilik masada ne kadar kazandığına bakılmalı (§11).

### 14.4 Müşteri Odası

Kasa Odası ile aynı kabuk (14 × 10 m, kapı güneyde), meşe zemin, kiraz duvar; her grubun kendi odası
(`SharedRooms.ClientKey0` + grubun en küçük koltuğu, odalar `ClientBase`'den yan yana). Kurulum `SharedRoom.Client.cs`.

- **Müşteri:** kuzey ortadaki masada oturan bir fasulye (toplantı odasının patron prefablarından biri, oda anahtarıyla
  seçiliyor). Başının üstünde bir **sabır balonu**: dolum çubuğu (yeşil / sarı / kırmızı) ve bir cümle ("Eee, fiyat ne?",
  "Sabrım tükeniyor… −1", "Kahve için sağ olun!"). Satışçı yanındayken çubuk dolu kalır, yalnızken bir sonraki bütçe
  puanına doğru boşalır; puan düşünce müşteri iç çeker (ses + çöküş tepkisi). Yüz: sakin / sinirli / kızgın / neşeli.
- **Masa:** parçalardan kurulmuş dikdörtgen ceviz bir masa (1,9 × 0,9 m; hazır yuvarlak mutfak masası zil ve kahve yerini
  havada bırakıyordu): sözleşme yeri ve kahve yeri (konan şey orada görünür), pirinç **anlaşma zili**. Zil çalınınca anlaşma varsa
  müşteri sevinir, konfeti patlar; yoksa kalkar, masanın batı ucundan dolaşıp kapıdan çıkıp gider.
- **Fiyat panosu** (masanın doğusunda, ayaklı): mekanik **split-flap** rakam (fiyat değişince döner ve "tak" sesi),
  "+" / "−" pirinç düğmeler, "FİYAT" başlığı.
- **Not tahtası** (kuzey duvar, batı): elle yazılmış "Bütçe: N" ve altında yazanın adı (renginde).
- **Terminal** (batı duvarı, "MÜŞTERİ KAYITLARI" tabelası): ekranda kapalıyken "Dosya kapalı", açıkken açanın dosyası;
  ekranı yalnızca okuma mesafesinde (≤ 4 m, ekrana dönük) okuyabilen görür, okumayan "Dosyayı açan: Sarı • • • • •" görür.
  Arkasında bir omuz noktası (`ShoulderStand`): Satışçı oradan okur.
- **Yazıcı** (güneybatı): sözleşme 3 sn'de tepsiye düşer. **Kahve makinesi** (kuzeydoğu tezgâh): bir fincan, 3 sn demlenir.
- Oyuncaklar: kâğıt top sepeti + pota, ördek, su sebili, döner sandalyeler; Kasa Odası'ndaki gibi.

### 14.5 Arayüz ve kontroller (`RoomHud.Offer.cs`)

- **Giriş kartı** (rol başına): "Müşteri Teklifi · Analistsin / Satışçısın", ne yapacağın, ortak(lar) ve rolleri,
  bütçe aralığı ("Bütçe kişi başı 2–5 prim"), tuşlar. Müdür satırı tost olarak.
- **Panel:** fiyat ve sözleşme ("Fiyat: 4 · Sözleşme: masada"), müşterinin hali ("Müşteri yalnız: sabrı tükeniyor! ·
  sabır: bütçe −1 · kahve: bütçe +1"); Analist için dosyadaki canlı bütçe ve komisyon satırı, Satışçı için not tahtası
  ("bütçe 3 · yazan Sarı") ve okuduğu dosya.
- **Eller:**

| Nerede | Kim | Tuş |
|---|---|---|
| Terminal | Analist | E basılı (2 sn): giriş; dosya açıkken E: sözleşmeyi yazdır (yazdırıldıysa dosyayı kapat); **R basılı (1,5 sn): komisyonu kabul et** (kırmızı halka; ekranı okuyan görür) |
| Not tahtası | Analist | E dokun: sayıyı bir artır (0–9 döner; başlangıçta dosyadaki canlı bütçe); E basılı (1 sn): yaz |
| Fiyat panosu | Satışçı | E: "+" / "−" (fiyat yokken ilk basış aralığın alt ucu) |
| Zil | Satışçı | E basılı (0,6 sn): çal (fiyat yoksa ya da sözleşme masada değilse istem nedenini söyler) |
| Müşteri masası | herkes | elinde sözleşme / kahve varken E: masaya koy |
| Kahve makinesi | herkes | E: demle (müşterinin kahvesi bir kez) |

  Rolün olmayan yerde istem yalnızca bilgi verir ("Fiyat panosunu Satışçı ayarlar", "Dosyayı açan: Sarı · ekranı
  okuyabilirsin"). Ev sahibi aynı kuralları gövdeden denetler (terminale ≤ 1,6 m ve ekrana dönük, not ≤ 3,4 m, pano
  ≤ 3 m, zil ≤ 2,7 m, tutuşlar gövdede görülmüş olmalı).
- **Bildirimler:** "EKRANDA SADECE SEN GÖRDÜN · Gördün: Sarı müşterinin gizli komisyonunu kabul etti." (dosya yok, yalnızca
  bilgi); her düşen bütçe puanında tost; zil çalınınca afiş ("ANLAŞMA!" / kırmızı "MÜŞTERİ GİTTİ").
- **Açıklama kartı:** sonuç ("Anlaşma: kişi başı +4 prim" / "Müşteri imzalamadı" / "Zil çalınmadı"), "Müşterinin bütçesi: 5
  (zil anında 4) · Fiyat: 3", varsa benim komisyonum ("+4 senin cebine; Satışçılar hakkında dosya tutar") ya da ödenmediği,
  gördüğüm kabuller. Bilgisayardaki görev kartı da aynı sonucu gösterir; **seçim çipleri gösterilmez** (kimin komisyon
  aldığı gizli kalır, motor da başkalarının seçimini görünümden saklar).
- **Nasıl oynanır:** `SharedRooms` açıkken 2., 3. ve 4. sayfa ortak oda sürümleri ("2r" Müşteri Teklifi, "3r" Kasa Sayımı v2
  — eski v1 zarf metni güncellendi —, "4r" Nöbet Panosu). Görev ekranındaki yardım düğmesi Müşteri Teklifi'nde 2. sayfayı
  açar (eskiden Kasa Sayımı'nda yanlışlıkla Nöbet sayfası açılıyordu, düzeltildi).
- Görev kartı (bilgisayar) rolü söyler; ortak tostu (telefon) bu görevde çıkmaz, giriş kartı ortağı söylüyor.

### 14.6 Botların gövdesi (`RoomAgent.Client.cs`)

`LineBot` hedefi seçer (§24.4), gövde yürür ve işi yapar: Analist terminale gider, girişi E basılı gösterir, okur,
yalancıysa kimse ekranı okumuyorken R tutuşunu gösterir, not tahtasına gidip sayıyı yazar, gerekirse kahve demleyip
masaya götürür, sonra dosyayı 3,5 sn yeniden açar (`ReopenSeconds`: kontrol etmek isteyen Satışçıya fırsat), yazdırır,
yazıcıda bekler, sözleşmeyi masaya taşır. Satışçı müşterinin yanında durur, iddia kuşkuluysa (ima ettiği bütçe aralığın
tepesinin 1 altından düşük) yazı-tura ile omuz noktasına gidip açık dosyayı okur, fiyat düğmelerini çevirir, sözleşme
masadayken zili çalar. Gövdenin duyusu (`OfferSense`): terminalde mi, dosya açık mı, müşterinin yanında mı, not
tahtasında mı, açık dosyamı biri okuyor mu. Oda cümleleri (TR + EN, sayı yok): "Hoş geldiniz! Hemen ilgileniyoruz.",
"Bütçeyi nota yazdım.", "Sözleşme geliyor!", "Fiyatı panoya koyuyorum.", "Dosyaya ben de bir bakayım…", "Hayırlı olsun!".

İnsan Analist + bot Satışçı: bot not tahtasındaki son sayıyı (sabır ve kahveye göre düzelterek) fiyat yapar, kuşkuluysa
omzundan okur. İnsan Satışçı: not tahtasını okur, telefonla konuşur ya da omzundan bakar.

Üçlü odada bot Satışçı zili iki Analist de not tahtasına yazana kadar çalmaz (son 12 sn'de yine de çalar): dürüst ikinci
Analist'in yüksek iddiası yalancıyı ele verir (v3, §14.7: sözleşme önce gelince zil yalancının sayısıyla çalıyordu).

### 14.7 Doğrulama (Aşama 3)

- **Testler:** CoreTests 454 (`LineOfferTests` dahil), TelemetryTests 51, MusicTests 20, VoiceTests 109; hepsi geçiyor.
  `compile_check.py --rsp`: Core, Game, Editor temiz. `loc_check.py` (1428 anahtar, TR = EN) ve `loc_parity_meeting.py` OK.
- **Anahtar kapalı = eski oyun:** LineSim standart komutu (`--matches 1000`) Command ve Wall satırları dışında
  `Tools/LineSim/v5-sim.txt` ile birebir aynı (Aşama 3'ün bot değişikliklerinden sonra yeniden denendi).
- **LineSim `--rooms`** bu aşamanın bot düzeltmelerinden sonra yeniden koşuldu (`rooms-sim.txt`, §14.3'teki tablo bu
  koşunun sayıları).
- **Botlu koşular** (`-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`; tohumlar, motorun
  zarlarını önceden hesaplayan küçük bir araçla seçildi: komisyon teklif edilen bir Açgözlü / Karışık Analist olsun, 5
  kişide üçlü oda olsun). Son derlemeyle (`Builds/runs/r3_p4`, `r3_p5`, `r3_p6`), `verify_logs.py` üçünde de PASS:

  | Koşu | Tohum | Sonuç hash'i | Müşteri Teklifi | Kasa Sayımı | Nöbet Panosu |
  |---|---|---|---|---|---|
  | `r3_p4` | 3108 | 4/4 aynı (6846792488630275667) | 2 oda, 2 anlaşma, 2 yalan: Açgözlü Analist komisyonu aldı, 4 yazdı (gerçek 6); Dürüst Satışçı kontrol etmedi (yazı tura), fiyat 4: komisyon ödendi, Satışçının dosyası açıldı (+4 suç). Karışık Analist aldı, 3 yazdı (kahveyle gerçek 6); Dürüst Satışçı omzundan okudu, fiyat 6: ödenmedi. 1 kahve | 2/2 mühür (10/10 deste), 3 cep, tanık yok, kamera 2 kez çevrildi | 2 lazım, 3 isim: tuttu |
  | `r3_p5` | 3114 | 5/5 aynı (9368117223269517292) | ikili: Açgözlü Analist aldı, 3 yazdı (gerçek 5), Karışık Satışçı okudu, fiyat 5. **Üçlü:** Açgözlü Analist aldı, 3 yazdı, sözleşmeyi getirdi; Satışçı zili bekletti, Dürüst ikinci Analist kahveyi koyup 6 yazdı, fiyat 6: anlaşma, komisyon ödenmedi. 2 anlaşma, 2 yalan (ödenen 0) | 2/2 mühür (üçlü oda 10/10; açılış 76,8 sn, üçüncü kişi kilitte), 7 cep, 4 doğrudan tanık, 4 dosya (3 açıldı, 1 boşa düştü), kamera 4 | 3 lazım, 3 isim: tuttu |
  | `r3_p6` | 3122 | 6/6 aynı (17368187938828217228) | 3 oda, 3 anlaşma, 3 yalan: ikisini Satışçı dosyayı okuyup yakaladı (fiyat 5), birinde Dürüst Satışçı kontrol etmedi, fiyat 3: Karışık Analist'e +4, dosyası açıldı. 1 kahve | 3/3 mühür (21/21), 9 cep, 3 doğrudan tanık, 3 dosya (hepsi açıldı), kamera 3 | 3 lazım, 3 isim: tuttu |

  Üç koşuda da: süreç hatası 0; bot iddia denetimi uyumsuzluğu 0, Dürüst botların yalanı 0 (telefon / sohbet ve not
  tahtası); not tahtasındaki her iddia host'un kaydettiği gerçekle karşılaştırıldı (yalan = iddia < o anki gerçek bütçe);
  komisyon yalnızca kabul + anlaşma + `P ≤ T` iken ödendi ve her ödenen komisyonun dosyası Satışçıda doğdu; sabır, kahve,
  zil anındaki bütçe ve anlaşma host'un satırlarıyla tutarlı; dosyaların suçu suç kaydıyla aynı. Kasa ve Pano denetimleri
  de geçiyor.

  Ara koşular (düzeltmelerden önceki derlemeler, hepsi saklandı): `r3a_p4` (3104: iki dürüst oda, 2 anlaşma; Kasa'da
  **monitörden 1 görme**: Dürüst 3, kameraya aldırmayan Karışık 2'yi ikinci cebinde monitörde gördü — birincisini doğrudan görmüştü, bu yüzden
  dosya "doğrudan" sayıldı), `r3a_p5` (3105: kahve takıldı, aşağıda 1), `r3a_p6` (3106: 3 anlaşma, PASS), `r3b_p4` (3108:
  bu tohumun ilk koşusu dosya satırı yüzünden FAIL verdi, aşağıda 2; satırı düzeltilmiş derlemeyle PASS), `r3b_p5` (3114: üçlü kasa açılmadı ve üçlü
  Teklif'te zil yalancının sayısıyla çaldı, aşağıda 3 ve 4; `verify_logs` yine PASS, çünkü kurallar bozulmadı, botlar
  kötü oynadı), `r3b_p6` (3122: 3 oda 3 anlaşma, 3 yalan, ikisini Satışçı dosyayı okuyup yakaladı, biri ödendi ve dosyası
  açıldı; 3 kasa mühürlendi; PASS).
- **Bulunan ve düzeltilenler:**
  1. *Kahve masaya konamıyordu* (`r3a_p5`): Analist botun kahve bırakma noktası Satışçının durduğu yerin hemen
     yanındaydı; gövdeler birbirini ittiği için oraya hiç varamadı, 36 sn kahveyle dolaştı, ne iddia yazdı ne zil çalındı.
     Bırakma noktası Satışçının batısına alındı ve bot masaya 1,9 m'den bırakıyor (host 2,4 m'ye kadar kabul ediyor).
  2. *Host'un dosya satırı komisyon suçunu saymıyordu* (`r3b_p4`): `host: files ... suc=X/Y`'de Y (suç kaydındaki dosya
     suçları) `BlameReason.Commission`'ı atlıyordu; `verify_logs` "file suç 7 but the blame log holds 3" diye FAIL verdi.
     Oyun doğruydu (suç eklenmişti), yalnızca günlük satırı eksikti (`HostLineController.LogFiles`).
  3. *Üçlü odada kasa açılmadı* (`r3b_p5`): üçüncü kişi 6 sn bekleyip sol kilidi sahibi gelmeden aldı; kendi elini
     "kilit tutuluyor" sayıp sağ kilide yöneldi, bırakınca yeniden sola döndü; sahibi arkasında kaldı, sağ kilidin sahibi
     de bu gidip gelmeden durağına yerleşemedi: 60 sn kasa kapalı, 10 deste sayılmadı. Artık üçüncü kendi elini saymıyor,
     sahibi kilidinden daha uzak olan kilidi alıp 8 sn tutuyor, sonra yeniden bakıyor; durağından itilen gövde de
     0,9 m içinden kilidi çevirebiliyor (`RoomAgent.ThirdLock`).
  4. *Üçlü Teklif'te zil ikinci iddiayı beklemiyordu* (`r3b_p5`): yalancı Analist sözleşmeyi önce getirdi, bot Satışçı
     onun sayısıyla (3, gerçek 5) zili çaldı; dürüst ikinci Analist (terminal sırasını beklemiş, kahveye gitmişti) daha
     yazmamıştı. Artık bot Satışçı son 12 sn'ye kadar odanın her Analist'inin iddiasını bekliyor (`OfferAllClaimed`).
  5. `verify_logs.py`: zil çalınmayan odada zil anındaki bütçe −1'dir (yanlış FAIL veriyordu); Kasa'da tanık çiftlerinin
     yanında bütün görmeler de sayılıyor (`sightings X direct + Y monitor`: aynı çiftin ikinci görmesi de).
  6. Monitör tanığı (Aşama 0'ın isteği) için Dürüst bot monitörde daha uzun kalıyor (6–10 sn) ve arkadaşı kasaya gitmeden
     önce de %45 gidiyor; Karışık hırsızların %70'i kameraya aldırmıyor (v2b: %50). `r3a_p4`'te monitörden görme oldu;
     son üç koşuda olmadı (hırsızların çoğu Açgözlü, kameraya bakıyor; ya da kamerayı duvara çevirdi).
  7. Fiyat panosu boşken "−" yerine "?" gösteriyor ("eksi" gibi okunuyordu); faz adı "Satış" → **"Pazarlık"** ("Satışçı"
     rolüyle karışıyordu).
- **Bot koşularında görülmeyenler** (birim testleri, LineSim ve ekran görüntüleri kapsıyor): müşterinin sabrının düşmesi
  (bot Satışçı dosyayı 4,6 sn'de okuyup dönüyor, 6 sn'lik adımın altında: botlar için kontrol neredeyse bedava, §11),
  müşterinin kalkıp gitmesi (bot Satışçı bütçeyi geçmiyor), kabule omuzdan tanık olma (yalancı bot kimse bakmazken
  kabul ediyor).
- **Ekran görüntüleri:** `Builds/mock/r3_1920` ve `Builds/mock/r3_1600` (`-uimock "v5.offer*"`, 23'er kare): oda genel
  görünüşü (ikili, üçlü), giriş kartı, terminal açık (Analist), omuzdan okuma (Satışçı), komisyon halkası (R) ve "Gördün"
  bildirimi, not tahtası iddiası, fiyat panosu, kahve, müşteri kalkıp gidiyor (üç kare), anlaşma (zil, konfeti), açılış
  kartı, komisyon dosyası (bilgisayar), İngilizce örnekler. Koşuların `shots/*offer_*` kareleri de var.

## 15. Elektrik Kesildi (Nöbet Panosu sırasında karanlık ve makas, Brief 3)

`SharedRooms` açıkken 3. görevde (Nöbet Panosu, Ortak Salon) salonun ışıkları bir kez söner. Karanlıkta herkes aynı gri
fasulye, isim yok; sesler duyuluyor. Salonda bir **makas** belirir: ilk alan gizlice tutar ve karanlıkta iki kişiye kadar
"ÇAT!" diye prim keser. Kimse kimin kestiğini görmez; ışıklar gelince yerlerden, seslerden ve ÇAT'ın yönünden tahmin
edilir. Bıçak değil makas: kimse oyundan çıkmaz, yalnızca prim el değiştirir. Motorun kesin kuralları:
`V5_ENGINE_SPEC.md` §24.5.

Bu dalda `BlackoutChance` = 1,0 (her maçta olur; deneme için). Plan: ileride bir **olay havuzu** (Elektrik Kesildi, Müdür
Geçiyor, Sıcak Dosya, …) her maçta birini ya da hiçbirini seçecek; şans o zaman havuzdaki ağırlık olur.

### 15.1 Kurallar

- **Ne zaman:** Nöbet Panosu'nun oyun süresinin %30–60'ı arasında, maçın tohumundan ayrı bir zarla seçilen bir anda,
  20 sn. Işıklar pano kilidinden en az 10 sn önce gelir; pencere sığmazsa karanlık kısalır (en az 8 sn, daha kısası hiç
  olmaz). Karanlığın uzunluğu `DurationScale` ile ölçeklenmez: `-DurationScale 0.3` koşularında Pano 50 sn (taban), kilit
  45. sn, karanlık 15.–35. sn (tam 20 sn); gerçek sürede (75 sn) 22,5.–40. sn arasında başlar.
- **Karanlıkta:** kırmızı çıkış tabelaları ve salonun batı duvarındaki yüksek pencerelerden soluk ay ışığı; her fasulye
  aynı gri (renk, aksesuar, isim etiketi yok); HUD'da yalnızca "ELEKTRİK KESİLDİ" ve geri sayım (makas sendeyse "Makas
  sende" ve istemler). Pano kullanılamaz (motor yazma / kaldırma / silmeyi reddeder). Sesler aynen duyulur (mekânsal oda
  sesi). Karanlıkta görme ~2,5 m (`BlackoutSightRange`: ışıklar gelince "kim kurbanın yanındaydı" testinde).
- **Makas:** ışıklar sönünce salonun 8 noktasından birinde (zarla; kahve masası, mutfak masası, yerde 6 nokta) soluk bir
  parıltıyla belirir. Yanında E: ilk alan tutar. Elde görünmez; tutanın HUD'unda "Makas sende" ve kesme istemi. Başkaları
  makasın alındığını yalnızca parıltının söndüğünden anlar.
- **Kesme:** tutan 1,5 m içindeki birine dönüp R'yi 0,8 sn basılı tutar → yüksek, mekânsal bir "ÇAT!" (yakındaki herkes
  duyar) → kurban `SnipAmount` (2) prim kaybeder (0'ın altına inmez), tutan gerçekten kesileni kazanır. Karanlık başına en
  çok `SnipMax` (2) kesme, her biri başka birine. Tutuş halkası yalnızca tutanın ekranında; başkası R tutuşunu görmez.
- **Bildirimler:** kurban: "Karanlıkta biri primini kesti: −2." (kim, asla). Tutan: karanlıkta isimsiz "Kestin: +2."; ışıklar
  gelince "Kestin: Mavi, +2." (renk adı ancak ışıklar gelince).
- **Dosya yok:** karanlıkta kimse bir kesmeye tanık olmaz (olayın amacı bu). Çıkarım ışıklar gelince konumlardan, seslerden
  ve ÇAT'ın yönünden.
- **Işıklar gelince:** renkler döner, makas kaybolur; herkese "Işıklar geldi." ve kaç kesme olduğu. Toplantı ve final
  dosyasında herkese açık satır: "Karanlıkta makas {0} kez kesti." (hiç kesmediyse "Karanlıkta makas hiç kesmedi.").
  Sonuçlarda her şey: tutan, ne zaman aldığı, her kesme (kim, kimi, ne kadar). LineStory: "Makas Eli" ödülü ("Karanlıkta
  2 kez kesti: 4 prim.") ve manşet ("Karanlıktaki makas: Mavi. Kesilenler: Sarı ve Yeşil, toplam 4 prim.").
- Prim her yerde olduğu gibi gizli: yalnızca kurban ve tutan kendi değişikliğini öğrenir.

### 15.2 Sayılar (`line_config.json`, ConfigVersion 13)

| Sayı | Değer | Anahtar |
|---|---|---|
| Olma şansı | 1,0 (bu dalda; plan: olay havuzu) | `BlackoutChance` |
| Süre | 20 sn, sığmazsa en az 8 sn | `BlackoutSeconds`, `BlackoutMinSeconds` |
| Başlangıç penceresi | oyunun %30–60'ı | `BlackoutStartMin`, `BlackoutStartMax` |
| Kilitten önce | ≥ 10 sn | `BlackoutLockMargin` |
| Kesme | −2 / +2 prim, en çok 2, her biri başka birine | `SnipAmount`, `SnipMax` |
| Kesme tutuşu, erim | R 0,8 sn, ≤ 1,5 m | `SnipHold`, `SnipRange` |
| Karanlıkta görme | 2,5 m | `BlackoutSightRange` |

### 15.3 Motor

- Karanlık, Nöbet Panosu'nun oyununda bir olay: pano başlarken (kilit anı belli) çekilir, odaların saatine (`Tick`'in
  bir sonraki anı) girer. Kendi zarı (`seed × 1566083941 + 0x0B1AC7`): maçın geri kalanı aynı zarları çeker; anahtar
  kapalıyken ya da `BlackoutChance` 0 iken hiçbir şey değişmez (v5 ve Brief 2 kimliği).
- Fiil `LineVerb.Blackout` (A = `Grab` / `Snip`, Target = kurban). Host gövdeyi denetler (makasın yanında mı, kurban
  erimde mi, R tutuşu gövdede görüldü mü) ve motor kuralları (karanlık mı, tutan o mu, sınır, aynı kurban, kendisi).
- Olaylar: `BlackoutStarted` / `BlackoutEnded` herkese (bitişte A = kesme sayısı), `MakasTaken` yalnızca tutana,
  `Snipped` kurbana (kim yok: Actor −1) ve tutana (kurban ve miktar). Prim kaydı `PrimReason.Snip`.
- Görünüm `LineBoardView.Blackout` (ışıklar söndükten sonra): pencere, karanlık / bitti, makasın noktası, alındı mı
  (parıltı söndü, herkese), bende mi, kesme sayısı (−1: ışıklar gelene kadar gizli), kurallar, benim kesmelerim, bana
  yapılan kesmeler (kim yok), kuşkularım.
- Ortak "kim yakındaydı" sinyali: host ışıklar gelince `ReportRoom(gözlemci, LineRoomFact.SnipNear, şüpheli)` bildirir
  (kurban: kesme anında yanındakiler; ÇAT'ı duyan öbürleri: ışıklar geldiğinde kurbanın 2,5 m yakınındakiler). Bu
  yalnızca gözlemcinin görünümüne ve botların tahminine girer; dosya ya da suç doğmaz.
- Sonuç `LineWeekResult.Blackout` (pencere, nokta, tutan, alma anı, kesmeler, kuşkular); hash'e tutan ve kesmeler
  karışır (karanlık yoksa hiçbir şey).

### 15.4 Botlar (`LineBot.Blackout.cs`, gövde `RoomAgent.Blackout.cs`)

- Işıklar sönünce bot haftalık bir zarla makasa gider: Açgözlü %90 (ve hızlı: tepki 0,3–0,8 sn, gövde koşar), Karışık
  %45, Dürüst %12. Makasın yanına varınca alır (biri önce aldıysa vazgeçer).
- **Tutan:** Açgözlü `SnipMax` kadar, Karışık bir kez keser, Dürüst hiç kesmez (yalnızca tutar). Hedef: kendi defterine
  (`LineBotLedger`) göre en zengin rakip, ya da hemen erimdeki neredeyse onun kadar zengin biri (1,5 prim içinde); gövde
  ona yürür (`GoalHunt`), erimdeyken R tutuşunu gösterir. Tutan karanlıkta hiç konuşmaz (ses yerini ele verir).
- **Öbürleri:** dolaşır, ara sıra konuşur ("Kim var orada?", "Işıkları kim kapattı?", ÇAT'tan sonra "Bir şey kırıldı mı?",
  kurban "Biri primimi kesti!"), duyduğu ÇAT'tan 2,5 m uzaklaşır. Işıklar gelince bazen "Makas bende değildi." (doğruysa)
  ya da "Oh, ışıklar geldi."; Dürüst tutan bunu asla söylemez (susar, yalan söylemez), Açgözlü / Karışık tutan söyleyebilir.
- **Zayıf sinyal:** bot, kuşkulandığı her kişiye (ışıklar gelince kurbanın yanında bulduğu, kurbansa kesme anında
  yanındakiler) defterinde bir kesmenin yarısı kadar (kurbansa dörtte üçü) gizli gelir yazar; kendi kestiklerini tam bilir.
  Oy tahmini "en zengini kov" olduğu için bu, tutanı biraz daha aday yapar.

### 15.5 LineSim `--rooms` ve ayar

`BlackoutModel` (`Tools/LineSim/Rooms.cs`, `Models()` listesinde bir satır): makasa giden botun tepkisi (Açgözlü 0,3–0,8 sn,
öbürleri 0,8–2 sn) + 2–10 m yürüme (1,6 m/sn); tutan hedefine seçtikten 1,5–5 sn sonra erişir; ÇAT'ı kurban her zaman,
öbürleri 0,6 olasılıkla duyar; kurban kesme anında yanındakilerden kuşkulanır (tutan her zaman, başkası 0,2), ÇAT'ı duyan
öbürleri ışıklar geldiğinde kurbanın yanında bulduklarından (tutan 0,35, başkası 0,15). Model karanlık penceresinde
0,25 sn'de bir motoru yoklar (motorun oda saati LineSim döngüsüne görünmüyor); `BlackoutChance` 0 iken yoklamaz, sonuçlar
Brief 2'ninkiyle aynı kalır.

Sonuç (pSee 0,35, hücre başı 1000 maç, tohumlar 5000..5999; `Tools/LineSim/rooms-sim.txt`); kazanma payı %, önce = Brief 2
(karanlık yok), sonra = Elektrik Kesildi ile:

| Hücre | Açgözlü önce → sonra (kovulma) | Dürüst önce → sonra | Karışık önce → sonra | Makas alındı | Kesme / karanlık | Tutanın kazanma payı (adil) |
|---|---|---|---|---|---|---|
| 4 yarı | 35,2 → 35,3 (%45,7) | 14,8 → 14,8 | – | %95 | 1,70 | 31,4 (25) |
| 4 tek açgözlü | 11,6 → 12,1 (%87,9) | 29,5 → 29,3 | – | %94 | 1,62 | 13,6 (25) |
| 4 karışık | – | – | 25 → 25 | %92 | 0,92 | 47,2 (25) |
| 4 lobi | 28,9 → 27,1 (%72,1) | 5,5 → 7,9 | 60,1 → 57,2 | %96 | 1,58 | 26,4 (25) |
| 5 yarı | 16,7 → 17,5 (%68,6) | 23,2 → 22,5 | – | %97 | 1,77 | 16,8 (20) |
| 5 tek açgözlü | 3,5 → 3,0 (%96,9) | 24,1 → 24,3 | – | %95 | 1,51 | 7,0 (20) |
| 5 karışık | – | – | 20 → 20 | %96 | 0,96 | 30,9 (20) |
| 5 lobi | 15,5 → 16,0 (%77,9) | 16,7 → 17,6 | 35,6 → 32,9 | %100 | 1,81 | 18,2 (20) |
| 6 yarı | 21,0 → 21,0 (%59,2) | 12,4 → 12,4 | – | %98 | 1,81 | 21,5 (16,7) |
| 6 tek açgözlü | 8,3 → 7,6 (%91,4) | 18,3 → 18,5 | – | %94 | 1,46 | 8,7 (16,7) |
| 6 karışık | – | – | 16,7 → 16,7 | %97 | 0,97 | 32,4 (16,7) |
| 6 lobi | 21,7 → 22,4 (%63,7) | 6,2 → 7,1 | 22,1 → 20,5 | %99,5 | 1,75 | 26,8 (16,7) |

1. **Açgözlü Brief 2'nin en çok ~1 puan üstünde:** en büyük artış 5 kişi yarı (+0,8) ve 6 kişi lobi (+0,7); 4 kişi lobide
   −1,8. Hücre başı 1000 maçta bir politikanın payının istatistik oynaması ±1–1,5 puan; artışlar bu gürültünün içinde.
   Öbür görme olasılıklarında (`rooms-sim.txt`'in pSee 0,2 ve 0,5 bölümleri) en büyük artışlar 5 kişi lobi +1,1 / +1,2 ve
   6 kişi lobi +1,0 (pSee 0,2); öbür hücreler −2,0 ile +0,6 arası. Her hücrede en çok kovulan Açgözlü; en iyi politika
   yalnızca bir hücrede değişti (pSee 0,35, 6 kişi lobi: Karışık → Açgözlü, aşağıda 2), Dürüst hiçbir yerde yeni birinci
   olmadı.
2. **En çok kovulan yine Açgözlü** (her hücrede %46–97). **Dürüst en iyi değil** (lobilerde 7,9 / 17,6 / 7,1; 5 kişi
   lobide Karışık 32,9 ile birinci). 6 kişi lobide Açgözlü (22,4) Karışık'ı (20,5) 1,9 puan geçti (Brief 2'de 21,7 / 22,1);
   hedeflerin dışında değil ama insan testinde bakılmalı (§11).
3. **Tutan ortalama kazanıyor, maçı tek başına belirlemiyor:** tutan karanlık başına ~3,4 prim kazanıyor (kurbanlar o
   kadar kaybediyor; Karışık tutan bir kez kestiği için ~1,9). Tutanın kazanma payı politikasının kendi payına yakın
   (4 kişi yarıda Açgözlü tutan 33,3, Açgözlü genel 35,3; tutanların çoğu Açgözlü ve onlar zaten kovuluyor: yarı / tek
   açgözlü / lobi hücrelerinde tutanların %58–79'u kovuluyor). Herkesin aynı oynadığı Karışık masada makas büyük avantaj (4 / 5 / 6 kişide %47 / 31 / 32, adil
   25 / 20 / 16,7): yine de tutanların yarısından çoğu kazanmıyor.
4. **Kuşku:** karanlık başına 1,8–6,1 kuşku, %46–72'si tutana. Kurbanların kovulması gerçekçi karışımda %13–48 (kurban
   çoğunlukla en zengin: botlar en zengini kesiyor ve en zengine oy veriyor).

Denenenler (pSee 0,35, hücre başı 1000 maç; Açgözlü payı, Brief 2'ye göre fark):
- **`SnipAmount` 1, `SnipMax` 2:** 6 kişi lobi 23,5 (+1,8, sınır dışı), 4 kişi tek açgözlü 11,7 (+0,1); Karışık masada
  tutanın payı 36 / 27 / 26'ya iner. Reddedildi (6 kişi lobi).
- **`SnipAmount` 2, `SnipMax` 1:** 4 kişi tek açgözlü 15,1 (+3,5), reddedildi.
- **`SnipAmount` 1, `SnipMax` 1:** 4 kişi tek açgözlü 13,0 (+1,4), 6 kişi tek açgözlü 9,1 (+0,7); reddedildi.
- **Kuşku modeli:** ilk modelde ÇAT'ı duyan herkes kesme anında kurbanın yanındakilerden kuşkulanıyordu; kurban
  kendisinden kuşkulanılan kişi oluyordu (yanında hep kurban var) ve Açgözlü bazı hücrelerde +4,8 puan kazandı. Şimdiki
  model (kurban kesme anındaki yanındakilerden, öbürleri ışıklar gelince kurbanın yanındakilerden; kurban asla şüpheli
  değil) hem host'ta hem LineSim'de aynı.
- **Yoklama:** model önce yalnızca botların uyandığı anlarda adım atıyordu; karanlığın başında adım olmadığı için makas
  %11 alınıyordu. Artık karanlık penceresinde 0,25 sn'de bir yokluyor (%92–100).

Başlangıç değerleri (`SnipAmount` 2, `SnipMax` 2) kaldı: her hücrede hedefler tutan tek bileşim bu.

### 15.6 Salon karanlıkta (`SharedRoom.Dark.cs`, `RoomLighting.SetBlackout`)

- **Işık:** tavan lambaları ve panelleri titreyerek söner (0,7 sn; ışıklar gelirken 0,6 sn), güneş, ofisin lambaları ve
  pencere dolgu ışıkları da söner, ortam ışığı gece mavisine, gök (salonun tavan aralıklarından görünüyordu), yansımalar,
  sis ve pozlama aşağı iner, duvardaki televizyonun ekranı kararır (`RoomLighting.SetBlackout`); geriye üç kırmızı
  **ÇIKIŞ** tabelası (güney, doğu, batı duvar; içten aydınlık, kırmızı nokta ışık) ve batı duvarındaki üç **yüksek
  pencereden** soluk mavi ay ışığı kalır (salonda pencere yoktu: gündüz ışıklı cam, karanlıkta ay). Ses: elektrik kesilme ("power_down") ve geri gelme ("power_up")
  sentez sesleri.
- **Gri fasulyeler:** her arkadaş aynı gri gövde (rengi, dokusu, aksesuarları — bere, gözlük, kulaklık, atkı, kravat… —
  gider, boyu tek boy olur), isim etiketi kapanır; göz ve ağız kalır (konuşan ağız oynar, ses mekânsal). Işıklar
  gelince herkes kendi görünüşüne döner.
- **Pano:** isim satırları karanlıkta gizli (okunmuyor); E istemi "Pano karanlıkta okunmuyor".
- **Makas:** iki çelik ağız, kırmızı saplar; 8 noktadan birinde (kahve masası, mutfak masası, yerde altı nokta) yatar,
  arada bir parlayan küçük bir yıldız ve 1 m'lik sıcak bir ışık; alınınca kaybolur (herkes için).
- **ÇAT:** kurbanın yerinde yüksek, mekânsal metal "çat" (`RoomNoise.Snip`, sentez "snip"); host kimseyi aktör yazmaz.

### 15.7 Arayüz ve kontroller (`RoomHud.Blackout.cs`, `OfficeUi`)

- **Karanlıkta HUD:** üstte yalnızca "ELEKTRİK KESİLDİ" ve ışıklara kalan süre (0:14); makas sendeyse altında "MAKAS SENDE
  · kalan kesme: 2". Saklananlar: görev paneli, giriş kartı, pano bildirimi, şerit (faz, süre, prim, "şimdi"), arama
  hapı, çalan telefon kartı (kim aradığını söylüyordu), tostlar, bot kartı; mikrofon çipi isimsiz ("Mikrofon açık").
  Telefon (Tab) ve bilgisayar (Q) karanlıkta açılmaz, açıksa kapanır. Sürmekte olan bir telefon görüşmesi sürer (ses
  aynı kalır), yalnızca arayüzü gizli.
- **Eller:** makasın yanında (≤ 1,3 m) E: "Makası al". Tutan, önündeki (60° koni) 1,5 m içindeki en yakın arkadaşa R
  basılı: "Kes" (isim yok), kırmızı halka 0,8 sn; host tutuşu gövdede görür (`RoomActs.Snip`, kimseye iletilmez).
- **Bildirimler (koyu kart):** "MAKAS SENDE · Makası aldın. Kimse görmedi." (+ nasıl kesilir); kurbana "KARANLIKTA ·
  Karanlıkta biri primini kesti: −2." ("Kim olduğunu göremedin. Işıklar gelince kimin yakınında olduğuna bak."); tutana
  karanlıkta "ÇAT! · Kestin: +2."; ışıklar gelince herkese afiş "Işıklar geldi. · Karanlıkta makas 2 kez kesti." ve tutana
  "Kestin: Sarı, +2." / "Kestin: Yeşil, +2.".
- **Toplantı / final dosyası:** "KARANLIKTA MAKAS · Karanlıkta makas 2 kez kesti." Sonuç ekranında "Makas Eli" ödülü ve
  manşet.
- **Nasıl oynanır** "4r" sayfasına Elektrik Kesildi maddesi eklendi (sayılar ayardan: `SnipAmount`, `SnipMax`).
- **Botların gövdesi** (`RoomAgent.Blackout.cs`): karanlıkta botlar yavaş yürür (× 0,7; insanın hızı aynı); makasa giden parıltıya yürür
  (Açgözlü tam hız), elindeki oyuncağı bırakır; tutan hedefine 0,65 m'ye kadar yaklaşır, botu R tutuşunu gösterince
  durup ona döner; öbürleri birkaç metrelik adımlarla dolaşır, duyduğu ÇAT'tan 2,5 m uzaklaşır. Duyu
  (`RoomAgent.BlackoutSense`): makasın başında mı, kim erimde (bit maskesi), ÇAT duydu mu.
- **Host** (`HostRooms.Blackout.cs`): alma ≤ 2 m (makasa), kesme ≤ 2 m (kurbana) ve gövdede görülmüş 0,8 sn R; kabul
  edilen kesmede ÇAT ve kayıt (yakındakiler, duyanlar); ışıklar gelince "kim yakındaydı" bildirimleri (§15.3).
- **Kayıtlar:** host sonuçta "host: blackout week=…" (pencere, makas, tutan, kesmeler, kuşkular, prim satırları) ve
  salonun satırları (start / grab / snip / noted / lights); her süreç "blackout: dark …", ışıklardan 1,5 sn sonra
  "blackout: lights … suspects=… voice_tx_frames=… voice_rx_pkts=…" (karanlıkta gönderilen ve alınan ses; host'un "kim
  yakındaydı" bildirimi ışıklardan hemen sonra geldiği için bekliyor) ve toplantıda "blackout: dossier … n=…" (dosyadaki
  sayı). `verify_logs.py` bunları denetler (§15.8).

### 15.8 Doğrulama (Aşama C)

- **Testler:** CoreTests 475 (`LineBlackoutTests` 15 dahil), TelemetryTests 51, MusicTests 20, VoiceTests 109; hepsi
  geçiyor. TelemetryTests'in katalog testi için `docs/analytics/event_catalog.json` ve `docs/ANALYTICS_EVENT_CATALOG.md`
  yeniden üretildi (eylem listesine `blackout`). `compile_check.py --rsp`: Core, Game, Editor temiz. `loc_check.py`
  (1466 anahtar, TR = EN) ve `loc_parity_meeting.py` OK.
- **Anahtar kapalı = eski oyun:** LineSim standart komutu (`--matches 1000`) Command ve Wall satırları dışında
  `Tools/LineSim/v5-sim.txt` ile birebir aynı (Aşama C'nin son hâliyle yeniden denendi). Bu aşamada motor (Core)
  değişmedi; düzeltmeler günlük, sunum ve bot gövdesinde.
- **LineSim `--rooms`:** §15.5 (Aşama A'da üretildi, `rooms-sim.txt`).
- **Derleme:** `Tools/build.ps1` başarılı (oyuncu 190 MB, hata 0); derlemenin oynattığı dosyalar (animator, maske,
  post profili, `build_id.txt`, sahne) her seferinde geri alındı.
- **Botlu koşular** (`-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`, son derleme;
  `Builds/runs/r4_p4`, `r4_p5`, `r4_p6`), `verify_logs.py` üçünde de PASS, süreç hatası 0, her süreç aynı sonuç hash'i:

  | Koşu | Tohum | Sonuç hash'i | Elektrik Kesildi | Öbür görevler |
  |---|---|---|---|---|
  | `r4_p4` | 4104 | 4/4 aynı (5007366069287160743) | karanlık 172,5–192,5 (kilit 202,5); makas 7. noktada, Karışık (koltuk 2) 0,4 sn'de aldı (1,08 m); 1 kesme: 2 > 3, −2 (0,72 m; ÇAT'ı 0, 1, 3 duydu); kurban 3 tutandan kuşkulandı; dosya 4/4 süreçte "1 kez"; karanlıkta 1812 ses çerçevesi gönderildi, 4713 paket alındı | Teklif 2 anlaşma (1 yalan, ödenmedi); Kasa 2/2 mühür, 4 cep, 1 doğrudan + 1 monitör tanık; Pano 2 lazım, 2 isim |
  | `r4_p5` | 4105 | 5/5 aynı (16469414297750294308) | 176,8–196,8 (kilit 206,8); makas 2. noktada, Karışık (koltuk 2) dibinde duruyordu, 0,2 sn'de aldı; 1 kesme: 2 > 4, −2 (1,54 m; duyan 0, 1, 3, 4); kurban tutandan kuşkulandı; "Makas Eli" ödülü ve manşet; 2512 çerçeve / 10024 paket | üçlü Teklif: iki Açgözlü Analist komisyonu aldı, ikisi de ödendi (dosyaları açıldı); Kasa 2/2, 7 cep, 5 tanık; Pano 3/3 |
  | `r4_p6` | 4106 | 6/6 aynı (5340731235648370846) | 187,2–207,2 (kilit 217,2); makas 4. noktada, Açgözlü (koltuk 4) 3,8 sn'de aldı; 2 kesme: 4 > 3 ve 4 > 5, ikisi de −2 (1,79 / 1,64 m); iki kurban da tutandan kuşkulandı; dosya 6/6 süreçte "2 kez"; 2756 çerçeve / 12205 paket | 3 Teklif odası, 3 anlaşma; Kasa 3/3 mühür, 9 cep, 1 tanık; Pano 3/3 |

  Üç koşuda da: makası tek kişi aldı, kesmeler karanlığın içinde ve her biri başka bir kurbanda; primler tuttu (kurban
  −2, tutan +2, toplam 0); salonun satırları (start / grab / snip / noted / lights) sonuçlarla aynı; her süreç karanlığı
  ve ışıkları aynı anda gördü; tutan dışındaki hiçbir süreç kimin aldığını / kestiğini öğrenmedi (MakasTaken olayı
  yalnızca tutana, Snipped tutan dışında yalnızca kurbana ve aktörsüz; `holding` / `mine` yalnızca tutanda); kurbanın gördüğü kesinti
  ve kuşkular host'unkiyle aynı; dosyadaki sayı her süreçte sonuçlardaki kesme sayısı; karanlıkta her süreç ses
  paketi aldı. Dürüst botların yalanı 0, bot iddia denetimi uyumsuzluğu 0. Teklif / Kasa / Pano denetimleri de geçiyor.

  Ara koşular (saklandı): `r4a_p4` (4104, ilk derleme: 1 alma 2 kesme; aşağıda 1 ve 2 yüzünden FAIL), `r4b_p4` / `r4b_p5`
  / `r4b_p6` (4104 / 4105 / 4106, 1 ve 2'nin düzeltildiği, ışık düzeltmesinden önceki derleme: PASS; 1 + 2 + 2 kesme,
  p5'te Açgözlü tutan iki kurbanı da kesti, p6'da bir kurban iki kişiden kuşkulandı).
- **Bulunan ve düzeltilenler:**
  1. *İstemcinin ışık satırı kuşkuları kaçırıyordu* (`r4a_p4`): "kim yakındaydı" host'tan ışıklar geldikten sonraki
     karede geliyor; istemci satırı ışıkların geldiği karede yazıyordu (`suspects=-`). Satır artık 1,5 sn bekliyor
     (§15.9).
  2. *Dosya sayısı denetlenemiyordu* (`r4a_p4`): host sayıyı sonuçların olay listesinde arıyordu, satır orada yok
     (yalnızca toplantının dosyasında). Sayıyı artık her istemci dosyada gördüğü gibi yazıyor (§15.9).
  3. *Karanlık yeterince karanlık değildi* (ekran görüntüleri): güneş (yönlü ışık) salonun tavanını ve duvarlarını gündüz
     gibi aydınlatıyordu, gök tavan aralıklarından parlıyordu, duvardaki televizyon açık kalıyordu. Karanlıkta güneş,
     ofis lambaları, pencere dolguları, yansımalar ve gök de sönüyor; ortam ışığı (trilight) yeniden kuruluyor;
     televizyonun ekranı kararıyor (§15.6). Işıklar gelince hepsi eski değerine dönüyor.
  4. *Karanlıktaki bildirim kartı geri sayım kutusunun altına girmiyordu* ("MAKAS SENDE" satırıyla üst üste): koyu kart
     artık kutunun altında (234 px).
  5. Bot tutanın kesme duruşu 1,3 m yerine 1,45 m içinde (kesme menzili 1,5 m): ilk koşuda kesmeler 1,29 / 1,31 m'de,
     sınırda oluyordu.
- **Bot koşularında görülmeyenler** (birim testleri, LineSim ve ekran görüntüleri kapsıyor): insanın elleri (E ile alma,
  R basılı kesme, HUD'un kendisi; botlar aynı mesajları gövdeden gönderiyor), Dürüst bir tutan (üç koşuda tutanlar
  Karışık, Karışık, Açgözlü; ara koşularda Karışık ve Açgözlü), makas için yarışma (iki koşuda Karışık bot makasın
  dibinde duruyordu, ilk 0,4 sn'de aldı; host'un "ikinci alan reddedilir" kuralını yalnızca birim testleri sınıyor),
  primi 0 olan birini kesme, pano kilidine yakın kısalan karanlık (her koşuda 20 sn sığdı), ÇAT'ı duyup kurbanın
  yanında birini bulan üçüncü kişi (kuşkuların hepsi kurbanlardan: ışıklar gelince kurbanın 2,5 m yakınında kimse
  yoktu), botların karanlıktaki konuşma balonları (günlüğe yazılmıyor; Dürüst tutanın "Makas bende değildi." demediğini
  yalnızca birim testleri sınıyor). `-VoiceTest speech` her sürece yapay konuşma gönderttiği için tutan da karanlıkta
  ses gönderdi (botun "tutan susar" kuralı balonlar için).
- **Ekran görüntüleri:** `Builds/mock/r4_1920` ve `Builds/mock/r4_1600` (`-uimock "v5.dark*"`, 19'ar kare): ışıkların
  sönüşü (dört kare: aydınlık, titreme, karanlık, öbür yön), gri fasulyeler, makasın parıltısı ve "Makası al",
  "Makas sende" kartı ve R istemi, kesme halkası, kurbanın kartı (ÇAT anı ve kart), ışıklar geldi afişi, tutanın
  sonrası ("Kestin: Sarı, +2."), toplantı dosyası ("KARANLIKTA MAKAS"), İngilizce örnekler (tutan, halka, kurban,
  ışıklar, dosya). Koşuların `shots/` kareleri de var.
- **Kalan küçük görüntü kusurları:** karanlıkta otomatın camındaki ince parlak şerit ve mikrodalganın ekranı yanık
  kalıyor; panonun başlığı ("HAFTA SONU NÖBETİ — 2 kişi lazım") okunuyor (isim satırları gizli).

### 15.9 Kararlar ve Brief'ten sapmalar

Brief'in açık bıraktığı ya da bilerek farklı yapılanlar (neden):
- **Karanlığın süresi ölçeklenmez** (20 sn sabit, sığmazsa en az 8 sn): `-DurationScale 0.3` koşularında da olay tam
  oynansın (Brief: "taban koy"). Pano 50 sn'lik tabanla 15.–35. sn arası karanlık, kilit 45. sn.
- **Makasın yeri motorda:** motor 8 noktadan birini çeker (`LineBlackoutView.Spot`), salon noktayı dünyaya çevirir;
  host alma mesafesini aynı noktadan denetler. Böylece yer tohumdan gelir ve sonuçlarda yazar.
- **"Alındı" herkese açık** (`Taken`): parıltı sönünce herkes makasın alındığını görür; kimin aldığını değil.
- **Kesme sayısı ışıklar gelene kadar gizli** (`Snips` = −1): ÇAT'ı duymayan da ışıklar gelince sayıyı öğrenir
  (dosya satırı ve "Işıklar geldi" bildirimi). Hiç kesilmediyse satır "Karanlıkta makas hiç kesmedi." (Brief yalnızca
  sayılı satırı söylüyordu; 0 için doğal Türkçe).
- **Primi 0 olan birini kesmek** yine bir kesme sayılır (0 kazanç, `SnipMax`'tan düşer): tutan kurbanın primini bilemez,
  bilgi sızmasın.
- **Makas bırakılmaz / devredilmez:** Brief söylemiyor; basit tuttuk.
- **"Kim yakındaydı" sinyali host kuralı** (§15.3): kurban kesme anında 2,5 m içindekilerden, ÇAT'ı duyan öbürleri
  ışıklar gelince kurbanın 2,5 m yakınındakilerden kuşkulanır; kurban asla şüpheli değil (ilk denemede kurbanın
  kendisi şüpheli oluyordu, §15.5).
- **"Makas Eli" ödülünün sırası:** Kasa Faresi'nden hemen sonra (nadir hikâye önce). Ödüllerin sırası artık kendi
  listesinde (`LineAwards.Priority`), tel değeri (13) sırayı belirlemiyor.
- **Pano testleri** (`LineBoardTests`) `BlackoutChance` 0 ile koşuyor (karanlık panoyu durdurur; panonun kendi
  kuralları ayrı sınanıyor), karanlık kendi testlerinde (`LineBlackoutTests`, 15 test).
- **Tutan karanlıkta konuşmaz** ("konuşmaktan kaçınır": botlar için hiç konuşmamak); Dürüst tutan ışıklar gelince
  "Makas bende değildi." demez (yalan olurdu), susar.
- **LineSim yoklaması** (§15.5): modelin karanlıkta 0,25 sn'de bir adım atması (motorun oda saati döngüye görünmüyor).
- **Salonda pencere yoktu:** "pencerelerden ay ışığı" için batı duvarına üç yüksek pencere eklendi (gündüz de görünür).
- **İsim gizleme sunum katmanında:** ağ paketleri (gövde pozları, ses) karanlıkta da koltuk numarası taşır, oyunun
  kendisi (ses sistemi gibi) bunları isimsiz gösterir. Hile yapan bir istemci kimin nerede olduğunu okuyabilir; bu
  oyunun ses ve poz tasarımında zaten böyle.
- **Telefon görüşmeleri karanlıkta sürer** (arayüzü gizli; arayan çalarsa zil çalar ama kim olduğu yazmaz). Ayarlar
  penceresindeki kişi başı ses düzeyi listesi isimleri göstermeye devam ediyor (HUD değil, Esc ile açılan katman).
- **Karanlıkta yürüyüş yavaş** (botlar × 0,7): Brief söylemiyor; körlemesine yürüyüş hissi ve tutanın kaçışını
  zorlaştırmak için.
- **Tutan makası kimseye göstermez, bırakamaz**; ışıklar gelince makas kendiliğinden kaybolur (kimin elinde olduğu da).
- **Dosyadaki sayı sonuçlarda yok:** "Karanlıkta makas N kez kesti." satırı yalnızca toplantının dosyasında
  (`meeting.Dossier`), haftanın olay listesine (`Incidents`, sonuç kodu ve hash) girmiyor; motor ve hash değişmesin
  diye böyle bırakıldı. Bu yüzden host'un sonuç satırı sayıyı yazmıyor, her istemci dosyada gördüğü sayıyı
  "blackout: dossier … n=…" diye yazıyor ve `verify_logs.py` onu sonuçlardaki kesme sayısıyla karşılaştırıyor.
- **Işıkların günlük satırı 1,5 sn bekliyor:** host "kim yakındaydı" bildirimini ışıklar geldikten hemen sonra
  (sonraki karede) veriyor; istemci "blackout: lights" satırını bu bildirimi de görerek yazıyor (sesin sayaçları yine
  ışıkların geldiği anda kesiliyor).
