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
- [ ] CI'nin GitHub'da yeşil olduğu görülecek (push gerekli).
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
- [x] Savaş (eski formül, şans -%25 ile +%25), sur, casusluk, yağma, gizli depo.
- [x] Raporlar.

**Bitti:** iki oyuncu birbirine saldırıp rapor alır; savaş formülleri birim testlidir.

## Aşama 5: Harita ve pazar

- [x] Canvas harita (PixiJS), haritadan saldırı ve kaynak gönderme.
- [x] Pazar ve tüccarlar.

**Bitti:** harita masaüstü ve mobilde akıcı kayar; kaynak gönderilip teslim alınır.

## Aşama 6: Fetih ve kalan ekranlar

- [x] Misyoner, sadakat, köy ele geçirme.
- [x] Mesajlar, sıralama, toplu bakış, ayarlar.
- [ ] Haritada gerçek cihazda dokunma (sürükleme, iki parmakla yakınlaştırma) denemesi.
- [x] Giriş sayfası haberleri.
- [x] "Baştan Başla": yapılmayacak (eski oyunda sayfa boştu).

**Bitti:** eski oyundaki özelliklerin tamamı çalışır.

Sadakat saatte 1 artar.

## Aşama 7: Yayın

- [ ] VPS, alan adı, HTTPS, Docker Compose ile dağıtım.
- [ ] Veritabanı yedeği ve geri yükleme denemesi.
- [ ] Uçtan uca testler, küçük bir grupla deneme.
- [ ] Görsel kullanım hakkı teyidi.

**Bitti:** oyun dışarıdan erişilebilir ve yedekten geri dönülebildiği denenmiştir.

## Sonrası

Klan / ittifak, görevler; ardından Atölye ve kuşatma birimleri değerlendirilir.
