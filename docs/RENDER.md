# Ücretsiz deneme kurulumu: Render + Supabase

Küçük bir grupla deneme içindir. Asıl yayın kılavuzu [YAYIN.md](YAYIN.md).

| Parça | Nerede |
| --- | --- |
| API, olay işleyici, frontend | Render Free, tek container (`deploy/Dockerfile.render`) |
| Veritabanı | Supabase Free (Postgres) |
| E-posta | Brevo Free, port 2525 (Render Free 587'yi engeller) |
| Uyanık tutma | cron-job.org, 10 dakikada bir `/api/health` |

Parolalar ve anahtarlar yalnızca Render'ın **Environment** ekranına yazılır; repoya konmaz.

## 1. Supabase

1. [supabase.com](https://supabase.com) → **New project**. Region: **Central EU (Frankfurt)**. Veritabanı parolasını yalnızca harf ve rakamdan üretip kaydedin (`;` ve `'` bağlantı dizesini bozar).
2. **Project Settings → Data API → Data API'yi kapatın.** Bu adım zorunludur ve ilk dağıtımdan önce yapılır: açık kalırsa `public` şemasındaki tablolar (e-posta adresleri ve parola özetleri dahil) projenin anon anahtarıyla dışarıdan okunabilir. Oyun bu API'yi kullanmaz.
3. Üstteki **Connect → Session pooler**. `host` ve `user` değerlerini alın (port `5432`, user `postgres.xxxxx`). *Direct connection* IPv6'dır ve Render'dan çalışmaz; *Transaction pooler* (6543) da kullanılmaz.
4. Bağlantı dizesini şu biçimde hazırlayın:

```
Host=HOST;Port=5432;Database=postgres;Username=USER;Password=PAROLA;SSL Mode=Require;Maximum Pool Size=10
```

## 2. Brevo

1. [brevo.com](https://www.brevo.com) ücretsiz hesap.
2. **Senders** altında gönderen adresini doğrulayın.
3. **SMTP & API → SMTP**: login'i not alın, bir SMTP key üretin.

## 3. Render

1. [render.com](https://render.com) → GitHub ile giriş → **New → Web Service** → `tgulturk/conquest2`.
2. Ayarlar:
   - **Name:** örneğin `conquest-deneme` (adres `https://conquest-deneme.onrender.com` olur)
   - **Branch:** `main`
   - **Region:** Frankfurt
   - **Language:** Docker
   - **Dockerfile Path:** `./deploy/Dockerfile.render`
   - **Docker Build Context Directory:** `.`
   - **Instance Type:** Free
   - **Advanced → Health Check Path:** `/api/health`
3. **Environment Variables** (adres farklıysa `Email__PublicUrl`'i ona göre yazın):

```
PORT=8080
ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
ConnectionStrings__Conquest=1. bölümde hazırlanan bağlantı dizesi
Email__PublicUrl=https://conquest-deneme.onrender.com
Admin__UserName=admin paneli kullanıcı adı (boşsa panel kapalı)
Admin__Password=admin paneli şifresi
Email__Host=smtp-relay.brevo.com
Email__Port=2525
Email__UseTls=true
Email__UserName=Brevo SMTP login
Email__Password=Brevo SMTP key
Email__From=Brevo'da doğrulanan adres
RateLimiting__RequestsPerMinute=6000
RateLimiting__AuthRequestsPerMinute=60
RateLimiting__MessagesPerMinute=200
RateLimiting__ChatPerMinute=200
```

İstek sınırları yüksek tutulmuştur, çünkü Render'ın vekili arkasında oyuncular aynı IP'den geliyor görünebilir.

4. **Create Web Service**. İlk derleme 5-10 dakika sürer. Migration'lar açılışta kendiliğinden uygulanır.

## 4. Kontrol

1. `https://ADRES/api/health` → `{"status":"ok","database":"ok"}`
2. Kayıt olun; doğrulama e-postası gelmeli (spam'e de bakın).
3. Giriş yapıp bir bina yükseltin; süre dolunca ekran kendiliğinden güncellenmeli.

## 5. Uyanık tutma

[cron-job.org](https://cron-job.org) → **Create cronjob** → URL `https://ADRES/api/health`, **Every 10 minutes**.

## 6. Bilinmesi gerekenler

- `main` dalına her push, testler geçince yeni dağıtım başlatır. Dağıtım sırasında eski ve yeni kopya kısa süre birlikte çalışır, yani iki olay işleyici olur; kimsenin oynamadığı bir saatte push edin.
- Supabase Free otomatik yedek vermez. Deneme verisi önemliyse ara sıra `pg_dump` alın.
- Loglar Render'da **Logs** sekmesindedir; Seq yoktur.

## Yeni sürüm yayınlama

Canlı sürüm `main` branch'inden çıkar. `main`'e push edilince GitHub Actions testleri çalıştırır, testler geçerse Render'ın deploy hook'unu çağırır. Diğer branch'lere push canlıyı etkilemez.

Bir kereye mahsus: Render → Settings → Deploy Hook adresi, GitHub reposunda Settings → Secrets and variables → Actions altına `RENDER_DEPLOY_HOOK` adıyla eklenir.

Migration'lar deploy sırasında canlı veritabanına otomatik uygulanır ve Supabase Free'de otomatik yedek yoktur.
