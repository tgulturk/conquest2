# Admin paneli planı

Durum: aşama 1, 2 ve 3 bitti (giriş, ban, görüntüleme ve müdahale API'si). Sırada aşama 4 (arayüz).

## Ekranlar

Panel `/catalkopru` adresinde açılır ve kendi giriş ekranı vardır. Admin oturumu olmadan API 401 döner.

| Ekran | Gösterir | Yapılabilenler |
|---|---|---|
| Oyuncular | Ad, e-posta, kayıt tarihi, köy sayısı, son girişler ve IP, ban durumu | Ara, banla (sebep ile), banı kaldır |
| Oyuncu detayı | Oyuncunun köyleri, her köyün kaynağı ve toplam askeri | Köye git |
| Köy detayı | Anlık kaynak, depo, üretim, binalar; asker: köyde, eğitimde, yolda, başka köyde destekte, köye gelen destek; kuyruklar ve kalan süreler | Kaynak değiştir, köydeki asker sayısını değiştir, inşaatı / eğitimi / araştırmayı hemen bitir |
| Hareketler | Kim kime, hangi köyden hangi köye, hangi askerle, ne zaman varacak. Filtre: saldırı, destek, dönüş, tüccar, oyuncu | Hemen vardır |
| Dünya | Oyun hızı | Hızı değiştir |

## Kararlar

### Admin girişi

**Karar:** Oyun hesaplarından bağımsız, tek bir kullanıcı adı ve şifre. Giriş `/catalkopru` adresinden.

Test aşamasında kullanıcı adı `sedivan`, şifre `gulcin`. Oyun yayına çıkarken şifre değiştirilecek.

- Kullanıcı adı ve şifre `Admin:UserName` ve `Admin:Password` ayarlarından okunur (geliştirmede `appsettings.Development.json`, yayında `Admin__UserName` / `Admin__Password` ortam değişkenleri). Yayın değerleri repoya yazılmaz. Ayar boşsa panel kapalıdır.
- Ayrı cookie şeması (`conquest_admin`, HttpOnly). Oyun oturumu admin yetkisi vermez.
- Giriş endpoint'i mevcut `auth` hız sınırını kullanır, şifre sabit zamanlı karşılaştırılır.
- Oyunun menüsünde panele link yoktur.

### Ban ne yapar

**Öneri:** Oyuncu giremez, açık oturumları hemen düşer. Köyleri haritada kalır, üretmeye devam eder, saldırılabilir. Yoldaki askerleri normal işler. Ban kalkınca kaldığı yerden devam eder. Köy silme veya dondurma yok.

**Karar:** bekliyor.

## Teknik notlar

- **Ban:** `LockoutEnd` uzak bir tarihe çekilir, ardından `UpdateSecurityStampAsync`. Cookie'yi düşüren stamp değişimidir (`ValidationInterval` zaten sıfır). `SignInOutcome.Banned` eklenir ki giriş ekranı sebebini söylesin. Açık SignalR bağlantıları `PlayerConnections` ile kesilir. Sebep `User.BanReason` kolonunda (`BanReason` migration'ı). Şifre sıfırlama ban'ı kaldırmamalı (testle sabitlenecek). Yeni e-postayla yeni hesap açmayı bu ban engellemez.
- **Panel istemcisi:** Admin cookie'si `SameSite=Strict`. Girişten sonra CSRF token `/api/admin/csrf` adresinden alınır; `/api/auth/csrf` token'ı admin isteklerinde (ban, çıkış) geçmez.
- **Köyü görmek:** Veritabanındaki `Wood/Clay/Iron` bayattır, üretim tembel hesaplanıyor. Admin ekranları oyuncunun kullandığı hesaplama yolunu sahiplik kontrolü olmadan kullanır.
- **Kaynak değiştirmek:** `VillageService`'teki yol: yükle, `Settle(now)`, değiştir, kaydet, eşzamanlılık çakışmasında tekrar dene, `VillageChangedAsync` gönder. Depo üstüne yazılan kaynak silinmez, sadece üretim o kaynağa eklenmez (`Village.Store`).
- **Asker sayısını değiştirmek:** Kaynakla aynı yol. Yalnızca köydeki kendi askerleri (`Village.Units`) değişir; yoldaki, eğitimdeki ve destekteki askerlere dokunulmaz. Eksi sayı reddedilir. Nüfus sınırı admin için uygulanmaz; sınırın üstüne çıkan köy, nüfus açılana kadar yeni asker eğitemez.
- **Hızlandırmak:** Olayın `DueAt` değeri `now` yapılır, gerisini `EventProcessor` yapar (worker saniyede bir bakıyor). Savaş, ganimet, fetih için admin'e özel kod yazılmaz.
  - İnşaat kuyruğu zincirli: bitirilen işin arkasındakilerin `StartsAt` / `DueAt` değerleri yeniden hesaplanır.
  - Eğitim: partinin tamamını bitiren bir domain metodu gerekir; `DueAt` tek başına yalnızca sıradaki askeri bitirir. Sonraki partiler yeniden zincirlenir.
  - Saldırı hızlandırılınca yalnızca gidiş biter. Dönüş ayrı bir olaydır, o da ayrıca hızlandırılabilir.
- **Dünya hızı:** Kuyruktaki işler eski süreleriyle biter. Hız değiştirilmeden önce köyler o ana kadar eski hızla hesaplanmalı, yoksa yeni hız geçmiş üretime de uygulanır.
- **Kayıt:** Her admin işlemi Serilog'a yazılır: IP, ne, hedef, eski ve yeni değer.

## Sonraki aşamalar için notlar

- **Aşama 4:** Dönen tüccarlar `kind=Trade`, `returning=true` olarak gelir. `kind=Return` filtresi yalnızca orduları kapsar.
- **Aşama 4, müdahale uçları** (hepsi `POST`, admin CSRF token'ı ile; başarı 204, olmayan hedef 404, geçersiz girdi 400):
  - `/api/admin/villages/{id}/resources` gövde `{ wood, clay, iron }` (`InvalidAmount`)
  - `/api/admin/villages/{id}/units` gövde `{ units }`, her askerin sayısı sırayla (`InvalidCount`)
  - `/api/admin/villages/{id}/construction|training|research/{orderId}/finish`, gövdesiz. İnşaatta öndeki işler de biter.
  - `/api/admin/movements/{id}/arrive`, gövdesiz. Ordu ve tüccar.
  - `/api/admin/world/speed` gövde `{ speed }`, 0'dan büyük, en çok 1000 (`InvalidSpeed`). Güncel hız: `GET /api/admin/world`.
  - İnşaat, araştırma ve varış yalnızca `DueAt`'i öne çeker; sonucu olay işlenince (worker veya sonraki okuma) görünür. Eğitim partisi istek içinde biter.

## Aşamalar

Dal: `feature/admin-panel`.

1. **Giriş ve ban.** (bitti) Admin cookie şeması, giriş / çıkış, `/api/admin` grubu, oyuncu listesi, ban / ban kaldırma.
   Testler: admin oturumu olmadan 401; oyun oturumu yetmez; yanlış şifre reddedilir; banlı giremez; açık oturum düşer; şifre sıfırlama ban'ı kaldırmaz; ban kalkınca girer.
2. **Görüntüleme API'si.** (bitti) `GET /api/admin/players/{id}`, `GET /api/admin/villages/{id}`, `GET /api/admin/movements?kind=Attack|Support|Return|Trade&player=&page=`.
   Testler: kaynak değeri oyuncunun gördüğüyle aynı; asker dökümü beş yerde de doğru.
3. **Müdahale API'si.** (bitti) Kaynak ve asker sayısı değiştirme, hemen bitir / hemen vardır, dünya hızı.
   Testler: asker sayısı değişir, eksi sayı reddedilir; kuyruk yeniden zincirlenir; eğitim partisi tam biter; hızlandırılan saldırı normal savaş raporu üretir; hız değişimi geçmiş üretimi değiştirmez.
4. **Arayüz.** `/catalkopru` giriş ekranı ve sayfaları, `schema.d.ts` yeniden üretilir, metinler `i18n/tr.ts` içinde. Tarayıcıda uçtan uca denenir.

## Kapsam dışı

Bina seviyesini elle değiştirmek, `game-data.json` değerlerini panelden düzenlemek, süreli ban, IP ban.
