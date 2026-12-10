# Carolija API

ASP.NET Core 9 + EF Core (PostgreSQL / Neon) + ASP.NET Identity. Prijava preko emaila/lozinke ili Google računa, JWT access token (60 min) + refresh token (30 dana, rotira se pri svakom osvježavanju).

## Konfiguracija (user-secrets)

Osjetljivi podaci se ne drže u repozitoriju. Lokalno ih postavi kroz `.NET user-secrets` u `carolijaAPI` folderu:

```powershell
dotnet user-secrets set "JWT:Secret" "NAJMANJE_32_ZNAKA_DUG_NASUMICAN_STRING"
dotnet user-secrets set "Cloudinary:CloudName" "YOUR_CLOUD_NAME"
dotnet user-secrets set "Cloudinary:ApiKey" "YOUR_CLOUDINARY_API_KEY"
dotnet user-secrets set "Cloudinary:ApiSecret" "YOUR_CLOUDINARY_API_SECRET"
dotnet user-secrets set "ImgBB:ApiKey" "YOUR_IMGBB_KEY"   # samo rezerva ako Cloudinary nije postavljen
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=...;Database=...;Username=...;Password=...;SSL Mode=Require;"
dotnet user-secrets set "Google:ClientId" "XXXX.apps.googleusercontent.com"
dotnet user-secrets set "Turnstile:SiteKey" "YOUR_TURNSTILE_SITE_KEY"
dotnet user-secrets set "Turnstile:SecretKey" "YOUR_TURNSTILE_SECRET_KEY"
```

Na Renderu (produkcija) iste vrijednosti idu kao environment varijable, s `__` umjesto `:` (npr. `Google__ClientId`, `JWT__Secret`, `Cors__AllowedOrigins__0`).

Ostale opcije (vidi [appsettings.Example.json](appsettings.Example.json)):

| Ključ | Opis |
|---|---|
| `JWT:AccessTokenMinutes` / `JWT:RefreshTokenDays` | Trajanje tokena (default 60 min / 30 dana) |
| `Cors:AllowedOrigins` | Lista frontend adresa kojima je dozvoljen pristup |
| `Seed:AdminEmails` | Emailovi koji pri pokretanju dobijaju Admin ulogu (ako račun postoji, ili se kreira ako je postavljen `Seed:AdminPassword`) |
| `Seed:AdminPassword` | Opcionalno — lozinka za automatski kreiran admin račun. Ne stavljati u repozitorij. |

Turnstile (captcha) je opcionalan: ako ključevi nisu postavljeni u Development okruženju, provjera se preskače, a frontend ne prikazuje widget.

## Slike (Cloudinary)

Kad su postavljeni `Cloudinary:CloudName`, `Cloudinary:ApiKey` i `Cloudinary:ApiSecret`, sve nove slike idu na Cloudinary
(folder `carolija/products` i `carolija/categories`). Original se pri uploadu smanji na najviše 2000 px, a pri prikazu
Cloudinary sam bira format (WebP/AVIF) i kvalitet. Kad se slika, biljka ili kategorija obriše, slika se briše i s Cloudinaryja.
Bez tih ključeva upload i dalje ide na ImgBB.

Ključevi su u Cloudinary konzoli: **Settings → API Keys** (Cloud name je na vrhu stranice).
Na Renderu: ili jedna varijabla `CLOUDINARY_URL` (kopirana iz Cloudinary konzole, s pravim ključem i secretom umjesto `<...>`), ili tri: `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret`.

**Prebacivanje starih slika:** u admin panelu (Pregled) pojavi se kartica „Prebacivanje slika na Cloudinary“ dok god
ima slika na starom servisu. Dugme ih prebacuje u serijama; sigurno ga je pokrenuti više puta.
API: `GET /api/admin/images/status`, `POST /api/admin/images/migrate-to-cloudinary?batchSize=25`.

## Email obavijesti o narudžbama

Kada stigne nova narudžba, admin dobije email (s listom biljaka, adresom i telefonom), a kupac potvrdu.
Kupac dobije email i kada se narudžba potvrdi, pošalje, isporuči ili otkaže; admin kada kupac otkaže.
Bez podešavanja se ništa ne šalje (shop radi normalno).

Gmail (besplatno): na Google nalogu uključite 2-Step Verification, pa na
https://myaccount.google.com/apppasswords napravite "App password" (16 slova). Na Renderu dodajte:

| Varijabla | Vrijednost |
|---|---|
| `Email__Username` | Gmail adresa s koje se šalje |
| `Email__Password` | App password (ne obična lozinka) |
| `Email__AdminRecipients__0` | (opcionalno) kome idu obavijesti o novim narudžbama; podrazumijevano `Seed:AdminEmails` |
| `Email__SiteUrl` | (opcionalno) adresa shopa za dugmad u emailu |

Slanje ide u pozadini s 3 pokušaja; greške se samo upišu u log i ne utiču na narudžbu.

## Veličine i pretraga

- Biljka može imati do 10 veličina (npr. Mala/Velika), svaka sa svojom cijenom i zalihom (admin → uredi biljku → Veličine).
  Cijena biljke je tada najniža cijena veličine ("od X KM"), a zaliha zbir zaliha veličina.
- Pretraga koristi PostgreSQL `pg_trgm` (trigram sličnost), pa nalazi i pogrešno napisane nazive ("sieboldina", "patriott").

## Prikaz linka na Facebooku

`carolija-frontend/worker/index.js` za `/products/:id` crawlerima (Facebook, WhatsApp, Viber…) upisuje naziv, cijenu,
opis i sliku biljke (Cloudinary, izrezano na 1200×630). Provjera: https://developers.facebook.com/tools/debug/

## Google prijava — postavljanje

1. [Google Cloud Console](https://console.cloud.google.com/) → **APIs & Services → Credentials → Create credentials → OAuth client ID**.
2. Tip: **Web application**.
3. **Authorized JavaScript origins**: dodaj sve adrese s kojih se otvara frontend, npr.
   `http://localhost:4200`, `http://localhost:4300` i produkcijsku adresu (npr. `https://carolija.<nesto>.workers.dev`).
   Redirect URI nije potreban (koristi se Google Identity Services dugme).
4. Kopiraj **Client ID** i postavi ga kao `Google:ClientId` na API-ju. Frontend ga sam preuzima s `GET /api/auth/config` — ništa se ne mijenja u Angular kodu.
5. Ako je OAuth consent screen u "Testing" modu, dodaj test korisnike ili ga objavi ("Publish app").

Postojeći korisnik koji se prijavi Googleom s istim (verificiranim) emailom automatski se povezuje na svoj postojeći račun. Korisnik kreiran preko Googlea može kasnije postaviti lozinku u profilu (kartica "Sigurnost").

## Baza i migracije

Migracije se **automatski primjenjuju pri pokretanju API-ja** (`Database.Migrate()` u `Program.cs`).

Migracija `ModernizeSchemaAndAuth` proširuje shemu (ime/prezime/avatar korisnika, adresa/grad/poštanski broj/telefon u profilu, refresh tokeni, snimak naziva proizvoda u stavkama narudžbe, indeksi i check constrainti). Prije primjene ona čisti postojeće podatke (duplikati u korpi/favoritima/zalihama, negativne zalihe) i prenosi stari `FullName` iz profila u ime/prezime korisnika.

> **Prije prvog deploya napravi backup ili Neon branch baze** — migracija mijenja produkcijsku shemu.

Ručno:

```powershell
dotnet ef database update
dotnet ef migrations script --idempotent -o migration.sql   # pregled SQL-a bez primjene
```

## Pokretanje

```powershell
dotnet run
dotnet test ..\carolijaAPI.Tests
```

Health check: `GET /health`.

## Frontend

Frontend po defaultu gađa `https://carolija.onrender.com`. Za lokalni API, u konzoli preglednika:

```js
localStorage.setItem('carolija.api', 'https://localhost:7xxx'); location.reload();
```

(`localStorage.removeItem('carolija.api')` vraća na produkciju.)
