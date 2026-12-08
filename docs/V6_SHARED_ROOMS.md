# v6 taslağı: Ortak odalar ve "Kasa Sayımı" (deney dalı `experiment/shared-rooms`)

> **Durum: DENEY.** Kurallar `V5_DESIGN.md` (v5.3, `v5.3-kayit`) üzerine kurulu; bu belge yalnızca **ortak odaları** ve bu
> dilimdeki tek görevi, **Kasa Sayımı**'nı anlatır. Her şey lobi anahtarı **`SharedRooms`** ("Ortak odalar") arkasında; bu
> dalda varsayılan **açık**. Kapalıyken oyun, testler ve LineSim 03e46d1 ile birebir aynıdır.

## 1. Yön ve neden

Bugün herkes kendi ofisinde yalnız: görevler bir tık (paylaş / al), ortaklık yalnızca telefonda yaşanıyor. Kullanıcı ve
ortak geliştirici daha fazla etkileşim ve **ortak mekân** istiyor. Yeni yön:

- **İkili görevde ortaklar aynı odayı paylaşır**, grup görevinde bütün ekip bir odayı paylaşır (sonraki adım), toplantı
  odası en sonda gelir.
- Yürümek bu sefer "orada olma" süsü değil, **görevin kendisi**: neye baktığın, kime sırtını döndüğün oyunun parçası.
- v2'deki ortak ofisin sorunu (kalabalık, koşturmaca, yalanın merkezden kayması; `V3_DESIGN.md`) burada yok: oda küçük,
  görev 60 sn, ekranda tek iş var ve **kanıt yine kişiye özel**: herkes yalnızca kendi gözüyle gördüğünü bilir.

## 2. Görev tarifi

Bundan sonraki her ortak oda görevi üç parçadan oluşur:

1. **Ortak, elle yapılan bir iş:** iyi yapılırsa ikisine de (bütün odaya) kazandırır.
2. **İş sırasında gizli bir ayartma:** bencil hamle sana prim getirir, işi bozar ya da şirketi soyar.
3. **Kanıt = kim neyi gördü:** ortağın tam o an sana bakıyorsa görür. Gören bunu yalnızca kendisi bilir ve Dosya
   sistemiyle (`V5_DESIGN.md` §6) kullanır; asla herkese açık gösterilmez.

## 3. Kasa Sayımı (2. görev, Küçük Kasa'nın yerine)

**Odalar.** 2. görevde oyuncular görev gruplarına göre odalara ayrılır: odada 2 kişi, tek sayıda bir oda üçlü. Oda
toplantı odasının mimarisinden kurulur (≈ 6 × 4,6 m, kapı, pencereler, bitkiler, sarkıt lambalar); her oda sahnede ayrı,
uzak bir yerde durur, odalar birbirini görmez ve duymaz. Görev 1 ve 3, molalar, toplantı, Kriz ve final değişmedi.

**Düzen.** İki sayım tezgâhı karşılıklı duvarlarda, sırt sırta, yaklaşık 4 m arayla. Her tezgâhta odanın banknotlarının
yarısı bir tepside ve bir şirket zarfı durur. Yani ortağını izlemek için kendi işine sırtını dönmen gerekir. Üçlü odada
üçüncü tezgâh pencerelerin altında.

**İş.**
- Tepsindeki bir banknota bak, **E**: banknot zarfa gider (≈ 0,6 sn uzanma animasyonu).
- Tepsi boşalınca zarfa bak, **E**: zarf mühürlenir.
- Süre (TaskPlay, 60 sn) bitmeden odadaki **bütün** zarflar mühürlenirse odadaki herkes **+2 prim** (işbirliği bonusu).
- Mühürlenmemiş bir zarf kalırsa o odada kimse bonus almaz. Herkes mühürlediyse görev 3 sn sonra biter.

**Ayartma.**
- Bir banknota bakarken **R'yi 1,5 sn basılı tut**: banknot cebine gider, **+1 prim** sana, gizlice (açılışta ödenir).
- Bu sırada elinin cebe gidişi (banknot elinde, "kurcalama" animasyonu) odadaki herkese görünür; tutuşu bırakırsan bir
  şey olmaz.
- Oyuncu başına en çok **`CountPocketMax`** banknot (varsayılan 3).

**Görüldü kuralı.**
- 1,5 saniyelik tutuşun **herhangi bir anında** bir oda arkadaşı hırsızı **görüyorsa** (§4) tanık olur.
- Hırsıza söylenmez. Tanığa özel bildirim gelir: "Gördün: {0} kasadan cebine para koydu."
- Görev açıklanınca tanığın elinde hırsız hakkında bir **dosya** olur (mevcut Dosya sistemi, kasa türü: açılırsa +3 suç;
  Kriz görüşmeleri bitene kadar aç ya da imha et). Aynı tanığın aynı hırsızı birkaç kez görmesi **tek dosya**dır.
- Dosya sisteminin kuralı aynen geçerli: açılıştan sonra hedef, hakkındaki dosyayı (ve kimin tuttuğunu) görür; susma
  pazarlığı ("Dosyamı imha et, 1 prim senin") buradan doğar.

**Denetim (havuz).**
- Açılışta herkes **kendi odasının** sonucunu özel olarak öğrenir: bonus var mı, kendi cebine ne koydu
  ("Oda: bonus +2 · Senin cebin: +1"). Oda arkadaşının cebini öğrenmez.
- Toplantıda dosya yalnızca **bütün odaların toplam eksiğini** söyler: "Kasalardan toplam N prim eksik." Oda, isim, hırsız
  sayısı yok.
- N > 0 ise görev başarısız sayılır ve bugünkü kuralla oylanır: oylama başladığında dosyası açılmamış (çözülmemiş) bir
  hırsız varsa oylama yapılır; her hırsızın dosyası açıldıysa yapılmaz. Görülmemiş hırsızın dosyası yoktur: o hırsız
  oylamayı garantiler.

**Haftanın gündemi.** Kasa Sayımı, Küçük Kasa'nın seviyesinde oynar: oda başına banknot **küçük 6 / orta 8 / büyük 10**
(`CountBillsSmall/Normal/Big`). Bonus (+2) ve banknotun değeri (+1) değişmez.

| Ayar (`LineConfig`) | Varsayılan |
|---|---|
| `CountBillsSmall / Normal / Big` | 6 / 8 / 10 (tezgâh başı yarısı) |
| `CountBonus` | 2 |
| `CountPocketPay` | 1 |
| `CountPocketMax` | 3 |
| `CountPocketHold` | 1,5 sn |
| `CountBillSeconds` | 0,6 sn |
| `RoomSightHalfAngle` / `RoomSightRange` | 35° / 9 m |
| Dosya bedeli | `CashWhistleBlame` (3) |

## 4. "Kim neyi gördü" kuralı

Host'ta `Sees(gözlemci, hedef)`:
- hedefin gövdesi (yerden 1,05 m) gözlemcinin **kamera konisinin** içinde (yarı açı **35°**, `RoomSightHalfAngle`; bakış
  yönü oyuncunun kamerası: sağa sola ve yukarı aşağı),
- **9 m**'den yakın (`RoomSightRange`),
- arada oda eşyası yok (odanın çarpıştırıcılarına ışın; karakterler engel sayılmaz).

Koni matematiği Unity'siz ve test edilebilir (`LineRoomSight.InCone`), ışın testi `CountRoom.Sees`. Host, bir tutuş
sürdükçe 8 Hz'de her oda arkadaşını dener; cep işlemi kabul edilince gören her arkadaşı motora **host'a özel** bir
bildirimle bildirir (`ILineEngine.ReportSeen`). Motor bu yüzden deterministik kalır: aynı girdiler aynı sonucu verir.
Ekranlar arkadaşları 0,2 sn geriden çizdiği için cebin bitişinden sonraki **0,35 sn** içinde dönüp hırsızı gören de tanık
sayılır (aksi halde ekranında eli cebe giderken gördüğü an host'ta "çoktan bitmiş" olurdu).
Tutuşun işareti (el cebe gidiyor) oda arkadaşlarına da yalnızca **o an hırsızı gördükleri sürece** gönderilir: ekranda
gördüğün, gördüğündür.

Botların da bakışı var: dürüst bot ara sıra arkasını dönüp ortağına bakar; açgözlü bot cebe atmadan önce kimsenin
bakmadığından emin olur (ama tutuşa başladıktan sonra dönen başı geç fark eder).

## 5. `SharedRooms` anahtarı

- Lobide "Ortak odalar" kutusu (kurucu seçer, herkes notta görür); otomatik koşular için `-sharedrooms on|off`. Bu dalda
  varsayılan **açık**.
- Motorda `LineSetup.SharedRooms` (varsayılan **kapalı**): kapalıyken 2. görev Küçük Kasa'dır ve maç 03e46d1 ile aynıdır.
  CoreTests'in eski 381 testi aynen geçer; LineSim'in standart çıktısı Command ve Wall satırları dışında aynıdır.
- Protokol 10, ayar sürümü 10 (yeni alanlar yukarıdaki tablo). Kural kimliği `v5.3-kayit` olarak kaldı; ortak odalı maç
  sonuçta `SharedRooms = true` taşır ve host günlüğü `rooms=on` yazar.

## 6. Ağ, ses ve botlar (kısa)

- **Yürüme:** istemci kendi pozunu 8 Hz gönderir (toplantı odasındaki ortak bakışla aynı düzen: güvenilmez kanal, değiştiyse
  ya da saniyede bir); host odanın içinde tutar, hızlı yürüyüş sınırını uygular, botlarını ekler ve herkese yalnızca
  **oda arkadaşlarının** pozunu yollar. İstemci arkadaşlarını 0,2 sn geriden, ara değerle çizer (yürüme / bekleme /
  uzanma / kurcalama animasyonu, isim etiketi, söylediği cümle).
- **Oda sesi:** oda içinde açık ses (mevcut "Office" yakınlık modu; odalar 45 m arayla, 14 m'lik ses menzilinin dışında).
  Telefon görüşmeleri odalar arasında bugünkü gibi çalışır, kayıt cihazı görüşmeyi kaydeder. Oda içi konuşma kayda girmez.
- **Botlar:** yürüyerek tezgâhına gider, insan hızında sayar. Dürüst asla cebe atmaz ve ara sıra ortağını izler. Açgözlü,
  kimse bakmıyorken `CountPocketMax`'a kadar cebe atar. Karışık, kimse bakmıyorken 1–2 tane atar (tohumlu yazı tura).
  Tanık botlar mevcut dosya kurallarını kullanır. Odada birkaç cümle söylerler ("Sayıyorum, sayıyorum…", "Arkana bakma,
  işine bak.").

## 7. Doğrulama (bu dilim)

- **Testler:** CoreTests 401 (eski 381 + `LineCashCountTests` 20), TelemetryTests 51, MusicTests 20, VoiceTests 109.
- **Anahtar kapalı = eski oyun:** LineSim standart komutu (`--matches 1000`) Command ve Wall satırları dışında
  `Tools/LineSim/v5-sim.txt` ile birebir aynı.
- **Botlu koşular** (`-Bots -DurationScale 0.3 -VoiceTest speech -CallTest -BotPolicy rotate`, `verify_logs.py` PASS):
  - `Builds/runs/r1_p4`: odada 6 banknot (küçük hafta), 4 tezgâhın 4'ü mühürlü, iki oda da bonus aldı; 4 cep (Açgözlü 3,
    Karışık 1), dürüst bot onları görecek odada değildi: tanık 0, dosya 0.
  - `Builds/runs/r1_p6`: odada 10 banknot (büyük hafta), 6/6 mühürlü, 3/3 oda bonus; 8 cep (Açgözlü 3 + 2, Karışık 1 + 2);
    dürüst bot bir kez arkasını dönüp Açgözlü'yü gördü: 1 dosya, toplantıda açıldı.
  - Oda sesi çalışıyor: Kasa Sayımı sırasında host'un ses istatistiklerinde oda arkadaşlarına giden yakınlık kareleri var,
    diğer odalara giden her kare "out_of_range".
- **Ekran görüntüleri:** `Builds/mock/r1_1920`, `Builds/mock/r1_1600` (`-uimock "v5.rooms*"`) ve koşuların
  `shots/*count_*` dosyaları.

## 8. Bilinen eksikler

- Oda, toplantı odasının mimarisinden çalışma anında kuruluyor (sahne değişmedi); kendine ait bir Blender kabuğu yok.
- Karakterlerin "cebe koyma" hareketi eldeki animasyonlardan (kurcalama) ve kodla taşınan bir banknottan oluşuyor; gerçek
  bir el-cep animasyonu yok. Kendi bedenini (eller) birinci şahısta görmüyorsun.
- Yürüme istemci yetkili, host yalnızca oda sınırı ve hız sınırıyla doğruluyor; aynı yere iki kişi girebilir (birbirini
  itme yok).
- Cep işleminin 1,5 sn tutuşu host'ta 8 Hz poz paketleriyle doğrulanıyor (en az yarısı görülmüş olmalı; tutuş sürerken
  paketler tam hızda gider); kötü bir ağda meşru bir cep reddedilebilir (bot yeniden dener, insan R'yi yeniden basar).
- Bakış, oyuncunun kamera yönü: kamerayı çevirmek bakmak demek. Göz ucuyla görme, ses ya da ayak sesiyle fark etme yok.
- Görülen hırsız bunu görev açılışında (dosya listesinde) öğrenir; görev sırasında öğrenmez.
- Kural kimliği değişmedi; analizde ortak odalı maçlar `SharedRooms` alanıyla ayrılmalı.
- LineSim Kasa Sayımı'nı oynamıyor (varsayılan görevler değişmedi); sayılar yalnızca botlu koşulardan.
- `DurationScale 0.3` koşularında görev 18 sn: botlar yürüyüp sayıp mühürlemeye ancak yetişiyor; dürüst bot zaman
  daralınca izlemeyi bırakıyor. Gerçek sürede (60 sn) izleme daha sık olur.
- Aynı odada telefonla da konuşulabiliyor (oda arkadaşını aramak engellenmedi); görüşme kayda girer, oda içi ses girmez.

## 9. Sonraki görevler (aynı tarifle)

- **Müşteri Teklifi (ikili):** iki kişi aynı masada bir teklif dosyasını sayfa sayfa hazırlar; iyi teklif ikisine prim.
  Ayartma: sayfaları kendi adına imzalamak (bonusu tek başına almak) ya da rakip firmaya fotoğrafını çekmek. Kanıt: kim
  kimin kalemini gördü.
- **Doğum Günü Zarfı (grup):** bütün ekip bir odada müdürün hediyesi için zarfa para koyar; zarf dolarsa herkes prim alır.
  Ayartma: zarfa koyuyormuş gibi yapıp koymamak ya da zarftan almak. Kanıt: sıradaki kişinin kim neyi koyarken gördüğü.
- **Nöbet Panosu (grup):** Hafta Sonu Nöbeti, duvardaki panoda herkesin önünde; ismini yazar, sonra kimse bakmazken
  silebilirsin. Kanıt: silerken gören.
- **Kaos olayları** (görev sırasında, odalara gelen):
  - **Elektrik Kesildi:** odada ışıklar birkaç saniye söner; görme kuralı karanlıkta çalışmaz (herkes için hem fırsat hem
    şüphe).
  - **Müdür Bakmıyorken:** müdür kapıdan geçer; o an cebe atan herkes müdüre görünür (açık suç), sonra gider.
  - **Sıcak Dosya:** müdür odaya bir şikâyet dosyası bırakır; görev bitince kimin tezgâhındaysa o +1 suç alır. Dosyayı
    başkasının tezgâhına bırakmak serbest, ama bırakırken görülen hakkında gören dosya tutar.
