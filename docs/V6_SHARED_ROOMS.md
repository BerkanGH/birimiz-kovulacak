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

- **Kasa:** en düşük koltuk sol kilide, sonraki sağa gider ("Öbür kilidi biri tutsun!"); üçlü odada üçüncüsü bekler. Kasa açılınca en yakın desteyi
  alır, makineye götürür (kuyrukta yan yana). **Dürüst** asla cebe koymaz, duvara çevrilmiş kamerayı geri çevirir
  ("Kamerayı kim çevirdi bunu?"). v2b: boş durup sürekli etrafa bakmaz; yalnızca oda arkadaşı makineden uzakta deste
  taşırken dönüp bakar (1,4–2,4 sn, sonra 5–9 sn ara) ve oda arkadaşı kasanın girintisindeyken (ya da deste taşırken %40)
  monitöre gider (5–8 sn, sonra 6–12 sn ara); ikisini de yalnızca odanın işi buna vakit bırakıyorsa yapar (havuzdaki
  desteler × 11 sn / kişi + 8 sn'den çok süre varsa: `LineBot.CountSpare`). **Açgözlü** (en çok 3) ve **Karışık** (yazı
  tura, 1–2) cebe koymak isterken önce kamerayı çevirebilir (Açgözlü %60, Karışık %30) ya da zili çalabilir (%45); taşırken
  biri görüyorsa (Açgözlü ve "dikkatli" Karışık: kamera da görüyorsa) 4 sn'ye kadar sessiz bir köşeye gider (v2: 7 sn);
  kimse görmüyorken durur ve R'yi tutar. v2b: Karışık botların yarısı (haftalık yazı tura) kameraya aldırmaz: kadrajda da
  cebe koyar, monitörün başındaki Dürüst onu görür.
- **Salon (v2b):** gönüllü olan bot panoya yürür ve adını yazar (silinirse yeniden yazar). Pano kilide 18 sn kala (oyunun
  en çok %40'ı) hâlâ eksikse **kurtarma imzası** gelir: Dürüst ("Ben yazmam" demediyse) her zaman, Açgözlü %60, Karışık
  %75 (haftalık yazı tura) panoya yürüyüp adını yazar (eksik nöbet herkese pahalı: tutmayana 0 prim + 2 suç, tutana −1
  suç). Panoda adı olan Dürüst, son 15 sn panonun yakınında durup arada bir panoya bakar (silineni görür, adı silinirse
  yeniden yazar). **Silme** artık seyrek ve hesaplı: yalnızca kendi adı panoda olan, panoda tam gereken kadar isim varken
  (bir isim eksilince nöbet eksik kalır, kendi adı kalır), son 10 sn'de (kilitten 1 sn öncesine kadar), kimse bakmıyorken
  ve haftalık yazı turası tutarsa (Açgözlü %50, Karışık %25) bir rakibin adını siler. Dürüst asla silmez.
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
| Dürüst izleme | taşıyan arkadaşa bakış; girintide / taşırken monitör 5–8 sn | `LineBot.CountStep`, `CountBundleSeconds` 11 | Monitörden tanıklık oyunda olabiliyor mu, insanlar monitöre gidiyor mu? |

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
