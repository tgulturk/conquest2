# Eski Kurallarda Düzeltilecekler (madde 1.1)

Kaynaklar:

- Canlı veritabanı tanımları: [eski-db/tanimlar.sql](eski-db/tanimlar.sql) (`(localdb)\MSSQLLocalDB`, `Conquest`). Aşağıda `db:satır` olarak geçer.
- Oyun verisi: [eski-db/oyun-verisi.json](eski-db/oyun-verisi.json).
- Uygulama kodu: `C:\GIT\conquest`.

Repodaki `binakontrol.sql` eskidir; kurallar için canlı veritabanı esas alınır.

## A. Sunucu doğrulamasıyla çözülecekler (karar gerektirmez)

| No | Eski davranış | Yer | Sorun | Yeni projede |
| --- | --- | --- | --- | --- |
| A1 | Asker yetiştirmede yalnızca toplam maliyet kontrol ediliyor | `Conquest1/barracks.aspx.cs:52-80` | Tek bir birime negatif sayı yazılabiliyor; negatif maliyet kaynak ekler | Her sayı sıfır veya pozitif olmalı |
| A2 | Saldırıda yalnızca "mevcuttan fazla mı" bakılıyor | `Conquest1/commandcenter.aspx.cs:78-85` | Negatif asker gönderilebiliyor | Aynı kural |
| A3 | Kontrol ve kaynak düşme ayrı adımlar | `Conquest1/DbConnection.cs:1696` | Aynı kaynak iki kez harcanabilir | Tek transaction |
| A4 | Saldırı ve pazar iptalinde işlemin durumu ve sahibi kontrol edilmiyor | `Conquest1/DbConnection.cs:2813`, `:2836` | Varıştan sonra iptal dönüş süresini bozar | Durum ve sahiplik kontrolü |
| A5 | SQL metinleri birleştirilerek kuruluyor | `Conquest1/DbConnection.cs` | SQL injection riski | Parametreli sorgu (EF Core) |

## B. Açık kural hataları (düzeltilecek)

| No | Eski davranış | Yer | Sorun | Düzeltme |
| --- | --- | --- | --- | --- |
| B3 | Pazar teslimatı ve yağma dönüşü depo kapasitesine bakmıyor | `db:451`, `db:732` | Kapasite aşılabilir | Kapasiteyle sınırla |
| B4 | Yürüme hızları uygulamada sabit yazılmış | `Conquest1/commandcenter.aspx.cs:67` | `uSpeed / 6` ile uyuşmuyor: kılıç 70 / 71,7; baltacı 50 / 56,7; hafif atlı 18 / 21,7; ağır atlı 30 / 28,3 | Tek kaynak: birim verisi |
| B5 | İnşaat iptalinde sonraki işler, iptal edilen işin bitişine kalan süre kadar öne çekiliyor | `db:1263-1272` | Yalnızca sıradaki ilk iş iptal edilirse doğru. Örnek: A 10., B 20., C 30. dakikada bitiyor; B hemen iptal edilirse C 10. dakikaya gelir (20 olmalı) | Sıra yeniden hesaplanır |

Canlı veritabanında zaten çözülmüş olduğu için listeden çıkanlar: B1 (asker üretiminde süre kaybı; `db:479`). B2 (Gizli Depo) C10'a taşındı.

## C. Denge ve tasarım kararları

| No | Canlı oyundaki davranış | Karar |
| --- | --- | --- |
| C1 | Şans savunmayı yalnızca düşürüyor (%0 ile %50 arası) (`db:503`) | -%25 ile +%25 arası |
| C2 | Savaş formülünde güç oranı %100 civarında sıçrama (`db:545-553`) | Eski formül bırakıldı; Klanlar simülatöründe ölçülen formül kullanılır (bölüm "Savaş formülü") |
| C3 | Yağmada boş kalan taşıma kapasitesi diğer kaynaklardan dolduruluyor (`db:606-627`) | Aynı (eski davranışla uyumlu) |
| C4 | Sadakat 0'ın altına inince köy alınıyor, sadakat 20 oluyor (`db:644-646`) | 0 veya altında alınır, 20 olur |
| C5 | İnşaat ve asker iptalinde **%75** iade, sıra öne çekiliyor (trigger'lar, `db:1192-1279`) | İnşaat ve asker iptalinde %75 iade (eski oyunla aynı); saldırı ve pazar ilk 10 dakikada iptal |
| C6 | İnşaat sırası 3 (`Conquest1/main.aspx.cs:78`) | 2 |
| C7 | Atölye ve Şahmerdan veride var; sayfası ve savaş etkisi yok | Aşama 8'de eklendi: Atölye açıldı, Şahmerdan sur, Mancınık seçilen bina seviyesi indirir (bölüm "Kuşatma birimleri") |
| C8 | Ele geçirilen köyün sıraları için kural yok | Sıralar iadesiz silinir; dışarıdaki askerler dağılır |
| C9 | Kendi köyüne saldırı serbest | Yasak |
| C10 | Gizli Depo canlı veritabanında **yok**; yalnızca `conquest2` içindeki `static-data.json` dosyasında var (Mancınık da öyle; Mancınık aşama 8'de bu dosyadan alındı) | Eklenecek: Gizli Depo yağmadan kaynak korur (veri `static-data.json` içinden) |
| C11 | Saldıran tamamen yenilince hayatta kalan casuslar yol süresi beklemeden eve dönüyor (`db:723-725`, trigger) | Casuslar normal yürüme süresiyle döner; kuralların tamamı "Casus mekaniği" bölümünde |
| C12 | Kışla ve ahır için süre kısaltma verisi (`TimeReduce`) var ama asker yetiştirmede kullanılmıyor | Kışla ve ahır seviyesi yetiştirme süresini kısaltacak (`TimeReduce`) |

## Aşama 3'te netleşen inşaat kuralları

- İptal iadesi depo kapasitesini aşamaz (B3 ile aynı yaklaşım).
- Üretim, kapasitenin üstündeki stoku azaltmaz.
- Aynı binanın iki seviyesi sıradaysa önce sonraki iptal edilir; aksi halde sonraki iş bir seviye atlar.
- Gereksinimler mevcut seviyeye bakar; sıradaki yükseltmeler sayılmaz.
- Dünya hızı üretimi çarpar, inşaat süresini böler.

## Casus mekaniği

Eski kuralın yerine geçer (eskide saldıran, savunanın casusu kadar casus kaybediyordu; `db:567-574`). Kayıp ve bilgi kuralları Klanlar (106. dünya) simülatöründe ölçülerek çıkarıldı; formül resmi değildir, ölçümlerin hepsine uyar. Casus araştırma seviyesi yoktur.

**Kayıp** (S: saldıran casus, D: savunan casus)

- D = 0 ise saldıran casus kaybetmez.
- D > 0 ise kayıp `S × min(1, ((D + 1) / S)^1,5)`, en yakın tam sayıya yuvarlanır.
- Kayıp yalnızca iki tarafın casus sayısına bağlıdır; ordular etkilemez.
- Saldıran casus savaşa girmez: saldırı gücü eklemez, savaşta ölmez.
- Savunan casus savaşa diğer savunucular gibi katılır (piyadeye karşı 2, atlıya karşı 1) ve onlarla aynı oranda ölür. Yalnız casus saldırısında savunan hiçbir birim kaybetmez.

Sınama değerleri (S, D, kayıp): (20,0,0) (20,1,1) (20,3,2) (20,5,3) (20,8,6) (20,10,8) (20,12,10) (20,15,14) (20,18,19) (20,20,20) (100,25,13) (1000,500,355).

**Bilgi**

| Koşul | Raporda görünen |
| --- | --- |
| Saldırandan herhangi bir birim sağ | Köydeki askerler |
| Casusların en az %50'si sağ | Kaynaklar (yağmadan sonra kalan, Gizli Depo'nun korumadığı miktar) |
| Casusların en az %70'i sağ | Bina seviyeleri ve sur |
| Casusların en az %90'ı sağ | Köyün dışındaki askerleri |

- Ordu tamamen yok olsa da sağ kalan casuslar rapor getirir.
- Sağ kalan casuslar normal yürüme süresiyle döner.
- Yalnız casus saldırısında savunana, ancak en az bir casus yakalanırsa rapor gider.

## Canlı veritabanından korunacak kurallar

- Yeni köy: her kaynaktan 750, sadakat 100, 1–7 numaralı binalar 1. seviye, diğerleri 0; boş koordinatlardan rastgele biri (`db:252-384`). `engine.ts` 800 kullanıyor; 750 esas alınır.
- Harita 50×50 (0–49).
- Oyuncunun son köyü ele geçirilemez (`db:636-637`).
- Sadakat düşüşü saldırı başına 20–30; yalnızca köy alındığında bir misyoner harcanır (`db:637-648`).
- İnşaat süresi ana bina seviyesine göre kısalır (`AdjustTime`, `db:184`).
- Hesap silinince köyler "Haydut Köyü" olarak sahipsiz kalır (`db:765-778`).

## Oyun verisi karşılaştırması

`static-data.json` canlı veritabanıyla aynı. Fazlası yalnızca Gizli Depo (bina 15 ve ilgili tablolar) ile Mancınık (asker 9). Mancınık ilk sürümde yoktu; aşama 8'de eklendi (maliyet, nüfus, savunma ve süre bu dosyadan; hız için aşağıya bakın).

## Üretim ve sadakat (kullanıcıdan)

Veritabanında ve kodda bunları artıran bir şey yok; kurallar şöyle:

- Kaynak üretimi tablodaki saatlik değerlerdir: saatte `ResourceIncrement.Increment × 360` (ekranda gösterilen değer; 1. seviyede yaklaşık 130).
- Sadakat saatte 1 artar (üst sınır 100 kabul edildi).

## Aşama 4'te netleşen asker ve savaş kuralları

**Eski davranıştan sapmalar**

- Asker iptalinde %75 iade yalnızca henüz yetişmemiş askerler için yapılır (eski trigger partinin tamamını iade ediyordu) ve depo kapasitesini aşmaz.
- Yağma, sağ kalanların taşıyabileceğinden fazla olamaz.
- Kendi köyüne saldırı yasağı (C9) oyuncunun bütün köylerini kapsar.
- Üçte birler yukarı yuvarlanınca yağma kapasiteyi 1 aşabiliyordu; fazlalık demirden düşülür.
- Saldıranın kazanması için en az bir askerin sağ kalması da gerekir (eskide yalnızca kayıp oranı %100'ün altında mı diye bakılıyordu).
- Haydut köylerine saldırılabilir; savunana rapor üretilmez.

**Savaş formülü**

Klanlar (106. dünya) simülatöründe ölçülerek çıkarıldı; ölçümler `BattleTests.cs` içinde `KlanlarMeasurementTests`.

- Saldırı gücüne piyade (1–3), şahmerdan ve mancınık (piyade olarak) ile atlılar (5–6) katılır; casus ve misyoner katılmaz. Köydeki her birim savunur.
- Birim savunması, piyade ve atlı savunmasının saldırıdaki piyade ve atlı paylarıyla ağırlıklı ortalamasıdır. Sur yüzdesiyle çarpılır, üstüne `20 + 50 × sur seviyesi` taban savunma eklenir, toplam `(100 - şans) / 100` ile çarpılır.
- Zayıf taraf tamamen ölür; güçlü taraf `(zayıf / güçlü)^1.5` oranında kaybeder.
- Gelen şahmerdanlar suru savaş için düşürür: `yuvarla(L - şahmerdan / (4 × 1.09^L))`, en az `yuvarla(L / 2)`.
- Kayıplar en yakın tam sayıya yuvarlanır, yarımlar yukarı. Şans -25 ile +25 arası tam sayıdır.
- Yağma: her kaynaktan kapasitenin üçte biri, kalan yer sırayla kil, odun, demirden doldurulur.
- Bilinen farklar: surlu savaşlarda kayıplar Klanlar'dan %1-5 düşük çıkar (taban savunma büyük olasılıkla `20 + 50 × seviye` değil). Kılıç ustasının atlı savunması Klanlar'a göre 15'ten 25'e çıkarıldı (eski veriden bilerek sapma). Şans ve misyonerin saldırı gücü ölçülmedi.

**Varsayımlar**

- Gizli Depo her kaynaktan tablodaki miktar kadarını ayrı ayrı korur.
- Yürüme süresi `uzaklık × en yavaş birimin uSpeed / 6` saniyedir, yukarı yuvarlanır (B4).
- Dünya hızı yürüme ve asker yetiştirme süresini de böler.
- Dönüş, gidiş kadar sürer; iptal edilen ordu o ana kadar yürüdüğü sürede döner.
- Kışla, ahır ve saray için ayrı sıralar vardır; sıradaki parti sayısı sınırsızdır.
- En fazla 3 misyoner (köydeki, seferdeki ve yetişen toplam; eski kural).
- Nüfus: köydeki, seferdeki ve yetişen askerler.

## Aşama 5'te netleşen pazar kuralları

**Eski oyundan aynen**

- Yalnızca kaynak gönderme vardır; teklif ve takas yoktur.
- Tüccar sayısı Pazar seviyesine göre `MarketMerchants` tablosundadır; her tüccar 1000 kaynak taşır.
- Yol her alan için 30 saniyedir (eskide 90; Mızrakçıdan yavaştı), yukarı yuvarlanır. Tüccarlar aynı sürede geri döner ve dönene kadar meşguldür.
- Kendi diğer köylerine ve haydut köylerine gönderilebilir; aynı köye gönderilemez.
- Teslimatta gönderene ve alana ticaret raporu düşer. Gelen tüccarın yükü alıcıya görünür.
- Geri çağrılan tüccar, o ana kadar yürüdüğü sürede yüküyle döner.

**Sapmalar**

- Geri çağırma yalnızca sahibine, ilk 10 dakikada ve teslimattan önce açıktır (A4, C5).
- Teslimat ve geri dönen yük depo kapasitesini aşmaz; sığmayan kaybolur (B3). Rapor gönderilen miktarı gösterir.
- Toplamı sıfır olan gönderim reddedilir (eskide kabul ediliyordu).
- Dünya hızı tüccarın yol süresini de böler.

## Bina ve asker süreleri

Eski veritabanının süreleri Klanlar'a göre çok kısaydı (1x'te Mızrakçı 45 sn, Klanlar'da 1020 sn). Bina yapım ve asker yetiştirme süreleri Klanlar'ın 1x değerlerinin kaynak üretimimizin Klanlar'a oranına (4,35) bölünmüşü yapıldı; böylece üretim ile süreler Klanlar'daki dengede kalır.

- Bina: `Klanlar taban süresi × 1,2^(seviye-1) / 4,35` değerinin yarısı. Ahır ve Atölye bunun da yarısı, Demirci %70'i, Saray 28800 sn (yarılanmamış). Örnekler: Ana Bina sv1 104 sn, sv20 3307 sn; Kışla sv10 1068 sn; Ahır ve Atölye sv10 1780 sn; Demirci sv20 15431 sn; Pazar sv10 1602 sn.
- Asker (sn): Mızrakçı 235, Kılıç 345, Baltacı 304, Casus 207, Hafif Atlı 414, Ağır Atlı 828, Şahmerdan 1104, Mancınık 1656.
- Yürüme hızı ve maden üretimi değişmedi.

## Demirci araştırması

Eski oyunda Demirci sayfası boştu; kural Klanlar (106. dünya) Demirci ekranından alındı.

- Mızrakçı ve Kılıç Ustası araştırma istemez. Baltacı, Casus, Hafif ve Ağır Atlı, Şahmerdan ve Mancınık her köyde bir kez araştırılmadan yetiştirilemez.
- Gereksinim: birimin kendi bina koşulları ve en az 1. seviye Demirci. Şahmerdan için 1. seviye Atölye; Mancınık için 2. seviye Atölye ve 12. seviye Demirci (Mancınığın Demirci 12 koşulu yetiştirmeyi de kapsar).
- Maliyet (odun / kil / demir): Baltacı 700/840/820, Casus 560/480/480, Hafif Atlı 2200/2400/2000, Ağır Atlı 3000/2400/2000, Şahmerdan 1200/1600/800, Mancınık 1600/2000/1200.
- Süre, Demirci seviyesinin `TimeReduce` oranıyla kısalır ve dünya hızına bölünür.
- **Geçici değer:** temel süreler ölçülmedi; Baltacı ve Casus 3300 sn, Hafif Atlı 9900 sn, Ağır Atlı 19800 sn, Şahmerdan 13200 sn, Mancınık 19800 sn kabul edildi (asker yetiştirme süreleriyle birlikte 5,5 ile çarpıldı).
- Aynı anda tek araştırma yapılır; iptalde %75 iade edilir (varsayım).
- Araştırma maliyetleri depo kapasitesini aşabilir (Hafif Atlı için Hammadde Deposu yükseltilmelidir).

## Aşama 6'da netleşen fetih kuralları

**Sadakat ve ele geçirme**

- Saldırıyı kazanan orduda misyoner sağ kalırsa sadakat saldırı başına bir kez 20–30 düşer.
- Sadakat saatte 1 artar; dünya hızı bu artışı da çarpar (varsayım).
- Saldırı gücü olmayan ordudaki misyoner, savunması olan köyde ölür. Boş köye yalnız giden misyoner eskisi gibi geçer.
- Sadakat 0 veya altına inince köy saldıranın olur, sadakat 20 olur ve bir misyoner harcanır (C4). Binalar, kaynaklar ve araştırmalar köyde kalır; köydeki askerler dağılır.
- Oyuncunun son köyünün sadakati düşmez. Haydut köyleri için böyle bir koruma yoktur.
- Eski sahibin o köyden başlattığı her şey iadesiz silinir: inşaat, yetiştirme ve araştırma sıraları, yoldaki orduları ve tüccarları, yükleriyle birlikte (C8).
- Başkalarının o köye gönderdiği ordu ve tüccarlar yoluna devam eder.
- Köyü alan oyuncunun arkadan gelen orduları savaşmadan geri döner.

**Hesap ve ayarlar**

- Silinen hesabın köyleri "Haydut Köyü" adıyla sahipsiz kalır; köydeki askerler savunmada kalır, sıralar ve seferler silinir.
- E-posta adresi, yeni adrese gönderilen bağlantı açılınca değişir (eskide hemen değişiyordu).
- Ayarlardaki "Baştan Başla" sayfası eski oyunda boştu; yapılmayacak (karar verildi).

**Mesaj, rapor ve sıralama**

- Mesajlar eskisi gibi: gelen, giden ve çöp kutusu, yanıtla ve ilet. Her işlem yalnızca mesajın tarafına açıktır (eskide mesaj numarası yeterliydi).
- Raporlar taraf başına okunur ve silinir; en yeni 50 savaş ve 50 ticaret raporu gösterilir. Gelen ve giden kutusu en yeni 100 mesajı gösterir.
- Başka oyuncunun e-posta adresi gösterilmez (eski sıralama sayfası gösteriyordu).
- "Arkadaş olarak ekle" bağlantısı eski oyunda çalışmıyordu; yapılmadı.
- Giriş sayfasında en yeni 10 haber görünür. Eskisi gibi haber yazma ekranı yoktur; `News` tablosuna elle eklenir.

## Kuşatma birimleri (aşama 8)

Eski veritabanında Şahmerdan'ın savaş etkisi yoktu. Kurallar, Klanlar'ın (tr106) içtima meydanı simülatöründe şans 0 ile denenerek çıkarıldı: saldıran çok güçlü, savunan 10 mızrakçı, sonuç "Sur X seviyesinden Y seviyesine indi" ve "Bina zarar gördü ve X seviyesinden Y seviyesine indi" satırlarından okundu (sur için yaklaşık 250, bina için yaklaşık 190 nokta).

- **Etki, gönderilen birimlerle ve savaş kaybedilse de olur.** Etkili birim sayısı: kazanınca `gönderilen × (1 - saldıranın kayıp oranı / 2)`, kaybedince `gönderilen × savunanın kayıp oranı / 2`.
- Kalıcı düşüş, surun savaş öncesindeki seviyesinden hesaplanır.
- Seviye `L`, `H(L)` birimle sıfırlanır. Kalan seviye: `yuvarla(L * (1 - N / S))`, `S = (2H - 1) * L / (2L - 1)`. Simülatörle sur için 130 noktada 2, bina için 187 noktada 0 fark verdi.
- `H` sur (şahmerdan, seviye 1..20): 2, 4, 7, 10, 14, 19, 24, 30, 37, 45, 55, 65, 77, 91, 106, 124, 143, 166, 191, 219.
- `H` bina (mancınık, seviye 1..30): 2, 6, 10, 15, 21, 28, 36, 45, 56, 68, 82, 98, 115, 136, 159, 185, 215, 248, 286, 328, 376, 430, 490, 558, 634, 720, 815, 922, 1041, 1175. Tablolar `game-data.json` içinde `SiegeRams` ve `SiegeCatapults`.
- Mancınık hedef bir bina seçer (Ana Bina, Atölye ve Gizli Depo hariç; Sur seçilebilir) ve Çiftlik ve Depo'yu 1'de bırakır, diğer binaları ve Sur'u 0'a indirir (Klanlar'daki en düşük seviyeler). Seviye 0 maden saatte 5 üretir. Komuta Merkezi 0 olan köyden saldırı ve destek gönderilemez. Sura atılan mancınık, şahmerdanlardan kalan seviyeye vurur. Hedef, mancınık gönderilirse zorunludur.
- Kuşatma birimleri piyade olarak saldırır (şahmerdan 2, mancınık 100) ve evdeyken savunmaya katılır.
- Hız: eski veride Şahmerdan 30 (casustan 2 kat hızlı); ikisi de 600 yapıldı: en yavaş birim, 10 alan 1000 saniye.
- Atölye: Ana Bina 10 ve Demirci 10 ister. Mevcut köylere migration ile seviye 0 olarak eklenir.
- Bilinen kenar: yükseltmesi sırada bekleyen bir bina mancınıkla indirilirse yükseltme bitince sıradaki hedef seviyesine çıkar.
