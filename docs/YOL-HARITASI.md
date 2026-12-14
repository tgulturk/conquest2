# Conquest 2: Yol Haritası

Kararlar: [KARARLAR.md](KARARLAR.md). Kural düzeltmeleri: [ESKI-KURAL-DUZELTMELERI.md](ESKI-KURAL-DUZELTMELERI.md).

Sıra, her aşama sonunda çalışan ve denenebilir bir şey olacak şekilde kuruldu. Bir aşama "bitti" ölçütü sağlanmadan sonrakine geçilmez.

## Aşama 0: Hazırlık

- [ ] .NET 10 SDK, Docker ve Node kurulu ve çalışır durumda. Node 26 hazır; .NET 10 SDK kurulacak; Docker kurulu ama çalışmıyor.
- [x] `conquest2` içindeki mevcut dosyalar commit edildi (`asama-0` dalı).
- [x] GitHub reposu bağlı (`tgulturk/conquest2`).
- [x] Eski veritabanı tanımları dışa aktarıldı (`docs/eski-db`).

**Bitti:** `dotnet --list-sdks` 10.x gösterir, `docker run hello-world` çalışır, mevcut hal commit'lidir.

## Aşama 1: Proje iskeleti

- [ ] .NET çözümü: `Domain`, `Application`, `Infrastructure`, `Api`, `Worker` ve test projeleri.
- [ ] React + TypeScript + Vite uygulaması.
- [ ] Docker Compose: PostgreSQL, Seq.
- [ ] Serilog, OpenTelemetry, OpenAPI'den TypeScript tipi üretimi.
- [ ] GitHub Actions: derleme ve test.
- [ ] `static-data.json` yeni yapıya alınır, Next.js dosyaları kaldırılır (onayınla).

**Bitti:** tek komutla yerelde ayağa kalkar, örnek istek Seq'te görünür, CI yeşildir.

## Aşama 2: Hesap ve ilk köy

- [ ] Kayıt, e-posta doğrulama, giriş, parola sıfırlama, CSRF, rate limiting.
- [ ] Veritabanı şeması (`WorldId` dahil), harita 50×50, kayıtta köy oluşturma.

**Bitti:** yeni oyuncu kayıt olup köyünü görür.

E-posta göndermek için bir SMTP servisi seçilmelidir; yerelde sahte bir posta sunucusu yeterlidir.

## Aşama 3: Kaynak, inşaat ve olay motoru

- [ ] Kaynak üretimi (istek anında hesaplama) ve depo kapasitesi.
- [ ] Olay tablosu ve `Worker`; transaction ve sürüm kontrolü.
- [ ] Binalar, gereksinimler, 2'lik inşaat sırası, %75 iadeli iptal.
- [ ] Köy ekranı, tarayıcıda işleyen sayaçlar, SignalR bildirimi.

**Bitti:** oyuncu kapalıyken de inşaat zamanında tamamlanır; aynı kaynağın iki kez harcanamadığı testle gösterilir.

## Aşama 4: Asker ve savaş

- [ ] Kışla, ahır, saray; asker yetiştirme ve nüfus.
- [ ] Casus mekaniğinin yeniden tasarımı (başlamadan önce).
- [ ] Saldırı gönderme, yürüme süresi, iptal (ilk 10 dakika).
- [ ] Savaş (eski formül, şans -%25 ile +%25), sur, casusluk, yağma, gizli depo.
- [ ] Raporlar.

**Bitti:** iki oyuncu birbirine saldırıp rapor alır; savaş formülleri birim testlidir.

## Aşama 5: Harita ve pazar

- [ ] Canvas harita (PixiJS), haritadan saldırı ve kaynak gönderme.
- [ ] Pazar ve tüccarlar.

**Bitti:** harita masaüstü ve mobilde akıcı kayar; kaynak gönderilip teslim alınır.

## Aşama 6: Fetih ve kalan ekranlar

- [ ] Misyoner, sadakat, köy ele geçirme.
- [ ] Mesajlar, sıralama, toplu bakış, ayarlar.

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
