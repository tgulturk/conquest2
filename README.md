# Conquest 2

## Gereksinimler

- .NET 10 SDK (`global.json`)
- Node 26 (`.nvmrc`)
- Docker Desktop

## Çalıştırma

```powershell
./dev.ps1
```

| Adres | Ne |
| --- | --- |
| http://localhost:5173 | Oyun arayüzü |
| http://localhost:5080/api/health | API sağlık kontrolü |
| http://localhost:5341 | Seq: log, iz ve metrikler (yerelde girişsiz) |
| http://localhost:8025 | Mailpit: uygulamanın gönderdiği e-postalar (dışarı çıkmaz) |

## Testler

```powershell
dotnet test backend/Conquest.slnx
```

Docker Engine 23 gibi eski sürümlerde konteyner testi için önce `$env:DOCKER_API_VERSION = '1.42'` gerekir.

Uçtan uca testler ve yayın: [docs/YAYIN.md](docs/YAYIN.md).

## API tipleri

Derleme `frontend/openapi/Conquest.Api.json` dosyasını yazar. API değişince:

```powershell
dotnet build backend/Conquest.slnx
npm --prefix frontend run gen:api
```

## Belgeler

- [Kararlar](docs/KARARLAR.md)
- [Yol haritası](docs/YOL-HARITASI.md)
- [Yayın kılavuzu](docs/YAYIN.md)
- [Eski kurallar ve düzeltmeler](docs/ESKI-KURAL-DUZELTMELERI.md)
