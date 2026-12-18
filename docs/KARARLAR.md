# Conquest 2: Karar Listesi

Geliştirmeye başlamadan önce netleşmesi gereken konular. Sıra bağımlılığa göredir: üstteki karar alttakileri etkiler. Her adımda bir maddeyi konuşup `Durum` ve `Karar` satırlarını güncelleriz.

Durum değerleri: `Açık`, `Karar verildi`.

## Mevcut projeden çıkan notlar

Eski `conquest` (ASP.NET WebForms + SQL Server) incelemesinden:

- Bina, asker, saldırı ve pazar işlemleri `BinaKontrol` stored procedure'ü ile sayfa açılışlarında işleniyor. Kimse sayfa açmazsa zamanı gelen olay işlenmiyor.
- Arayüzdeki sayaçlar 1 saniyelik `asp:Timer` ile sunucuya gidip geliyor.
- Kodda string birleştirme ile kurulan SQL sorguları var (SQL injection riski). Yeni projede tüm sorgular parametreli olacak.
- Eski repoda yalnızca `BinaKontrol` script'i var; tablo şeması yok. Oyun verileri ise `conquest2` içinde mevcut (aşağıda).

## `conquest2` klasöründe şu an ne var

Bir Next.js (TypeScript) başlangıcı duruyor. `package.json` içinde Drizzle ORM ve PostgreSQL sürücüsü tanımlı; dosyaların çoğu henüz commit edilmemiş.

- `src/game/data/static-data.json`: bina maliyetleri, inşaat süreleri, askerler, sur savunması, depo kapasitesi vb. Eski veritabanındaki `bID` / `rID` numaralarını kullanıyor. Backend ne olursa olsun yeniden kullanılabilir.
- `src/game/engine.ts`, `static.ts`, `engine.test.ts`: kaynak hesaplama ve inşaat kuyruğu mantığı. C#'a taşınırken referans alınabilir.
- `src/app`: varsayılan ana sayfa; `login`, `register`, `village` klasörleri boş.

Bu dosyalara dokunulmadı.

---

## 1. Kapsam

**Durum:** Karar verildi

- **1.1** Eski oyun birebir mi taşınacak, yoksa kurallar yeniden mi tasarlanacak?
- **1.2** İlk sürümde (MVP) hangi özellikler olacak? Mevcut özellikler: kaynak üretimi, binalar, asker yetiştirme, saldırı ve raporlar, pazar, mesajlar, harita, sıralama, saray / misyoner / sadakat ile köy fethi, toplu bakış, ayarlar.
- **1.3** Tek dünya mı, birden fazla dünya (sunucu) mı?
- **1.4** Oyun hızı, harita boyutu, hedef oyuncu sayısı.
- **1.5** Yeni özellik isteniyor mu? (klan/ittifak, görevler, bildirimler vb.)

**Karar:**

- **1.1** Eski kurallar küçük düzeltmelerle taşınacak. Liste: [ESKI-KURAL-DUZELTMELERI.md](ESKI-KURAL-DUZELTMELERI.md). A ve B maddeleri düzeltilecek; C maddeleri karara bağlandı.
- **1.2** İlk sürümde eski özelliklerin tamamı olacak.
- **1.3** Tek dünya; veri modelinde `WorldId` baştan bulunacak.
- **1.4** Dünya hızı ayarlanabilir (varsayılan 1x), harita boyutu 100×100 (koordinat 0–99); harita resmi dört adet 2048 px resmin (docs/art) yan yana birleşimi, köy yerleri resimdeki çitli toprak alanlardan bulunur (~59), hedef birkaç yüz oyuncu.
- **1.5** İlk sürümden sonra: klan / ittifak ve görevler.

## 2. Eski veriler

**Durum:** Karar verildi

- **2.1** `static-data.json` içindeki oyun dengesi verileri güncel ve eksiksiz mi? Eski veritabanının yedeği veya şema script'i hâlâ elinde mi (karşılaştırma için)?
- **2.2** Eski kullanıcılar ve köyler taşınacak mı?

**Öneri:** Denge verileri için `static-data.json` kullanılsın, kullanıcı verisi taşınmasın, sıfırdan başlansın.

**Karar:** Oyun dengesi için canlı veritabanından alınan `docs/eski-db/oyun-verisi.json` esas alınacak (Gizli Depo verisi ayrıca `static-data.json` içinden alınacak; Mancınık aşama 8'de eklendi). Eski kullanıcılar ve köyler taşınmayacak, sıfırdan başlanacak.

## 3. Zaman ve olay motoru

**Durum:** Karar verildi

- **3.1 Kaynak üretimi:** Sürekli güncelleme yerine "son miktar + üretim hızı + son güncelleme zamanı" ile istek anında hesaplama.
  **Öneri:** İstek anında hesaplama. Bir olay işlenirken de ilgili köylerin kaynakları önce olayın planlanan zamanına kadar hesaplanıp kaydedilir, sonra olay uygulanır.
- **3.2 Süreli işler** (inşaat, asker, saldırı, pazar): Bitiş zamanı olan olaylar tabloda tutulur, arka planda çalışan bir işleyici zamanı gelince sırayla işler.
  Seçenekler: kendi `BackgroundService`'imiz, Hangfire, Quartz.NET.
  **Öneri:** Kendi `BackgroundService`'imiz + PostgreSQL olay tablosu. Olayların zaman sırasına göre işlenmesi oyunun doğruluğu için şart; genel amaçlı job kütüphaneleri sıra garantisi vermek için tasarlanmamış.
- **3.3 Tutarlılık:** Aynı olay iki kez işlenmemeli, aynı kaynak iki kez harcanmamalı.
  **Öneri:** Her olay tek transaction içinde işlensin, köy kaydında optimistic concurrency kullanılsın.

**Karar:** 3.1–3.3 önerileri kabul edildi. Ekrandaki kaynak sayacını tarayıcı yürütür; miktar veya hız bir olayla değişince sunucu yeni değerleri SignalR ile gönderir. Harcamalarda yalnızca sunucu hesabı geçerlidir.

## 4. Frontend

**Durum:** Karar verildi

Belirleyici ölçüt: oyuncuya en iyi performans ve deneyim. Kod bakımı Claude ile yapılacağı için dil aşinalığı ölçüt değil.

**Karar:** React + TypeScript + Vite. Canlıda statik dosyalar ve .NET API çalışır, ayrı bir Node sunucusu yoktur.

- **4.1** Harita canvas ile çizilecek (PixiJS).
- **4.2** Arayüz baştan mobil uyumlu olacak.
- **4.3** Eski görselleri kullanma hakkı varsa onlar kalacak, yoksa yenileri hazırlanacak. Kullanım hakkı teyit edilmedi (2026-12-14). Repoda eski oyundan görsel yok; hak teyit edilmeden eklenmeyecek.
- **4.4** `conquest2` içindeki Next.js başlangıcından oyun verisi alınacak, kalanı bırakılacak. Silmeden önce mevcut dosyalar commit edilecek (o aşamada onay istenecek).

## 5. Mimari

**Durum:** Karar verildi

Seçenekler: modüler monolith, mikroservis.

**Öneri:** Modüler monolith. Tek geliştirici ve bu ölçek için mikroservis gereksiz maliyet getirir. Katmanlar: `Domain` (oyun kuralları, veritabanından bağımsız), `Application`, `Infrastructure`, `Api`, `Worker` (ilk başta API ile aynı process'te çalışabilir).

**Karar:** Modüler monolith, öneri kabul edildi.

## 6. Backend teknolojileri

**Durum:** Karar verildi

| Konu | Öneri |
| --- | --- |
| Sürüm | Güncel LTS sürüm (.NET 10). Bu makinede en yüksek SDK 8.0.403; .NET 8 desteği Kasım 2026'da bitti, .NET 10 SDK kurulmalı |
| API | ASP.NET Core Web API, OpenAPI dokümanı ile |
| Veri erişimi | EF Core; ağır sorgularda gerekirse Dapper |
| Canlı bildirim | SignalR (saldırı geldi, inşaat bitti). Geri sayım istemcide yapılır |
| Doğrulama | Tüm oyun kuralları sunucuda kontrol edilir |

**Karar:** Tablodaki öneriler kabul edildi. React tarafının tipleri OpenAPI dokümanından üretilecek.

## 7. Veritabanı

**Durum:** Karar verildi

Seçenekler: PostgreSQL, SQL Server.

**Öneri:** PostgreSQL. Ücretsiz, Linux/Docker'da rahat, EF Core desteği iyi. SQL Server'ın tek avantajı mevcut aşinalık; Express sürümünün kaynak ve boyut sınırları var.

**Karar:** PostgreSQL.

## 8. Cache

**Durum:** Karar verildi

Seçenekler: bellek içi (`HybridCache`), Redis.

**Öneri:** `HybridCache` ile başla (statik oyun verileri, sıralama). Birden fazla sunucuya çıkınca Redis ekle; kod değişikliği küçük olur.

**Karar:** `HybridCache` ile başlanacak, ihtiyaç doğunca Redis eklenecek.

## 9. Kuyruk

**Durum:** Karar verildi

Seçenekler: broker yok (veritabanı tablosu), RabbitMQ, Kafka.

**Öneri:** MVP'de broker yok. Oyun olayları 3. maddedeki tabloda, yan işler (e-posta vb.) outbox tablosunda. İhtiyaç doğarsa RabbitMQ. Kafka bu proje için fazla.

**Karar:** Başta broker yok; olay tablosu ve outbox kullanılacak.

## 10. Log ve izleme

**Durum:** Karar verildi

**Öneri:** Serilog ile yapılandırılmış log + Seq (arayüzden arama; lisans koşulları kurulumdan önce kontrol edilecek). Metrik ve trace için OpenTelemetry. Yerel geliştirmede .NET Aspire değerlendirilebilir.

**Karar:** Serilog + Seq + OpenTelemetry. Loglar Seq web arayüzünden izlenecek. .NET Aspire şimdilik kullanılmayacak; yerel ortam Docker Compose ile kurulu.

## 11. Kimlik doğrulama ve güvenlik

**Durum:** Karar verildi

- **11.1** ASP.NET Core Identity (parola hash'leme hazır gelir).
- **11.2** Cookie mi JWT mi? **Öneri:** Yalnızca web istemcisi olacaksa cookie. Mobil uygulama planlanıyorsa token.
- **11.3** E-posta doğrulama, parola sıfırlama, Google ile giriş istenir mi?
- **11.4** Çoklu hesap kuralı ve giriş/IP kaydı (eskide `loginlog` var).
- **11.5** İstek sınırlama (bot ve spam'e karşı ASP.NET Core rate limiting).

**Karar:** ASP.NET Core Identity; HttpOnly cookie (ileride ayrı mobil uygulama olursa token eklenir); kayıtta e-posta doğrulama ve parola sıfırlama; Google ile giriş ilk sürümde yok; kişi başı tek hesap, giriş ve IP kaydı tutulur, otomatik ceza yok; rate limiting. Cookie oturumu için React dosyaları ve API aynı adresten (aynı origin) sunulacak; veri değiştiren isteklerde ve SignalR bağlantısında CSRF koruması olacak.

## 12. Dil ve isimlendirme

**Durum:** Karar verildi

- **12.1** Kod ve veritabanı isimleri. **Öneri:** İngilizce (eskide Türkçe ve İngilizce karışık).
- **12.2** Oyun arayüzü yalnızca Türkçe mi, çok dilli mi? **Öneri:** Türkçe başla, metinleri baştan kaynak dosyalarında tut.

**Karar:** Kod ve veritabanı İngilizce; arayüz Türkçe başlayacak, metinler dil dosyalarında tutulacak.

## 13. Altyapı ve dağıtım

**Durum:** Karar verildi

- **13.1** Repo yapısı. **Öneri:** Tek repo (`conquest2`).
- **13.2** Yerel ortam. **Öneri:** Docker Compose (PostgreSQL, Seq).
- **13.3** Canlı ortam: kendi sunucun, VPS, Azure? Aylık bütçe nedir?
- **13.4** CI/CD. **Öneri:** GitHub Actions (kod GitHub'da tutulacaksa).

**Karar:** Tek repo; yerelde Docker Compose (PostgreSQL, Seq); canlıda Linux VPS (en az 2 çekirdek, 4 GB RAM) üzerinde Docker Compose; kod GitHub'da, CI/CD GitHub Actions.

## 14. Test

**Durum:** Karar verildi

**Öneri:** Oyun formülleri (savaş, yürüme süresi, üretim) için xUnit birim testleri; olay işleme için Testcontainers ile gerçek PostgreSQL üzerinde entegrasyon testleri.

**Karar:** xUnit birim testleri, Testcontainers ile entegrasyon testleri, kritik akışlar (kayıt, inşaat, saldırı) için Playwright uçtan uca testleri.

---

## Yayın kararları (Aşama 7)

- **Sunucu ve bütçe:** henüz sunucu ve alan adı yok; aylık bütçe en fazla 20–30 $, olabildiğince az.
- **SMTP:** servis henüz seçilmedi; ayarlar genel SMTP olarak hazır (`deploy/.env`).
- **Seq:** canlıda kullanılacak; kullanıcı lisans metnini okudu ve uygun buldu (2026-12-14).
- **Dağıtım:** Caddy HTTPS ve statik dosyaları sunar, `/api` ve `/hubs` isteklerini API'ye iletir; migration ayrı bir adımda uygulanır. Adımlar: [YAYIN.md](YAYIN.md).
- **Gerçek cihazda dokunma:** küçük grupla denemede, HTTPS adresinde denenecek.

## Hesap güvenliği kararları (2026-12-14)

- **Doğrulanmamış hesaplar** 48 saat sonra köyüyle birlikte silinir. Son 24 saatte doğrulama bağlantısı gönderildiyse silme bağlantının süresi dolana kadar bekler. Köye giden bir ordu veya tüccar varsa silme onun varmasını bekler.
- **Hesap e-postaları** (doğrulama, sıfırlama, adres değişikliği) adres başına saatte en fazla 3 tanedir; fazlası sessizce gönderilmez. Bedeli: bir başkası, adresi bilerek saatte 3 sıfırlama isteyip o kişinin parola sıfırlamasını geciktirebilir (giriş etkilenmez).
- **Kayıt formu** bir adresin kayıtlı olup olmadığını söylemez; o adrese bilgi e-postası gider. Kalan iz: kayıt yeni bir adresle yapılmışsa kullanıcı adı alınmış görünür, kayıtlı bir adresle yapılmışsa görünmez. Ayarlardaki adres değiştirme (giriş ve parola ister) "bu adres kullanılıyor" demeye devam eder.
- **Hesap kilidi yok.** Parola denemesini yalnızca IP başına istek sınırı yavaşlatır; çok sayıda IP'den denemeye karşı koruma zayıftır.

## Açık kalanlar

- **Yayın:** sunucu, alan adı ve SMTP servisi alınacak. Kod GitHub'da (herkese açık repo): `main` ve aşama dalları push edildi.
- **Görsel kullanım hakkı** (4.3): teyit edilemedi. Yayını engellemiyor, çünkü repoda eski görsel yok.
- **Demirci araştırma süreleri** geçici ([değerler](ESKI-KURAL-DUZELTMELERI.md#demirci-araştırması)); ölçülünce güncellenecek.

- **Docker sürümü:** bu makinedeki Docker Engine 23 eski; güncellenene kadar konteyner testi `DOCKER_API_VERSION=1.42` ister.
- **Olay işleyici** tek kopya çalışmalı: birden fazla API örneği açılırsa olayların zaman sırası garanti edilmez. (`deploy/compose.yml` tek `api` çalıştırıyor.)
- **Yayında canlı bildirim:** hub, sayfa adresini `Email:PublicUrl` ile karşılaştırıyor; bu ayar yanlışsa bildirimler sessizce kesilir, ekran yalnızca geri sayımla yenilenir. (Uçtan uca test, Caddy arkasında bildirimin geldiğini doğruluyor.)
