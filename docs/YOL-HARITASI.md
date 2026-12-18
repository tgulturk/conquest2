# Conquest 2: Yol Haritası

Kararlar: [KARARLAR.md](KARARLAR.md). Kural düzeltmeleri: [ESKI-KURAL-DUZELTMELERI.md](ESKI-KURAL-DUZELTMELERI.md).

Sıra, her aşama sonunda çalışan ve denenebilir bir şey olacak şekilde kuruldu. Bir aşama "bitti" ölçütü sağlanmadan sonrakine geçilmez.

## Aşama 0: Hazırlık

- [x] .NET 10 SDK (10.0.405), Docker (23.0.5) ve Node (26) kurulu ve çalışıyor.
- [x] `conquest2` içindeki mevcut dosyalar commit edildi (`asama-0` dalı).
- [x] GitHub reposu bağlı (`tgulturk/conquest2`).
- [x] Eski veritabanı tanımları dışa aktarıldı (`docs/eski-db`).

**Bitti:** `dotnet --list-sdks` 10.x gösterir, `docker run hello-world` çalışır, mevcut hal commit'lidir.

## Aşama 1: Proje iskeleti

- [x] .NET çözümü (`backend/`): `Domain`, `Application`, `Infrastructure`, `Api`, `Worker` ve test projeleri.
- [x] React + TypeScript + Vite uygulaması (`frontend/`).
- [x] Docker Compose: PostgreSQL 18, Seq 2026.2.
- [x] Serilog, OpenTelemetry (iz ve metrikler Seq'e), OpenAPI'den TypeScript tipi üretimi.
- [x] GitHub Actions dosyası yazıldı.
- [x] CI GitHub'da yeşil (2026-12-14, `main` = `7e6d0c7`).
- [x] Oyun verisi `Conquest.Domain` içine alındı, Next.js dosyaları kaldırıldı. Eski motor kodu Aşama 3'te referans için: `git show cb06c9a:src/game/engine.ts`.

**Bitti:** `./dev.ps1` ile yerelde ayağa kalkar, örnek istek Seq'te görünür, CI yeşildir.

## Aşama 2: Hesap ve ilk köy

- [x] Kayıt, e-posta doğrulama, giriş, parola sıfırlama, CSRF, rate limiting.
- [x] Veritabanı şeması (`WorldId` dahil), harita 50×50, kayıtta köy oluşturma.

**Bitti:** yeni oyuncu kayıt olup köyünü görür.

E-posta göndermek için bir SMTP servisi seçilmelidir; yerelde sahte bir posta sunucusu yeterlidir.

## Aşama 3: Kaynak, inşaat ve olay motoru

- [x] Kaynak üretimi (istek anında hesaplama) ve depo kapasitesi.
- [x] Olay tablosu ve `Worker`; transaction ve sürüm kontrolü.
- [x] Binalar, gereksinimler, 2'lik inşaat sırası, %75 iadeli iptal.
- [x] Köy ekranı, tarayıcıda işleyen sayaçlar, SignalR bildirimi.

**Bitti:** oyuncu kapalıyken de inşaat zamanında tamamlanır; aynı kaynağın iki kez harcanamadığı testle gösterilir.

## Aşama 4: Asker ve savaş

- [x] Kışla, ahır, saray; asker yetiştirme ve nüfus.
- [x] Casus mekaniğinin yeniden tasarımı: [Casus mekaniği](ESKI-KURAL-DUZELTMELERI.md#casus-mekaniği).
- [x] Saldırı gönderme, yürüme süresi, iptal (ilk 10 dakika).
- [x] Savaş (formül Klanlar simülatöründen, şans -%25 ile +%25), sur, casusluk, yağma, gizli depo.
- [x] Raporlar.

**Bitti:** iki oyuncu birbirine saldırıp rapor alır; savaş formülleri birim testlidir.

## Aşama 5: Harita ve pazar

- [x] Canvas harita (PixiJS), haritadan saldırı ve kaynak gönderme.
- [x] Pazar ve tüccarlar.

**Bitti:** harita masaüstü ve mobilde akıcı kayar; kaynak gönderilip teslim alınır.

## Aşama 6: Fetih ve kalan ekranlar

- [x] Misyoner, sadakat, köy ele geçirme.
- [x] Mesajlar, sıralama, toplu bakış, ayarlar.
- [ ] Haritada gerçek cihazda dokunma (sürükleme, iki parmakla yakınlaştırma) denemesi. Aşama 7'deki küçük grup denemesine bırakıldı.
- [x] Giriş sayfası haberleri.
- [x] "Baştan Başla": yapılmayacak (eski oyunda sayfa boştu).

**Bitti:** eski oyundaki özelliklerin tamamı çalışır.

Sadakat saatte 1 artar.

## Aşama 7: Yayın

- [x] Docker Compose dağıtımı, HTTPS, migration adımı ([YAYIN.md](YAYIN.md)); yerelde `https://localhost:8443` üzerinde denendi.
- [ ] VPS, alan adı ve SMTP servisinin alınması, sunucuya kurulum.
- [x] Veritabanı yedeği ve geri yükleme denemesi (yerel yayın yığınında).
- [x] Uçtan uca testler (Playwright: kayıt, inşaat, saldırı, harita).
- [ ] Küçük bir grupla deneme ([liste](YAYIN.md#8-küçük-grupla-deneme)).
- [ ] Görsel kullanım hakkı teyidi. Teyit edilemedi; repoda eski görsel olmadığı için yayını engellemiyor.

**Bitti:** oyun dışarıdan erişilebilir ve yedekten geri dönülebildiği denenmiştir.

## Sonrası

## Aşama 8: Atölye ve kuşatma birimleri

- [x] Atölye (bina 14) açıldı; Ana Bina 10 ve Demirci 10 ister.
- [x] Şahmerdan (birim 8) sur indirir, Mancınık (birim 9) seçilen binayı indirir; kurallar simülatörden ölçüldü ([ESKI-KURAL-DUZELTMELERI.md](ESKI-KURAL-DUZELTMELERI.md#kuşatma-birimleri-aşama-8)).
- [x] Migration: ordu dizileri 9 birime genişler, her köye Atölye satırı eklenir.
- [x] Saldırı formunda mancınık hedefi, raporda sur ve bina düşüşü.
- [ ] Atölye, şahmerdan ve mancınık görselleri ([GORSEL-ISTEMLERI.md](GORSEL-ISTEMLERI.md) 36–38).

**Bitti:** atölye inşa edilir, kuşatma birimleri yetişir ve savaşta etkili olur.

## Aşama 9: Destek askeri

Oyuncu askerini başka bir köye savunma için gönderir; asker orada kalır, köy saldırıya uğrarsa birlikte savunur. Bugün ordu hareketi yalnızca saldırıdır (`ArmyMovement`), köyde sahibi dışında asker tutan bir yapı yoktur.

Kararlar (onaylandı):

- [x] **Kime gönderilir?** Oyuncu istediği her köye destek gönderebilir: kendi köyü, başka oyuncunun köyü ve haydut köyü dahil. Kendi köyüne gönderdiği ile başkasınınki arasında fark yok; klan gelince de kural değişmez.
- [x] **Köy düşerse destek askeri ne olur?** Ev sahibi köy ele geçirilince yabancı destek askerleri kendi köylerine döner; kendi sahibinin askeri (kural C8) yok olur.
- [x] **Hangi birimler gidebilir?** Hepsi, Misyoner hariç (fetih için saldırı gerekir). Sur ve bina indiren birimler gidebilir ama savunmada etkisizdir.

Başkasının köyüne destek göndermenin getirdiği kurallar:

- Destek askeri bir köyde dururken köyün sahibi onu geri gönderebilir; gönderen de istediği an geri çeker.
- Oyuncu, kendi desteğinin durduğu köye saldıramaz (saldırı `OwnSupport` hatasıyla reddedilir); önce askerini çekmesi gerekir. Başka oyuncunun desteği o köyde durabilir ve savunur.
- Haydut köyünde duran destek, o köye saldıran herkese karşı savunur. Haydut köyü fethedilirse hayatta kalan destek askerleri evine döner (fetih için savunanların hepsinin ölmesi gerektiğinden pratikte yalnızca yuvarlama artıkları kalır).
- Ev sahibi destek askerini görür (Toplanma Yeri), destekçi de ev sahibini bilir; ev sahibine "destek geldi" bildirimi gider. Casus raporu, köyde duran yabancı destek askerlerini de gösterir.
- Destek, hedef köyün sahibi kim olursa olsun varınca durur; yoldayken köy el değiştirirse de askerler yine oraya varır (yeni sahibi köyün sahibi olarak onları geri gönderebilir).

Veri ve kurallar:

- [x] `ArmyMovement`'a destek bayrağı (`Support`) eklenir. Varışta saldırı çözülmez; asker hedef köyde `Stationed` kaydına (ev köy, ev sahibi köy, birlik dizisi) eklenir. Aynı ev köyden gelen destek tek satırda birleşir. Migration: yeni tablo ve sütun.
- [x] Yürüme süresi saldırıyla aynı (en yavaş birim), yağma yok. Gönderirken askerler ev köyden düşer, geri çekilince `Welcome` ile döner.
- [x] Savunma (`Raid.Resolve`): savunan birimler = köydeki birimler + köydeki bütün destek birimleri. Kayıplar her gruba payı oranında dağıtılır; duvar ve şans tüm gruba aynı uygulanır.
- [x] Geri çekme: destek gönderen kendi askerini istediği an geri çeker, ev sahibi de yabancı askeri geri yollayabilir. İkisi de dönüş hareketi başlatır (varış süresi gidiş kadar). Yoldaki destek, saldırı gibi 10 dakika içinde geri çevrilebilir.
- [x] Casus raporu: "dışarıdaki birlikler" bölümü ev köyün hem yoldaki hem başka köyde duran askerlerini kapsar.
- [x] Rapor: savunma raporunda her destekçi kendi askerini ve kaybını görür; ev sahibi toplamı görür. (Destek varışı için ayrı bildirim yok: köy ekranı canlı güncellenir ve gelen destek Toplanma Yeri listesinde görünür; bildirim sonraya bırakıldı.)
- [x] API: `POST /villages/{id}/supports`, köy özetinde `abroad` (dışarıdaki birliklerim) ve `hosting` (köydeki yabancı birlikler), `DELETE /villages/{id}/stationed/{sid}` (gönderen geri çeker), `POST /villages/{id}/guests/{sid}/dismissals` (ev sahibi gönderir). Yoldaki destek saldırı gibi `DELETE .../attacks/{id}` ile geri çevrilir.

Arayüz:

- [x] Harita popup'ına üçüncü sekme "Destek" (birim satırları ve Maks. düğmeleri saldırı formuyla ortak, mancınık hedefi yok).
- [x] Toplanma Yeri ekranında "Köydeki yabancı birlikler" ve "Dışarıdaki birliklerim" listeleri, her satırda geri çek / geri gönder düğmesi.
- [x] Köy özetinde destek hareketleri (yolda, duran).

Testler:

- [x] Destek varır ve kaydı oluşur; ikinci destek aynı satırda birleşir.
- [x] Saldırıda destek askeri savunur, kayıplar orantılı dağılır, raporlar iki tarafa doğru yazılır.
- [x] Geri çekme ve ev sahibinin geri göndermesi; yoldaki desteğin geri çevrilmesi.
- [x] Ev sahibi köy fethedilince destek askerleri döner; ev köy fethedilince kayıtlar silinir.
- [x] Başkasının köyüne ve haydut köyüne destek gider ve durur; kendi köyüne de gider. Misyonerli ordu reddedilir.
- [x] Kendi desteğinin durduğu köye saldırı reddedilir; başkasının desteği olan köyde savunur.
- [x] Haydut köyünde duran destek saldırıda savunur; köy fethedilince destek evine döner.
- [x] Destek yoldayken hedef el değiştirirse yine varır (yeni karar, bkz. yukarı).

**Bitti:** oyuncu askerini kendi köyüne yollar, saldırıda orada savunur, istediği an geri çeker; raporlar ve harita doğru gösterir.

## Aşama 10: Klan

Oyuncular klan kurar, birbirini davet eder, klan içi mesajlaşır ve klanlar arası diplomasi (müttefik, düşman) kurar. Bugün oyuncular arasında hiçbir bağ yok; yalnızca harita renk anahtarında ve popup'ta klan yerleri hazır ("Klan" alanı, lacivert / turkuaz / kırmızı parlama, legend satırları).

Kararlar (onaylandı; sohbet ayrıca istendi):

- [x] **Üyelik:** Bir oyuncu en fazla bir klanda olur. Klan adı (en çok 32) ve kısa etiket (2–5 harf, oyuncu adının yanında görünür) benzersiz. Önerilen üye üst sınırı 50, ileride ayarlanabilir.
- [x] **Roller:** Lider (1 kişi, devredilebilir), Yönetici (davet, atma, diplomasi, duyuru), Üye. Lider klandan ayrılamaz; önce devreder ya da klanı dağıtır. Lider hesabı silinirse en eski yönetici lider olur, yönetici yoksa en eski üye; kimse kalmazsa klan kapanır.
- [x] **Katılım:** Yalnızca davetle. Davet 7 gün geçerli, oyuncu kabul ya da reddeder, bir oyuncunun en çok 10 bekleyen daveti olur. (Başvuru sistemi sonraya.)
- [x] **Diplomasi:** Klan ilişkisi ikili ve karşılıklı: Tarafsız (varsayılan), Müttefik (iki yönetici/lider onaylar), Düşman (tek taraf ilan eder, karşı taraf onaylamaz). Müttefiklik tek taraflı bozulabilir. Oyun kuralına etkisi yok: müttefike saldırı engellenmez, yalnızca renk ve rapor etiketi değişir. Önerilen: müttefik sayısı sınırsız değil, en çok 5.
- [x] **Savaş kuralları:** Aynı klanın üyesine saldırı engellenir (`SameClan` hatası). Destek zaten herkese gidebilir (Aşama 9), klan kuralı eklemez. Klan üyeleri birbirinin köy listesini göremez; harita ve sıralama yeterli.
- [x] **Klan puanı:** Üyelerin köy puanı toplamı. Sıralamada oyuncu listesinin yanında klan sıralaması.

Veri:

- [x] `Clan` (Id, Name, Tag, Description, CreatedAt, `Version`), `ClanMember` (ClanId, UserId unique, Role, JoinedAt), `ClanInvite` (Id, ClanId, UserId, InvitedBy, ExpiresAt), `ClanRelation` (ClanA, ClanB, Kind, Pending, ProposedBy), `ClanMessage` (Id, ClanId, UserId, Text, CreatedAt, Pinned). Migration: dört beş yeni tablo, yabancı anahtarlar `Restrict`.
- [x] Oyuncu hesabı silinince (onaylanmamış hesap temizliği dahil) üyelik ve davetleri silinir; klan yönetim kuralı yukarıdaki gibi işler.
- [x] Köy listesi ve harita yanıtı `ClanId` / `ClanTag` taşır; `MapVillage` sahibinin klan etiketini ve oyuncunun klanına göre ilişkiyi (`Relation`: Own, Clan, Ally, Enemy, Neutral, Bandit) sunucuda hesaplar, istemci renk seçer.

Kurallar ve API:

- [x] `POST /api/clans` (kur), `GET /api/clans/{id}`, `GET /api/clans/mine`, `PATCH /api/clans/mine` (açıklama), `DELETE /api/clans/mine` (lider dağıtır).
- [x] `POST /api/clans/mine/invites` (oyuncu adıyla davet), `DELETE .../invites/{id}`, `GET /api/invites` (bana gelen), `POST /api/invites/{id}/accept` ve `/decline`.
- [x] `POST /api/clans/mine/leave`, `DELETE /api/clans/mine/members/{userId}` (atma), `PUT .../members/{userId}/role`, `POST .../transfer` (liderlik).
- [x] `PUT /api/clans/mine/relations/{clanId}` (müttefik teklifi, düşman ilanı, tarafsıza dönüş), `POST .../relations/{clanId}/accept`.
- [x] Saldırı: aynı klan üyesine `SameClan` hatası; destek ve kaynak gönderme serbest.
- [x] Rapor: saldırı raporlarında iki tarafın klan etiketi görünür (etiket raporda saklanmaz, rapor okunurken oyuncunun o anki klanından alınır). Klan içi olay günlüğü (kim girdi, kim çıktı) yapılmadı, sonraya bırakıldı.
- [x] **Klan sohbeti:** klanın tek ortak sohbet odası. Mesaj en çok 500 karakter, sıralı (Id), klana özel; üye olmayan okuyamaz ve yazamaz, klandan çıkan geçmişi göremez. Geçmiş 30 gün ya da son 500 mesaj tutulur, eskileri temizlenir (Worker). Yazan, mesajı kendi başına silebilir; yönetici ve lider herkesinkini siler. Yönetici duyurusu sabit mesaj olarak odanın başında durur.
- [x] Sohbet API: `GET /api/clans/mine/chat?after={id}` (geçmiş ve yeni mesajlar), `POST /api/clans/mine/chat`, `DELETE /api/clans/mine/chat/{id}`, `PUT /api/clans/mine/chat/pin/{id}`. Yazma hız sınırlı (dakikada en çok 20). Gerçek zamanlı teslim mevcut SignalR hub'ıyla: klan grubuna `ClanMessage` olayı; üyelik değişince gruba katılım/çıkış sunucuda yenilenir. Mesajlar düz metin olarak gösterilir (HTML yorumlanmaz).
- [x] Okunmamış sayısı: son okunan Id üyede saklanır (`ClanMember.LastReadChatId`), menüde klan düğmesinde rozet.
- [x] Hız sınırı ve doğrulama: ad, etiket, açıklama temizlenir, küfür/boşluk kuralı oyuncu adıyla aynı.

Arayüz:

- [x] Menüde "Klan" (şu an "Yakında" yazan düğme): klansızken "Klan kur" formu ve gelen davetler; klanlıyken Genel, Üyeler, Diplomasi, Sohbet sekmeleri. Sohbet: mesaj listesi, yazma kutusu, sabit duyuru, canlı güncelleme.
- [x] Harita: popup'ta klan alanı, parlama renkleri gerçek ilişkiden gelir, legend satırları görünür kalır.
- [x] Oyuncu profili ve sıralama: klan etiketi, klan sıralaması sekmesi.
- [x] Köy popup'ı "Saldırı" sekmesi aynı klan üyesinde kapalı, nedeni yazılı.

Testler:

- [x] Klan kurulur; aynı ad ve etiket reddedilir; oyuncu ikinci klan kuramaz ve ikinci klana katılamaz.
- [x] Davet, kabul, ret, süre dolması; yetkisiz davet reddedilir.
- [x] Atma, ayrılma, rol değiştirme, liderlik devri; lider ayrılamaz; lider hesabı silinince devir.
- [x] Müttefik teklifi karşı onay ister, düşman ilanı tek taraflıdır; ilişki iki tarafta aynı görünür.
- [x] Aynı klana saldırı `SameClan`; müttefik ve düşmana saldırı serbesttir.
- [x] Harita `Relation` alanı doğru; rapor etiketi; klan puanı toplamı.
- [x] Sohbet: üye yazar ve diğer üyeler görür; klan dışı kişi okuyamaz ve yazamaz; klandan çıkan yeni mesajları alamaz; 500 karakter üstü reddedilir; yazan kendi mesajını, yönetici herkesinkini siler, sıradan üye başkasınınkini silemez; eski mesajlar temizlenir; hız sınırı çalışır.

**Bitti:** oyuncular klan kurar, davetle büyütür, diplomasi kurar; harita, rapor ve sıralama klanı doğru gösterir; aynı klana saldırı engellenir.

## Aşama 11: Göçmen (boş araziye yeni köy)

Karar: köy kurmak için özel bir birim (10, "Göçmen"), Ana Binadan yetiştirilir. Haritadaki boş araziye yürür ve orada sıfırdan bir köy kurar. Harita küçük (58 arazi), bu yüzden köy sayısı tavanı yok; fren maliyet ve kural.

- [x] Şartlar: Ana Bina 15, Demirci 15, Pazar 10, Hammadde Deposu 15 (depo, 15k'lık birim ve 10k'lık araştırma için gerekli). Araştırma her köyde ayrı: 10.000 / 10.000 / 10.000, 59400 sn (1x dünyada 16,5 sa; 3x dünyada 5,5 sa).
- [x] Birim: 15.000 / 15.000 / 15.000, nüfus 80, taban eğitim süresi 32400 sn, hız 3240 (1x dünyada kare başına 9 dk; 3x dünyada kare başına 3 dk, 20 kare 1 saat, yetişme 1 sa 26 dk), saldırıya ve desteğe katılamaz.
- [x] Köy başına ömür boyu tek hak (`HasFounded`). Aynı anda tek Göçmen olabilir (köyde, yolda ya da yetişiyor). Hak yalnız köy gerçekten kurulunca harcanır: yolda geri çağrılan ya da arazi dolu çıkıp dönen birim hakkı geri getirir. Kurulan köyü sonra biri alsa da hak geri gelmez. Ele geçirilen köyün kullanılmamış hakkı yeni sahibine geçer.
- [x] Yürüyüş `ArmyMovement` üzerinde (`Founding`, `TargetX`, `TargetY`; `TargetVillageId` kurucu köyün kendisi). Aynı araziye giden başka bir Göçmen varken gönderilemez. Varınca arazi doluysa geri döner.
- [x] Ana köy (`IsCapital`): oyuncunun ilk köyü, hiçbir zaman ele geçirilemez. Eski "son köy alınamaz" kuralının yerini aldı. Göç, her oyuncunun en eski köyünü ana köy sayar.
- [x] Arayüz: Ana Binada yetiştirme, haritada boş araziye dokununca "Köy kur" penceresi (yalnız Göçmeni evde olan köyde).
- [x] Testler: etki alanı (`SettlerTests`), uçtan uca (köy kurulur, arazi dolu, geri çağırma, saldırı/destek reddi, ana köy alınamaz).

## Sonrası

Görevler, klan başvuru sistemi, genel sohbet, klan içi köy görünürlüğü ve ortak sefer planı.
