# Yayın kılavuzu

Oyun tek bir Linux sunucuda Docker Compose ile çalışır. Dosyalar `deploy/` klasöründedir:

| Servis | Görevi |
| --- | --- |
| `web` | Caddy: HTTPS sertifikası, React dosyaları, `/api` ve `/hubs` yönlendirmesi |
| `migrate` | Her dağıtımda bir kez veritabanı migration'larını uygular ve kapanır |
| `api` | API ve olay işleyici. **Tek kopya** çalışmalıdır |
| `postgres` | Veritabanı; dışarıya kapalı |
| `seq` | Log arayüzü; yalnızca sunucunun kendisinden erişilir |

Parolaları ve API anahtarlarını yalnızca sunucudaki `deploy/.env` dosyasına yazın.

## 1. Hazırlık

- **Sunucu:** Ubuntu LTS, en az 2 çekirdek ve 4 GB RAM. Aylık 20–30 $ bütçe bu boyut için yeterlidir (örneğin Hetzner, DigitalOcean); güncel fiyatı sağlayıcıdan kontrol edin.
- **Alan adı:** bir kayıt firmasından alın. Sunucunun IPv4 adresine `A` kaydı açın. **`AAAA` (IPv6) kaydı açmayın:** Docker'ın varsayılan ağında IPv6 istekleri aynı adresten geliyormuş gibi görünür ve bütün oyuncular tek istek sınırını paylaşır.
- **E-posta:** SMTP veren bir servis (örneğin Brevo) seçin; kotayı ve fiyatı kontrol edin. Gönderen alan adını doğrulayın (servisin verdiği SPF, DKIM ve DMARC kayıtları), yoksa iletiler spam'e düşer. Port 587 (STARTTLS) kullanılır; 465 desteklenmez.

## 2. Sunucu kurulumu

1. SSH'ı anahtarla kullanın, parola ile girişi kapatın, root olmayan bir kullanıcı açın.
2. Güvenlik duvarında yalnızca 22, 80 ve 443 açık olsun.
3. Docker Engine ve Compose eklentisini [resmi adımlarla](https://docs.docker.com/engine/install/ubuntu/) kurun; kullanıcıyı `docker` grubuna ekleyin.
4. Kodu alın. İlk kurulumdan önce aşama dalları `main` ile birleştirilip GitHub'a push edilmiş olmalı (ya da klondan sonra `git checkout asama-7` için dal push edilmeli). Repo özelse sunucuya salt okunur bir [deploy key](https://docs.github.com/en/authentication/connecting-to-github-with-ssh/managing-deploy-keys) tanımlayın:

```bash
git clone git@github.com:tgulturk/conquest2.git
```

5. Ayarları doldurun:

```bash
cd conquest2/deploy
cp .env.example .env
chmod 600 .env
nano .env
```

## 3. İlk dağıtım

```bash
docker compose up -d --build
docker compose logs migrate
curl https://ALAN_ADI/api/health
```

Beklenen yanıt: `{"status":"ok","database":"ok"}`. Sertifika ilk istekte birkaç saniye sürebilir; alınamazsa `docker compose logs web` nedenini yazar (genelde DNS kaydı veya kapalı port).

Ardından tarayıcıda kontrol edin:

1. Kayıt olun; doğrulama e-postası gelmeli ve bağlantı alan adınızla başlamalı.
2. Bir bina yükseltin; süre dolunca ekran kendiliğinden güncellenmeli.
3. Ayarlar → Son girişler'de kendi IP adresiniz görünmeli. `172.` ile başlayan bir adres görünüyorsa istek sınırı bütün oyuncular için ortaktır; durdurup inceleyin.

## 4. Loglar (Seq)

Kendi bilgisayarınızdan tünel açın, sonra `http://localhost:5341` adresine girin:

```bash
ssh -L 5341:127.0.0.1:5341 kullanici@SUNUCU
```

Kullanıcı `admin`, parola `.env` içindeki `SEQ_ADMIN_PASSWORD` (yalnızca Seq'in ilk açılışında okunur).

## 5. Yedek ve geri yükleme

`deploy/backup.sh` veritabanını `deploy/backups/` altına yazar ve 14 günden eski yedekleri siler. Her gece çalışması için `crontab -e`:

```
15 3 * * * /home/kullanici/conquest2/deploy/backup.sh
```

**Yedekleri sunucunun dışına da kopyalayın**; sunucu giderse içindeki yedek de gider. Örneğin kendi bilgisayarınızdan:

```bash
scp -r kullanici@SUNUCU:conquest2/deploy/backups .
```

Yedekte e-posta adresleri, parola özetleri ve IP kayıtları vardır; güvenli bir yerde tutun.

Geri yükleme (mevcut veritabanının **yerine geçer**; yedekten sonraki her şey kaybolur):

```bash
./restore.sh backups/conquest-TARIH.dump
```

Yedek önce ayrı bir veritabanına yüklenir; dosya bozuksa canlı veri değişmez. Geri yüklemeden sonra zamanı geçmiş oyun olayları sırayla işlenir.

## 6. Güncelleme

```bash
git pull
./deploy/backup.sh
docker compose -f deploy/compose.yml up -d --build
```

`migrate` servisi başarısız olursa yeni API başlamaz; `docker compose -f deploy/compose.yml logs migrate` ile bakın. Geri dönmek için önceki commit'e geçip aynı komutu çalıştırın; yeni sürüm şemayı değiştirdiyse yedeği de geri yükleyin.

## 7. Yayın yığınını yerelde deneme ve uçtan uca testler

Aynı yığın `https://localhost:8443` adresinde, sahte posta sunucusuyla (`http://localhost:8026`) çalışır. Depo kökünden:

```powershell
docker compose --env-file deploy/e2e.env -f deploy/compose.yml -f deploy/compose.e2e.yml up -d --build
```

```powershell
npm --prefix frontend run e2e
```

Testler ilk kez çalıştırılacaksa önce `frontend` klasöründe `npx playwright install chromium` gerekir. Testler bu yığının dünya hızını 1000 yapar. Kapatmak ve verisini silmek için:

```powershell
docker compose --env-file deploy/e2e.env -f deploy/compose.yml -f deploy/compose.e2e.yml down -v
```

## 8. Küçük grupla deneme

- [ ] Telefonda haritayı parmakla sürükleme.
- [ ] Telefonda iki parmakla yakınlaştırma ve uzaklaştırma.
- [ ] Haritada köye dokununca bilgi kutusu açılıyor; sürüklerken yanlışlıkla seçilmiyor.
- [ ] Kayıt e-postası farklı sağlayıcılarda (Gmail, Outlook) spam'e düşmüyor.
- [ ] Bir saldırı ve bir kaynak gönderimi iki gerçek oyuncu arasında tamamlanıyor.
- [ ] Sunucuda alınan bir yedek geri yüklenip oyun açılıyor.
