# Bezbednosni krug – 5. decembar 2026. (white hat i otpornost na zloupotrebu)

Dva AI agenta su proverila bezbednost, samo na lokalnoj kopiji (http://localhost:5000 i :4200, lokalni Postgres;
produkcija, Neon, Firebase, Brevo i ostali spoljni servisi nisu dirani):

- **White hat** (ID-jevi SW) – revizija iznutra: ceo `git log --all -p` (tajne u javnom repozitorijumu), JWT i prijava,
  prava pristupa na svakom endpointu i u SignalR-u, upload slika, injekcije (SQL, HTML u e-mailu, CSV/Excel), lozinke,
  podešavanja za produkciju, zavisnosti (`npm audit`, `dotnet list package --vulnerable`), Android, CI. Oko 150 zahteva.
- **Otpornost na zloupotrebu** (SO) – zatrpavanje zahtevima, spam porudžbina i formi, veliki i skupi zahtevi, SignalR veze,
  pozadinski poslovi i e-mail pod opterećenjem, zaštita servera. Merenja kratka i ograničena (najviše 15 zahteva u nizu,
  10 istovremenih); server je sve vreme radio.

U javnoj istoriji git-a nema pravih tajni (u istoriji su samo šabloni `YOUR…` i ključevi označeni „samo za testove”).

Ispravke su urađene 5. 12. 2026. Testovi: `SecurityRoundTests` (API) i `csv.spec.ts` (klijent); produkcijski build je
proveren u pregledaču sa pravim CSP zaglavljem (bez ijedne CSP greške).

## White hat

| ID | Ozbiljnost | Nalaz | Status |
|---|---|---|---|
| SW1 | visoko | JWT (30 dana) važi i posle promene lozinke, gašenja, zaključavanja i brisanja naloga. | ✅ Ispravljeno (5. 12. 2026.) – token nosi `SecurityStamp` naloga, a `OnTokenValidated` (`Services/TokenRevocation.cs`) pri svakom zahtevu i SignalR vezi proverava da nalog postoji, da je aktivan, nezaključan i sa istim otiskom (keš 30 s, briše se odmah pri promeni lozinke, gašenju i brisanju). Promena lozinke vraća nov token (ovaj uređaj ostaje prijavljen). Tokeni izdati pre ove zaštite ne važe – svako se jednom ponovo prijavi. Testovi. |
| SW2 | visoko (prihvaćen rizik) | Demo faza: `admin/admin1234` i test nalozi rade na živom API-ju (lozinka sajta štiti samo web stranice). | ➖ Na vlasniku: `ADMIN_PASSWORD` postaviti odmah, ne tek pri prelasku u produkciju (PODESAVANJA.md, odeljak 0). Kad je postavljen, server menja `admin1234`, a SW1 poništava sve ranije admin tokene. |
| SW3 | srednje | Slika malog fajla, a ogromnih dimenzija dekodira se u više GB memorije (pad servera). | ✅ Ispravljeno (5. 12. 2026.) – dimenzije se čitaju iz zaglavlja pre dekodiranja (najviše 30 MP), JPEG se dekodira odmah umanjen; upload ima limit 6 MB pre čitanja tela. Test sa PNG 20000×20000. |
| SW4 | srednje | Prodavac sam sebi menja pijacu i tezgu, i na tuđu tezgu. | ✅ Ispravljeno (5. 12. 2026.) – `PUT /api/vendors/my-vendor` ne menja pijacu ni tezgu (to radi administrator); admin izmena proverava da je tezga na pijaci i slobodna. U profilu prodavca polja su zaključana uz napomenu. |
| SW5 | srednje | Gostujuće porudžbine bez ograničenja broja. | ✅ Ispravljeno (5. 12. 2026.) – vidi SO1. |
| SW6 | srednje | Formula u imenu gosta (`=HYPERLINK(...)`) izvrši se u Excelu pri izvozu izveštaja. | ✅ Ispravljeno (5. 12. 2026.) – `csvCell` stavlja apostrof ispred teksta koji počinje sa `= + - @`, tab ili CR. Test. |
| SW7 | nisko | Po vremenu odgovora prijave vidi se koji nalozi postoje. | ✅ Ispravljeno (5. 12. 2026.) – i za nepostojeći nalog se proverava lažni hash, pa odgovor traje isto. |
| SW8 | nisko | Zaštita od pogađanja samo po IP adresi; česte lozinke prolaze. | ✅ Ispravljeno (5. 12. 2026.) – posle 20 pogrešnih lozinki za isti nalog (sa bilo koje adrese) svaka sledeća prijava čeka 2 s (nalog se ne zaključava, da napadač ne bi zaključao tuđi); lista čestih lozinki (`CommonPasswordValidator`). Test. |
| SW9 | nisko | Poverenje u `X-Forwarded-For`. | ➖ Ispravno iza Render-a (uzima se poslednja adresa, koju dodaje Render). Upozorenje u PODESAVANJA.md: ako se ispred Render-a doda još jedan proxy (npr. Cloudflare za domen), `RequestIp` treba prilagoditi. |
| SW10 | nisko | Nema bezbednosnih zaglavlja. | ✅ Ispravljeno (5. 12. 2026.) – `SecurityHeadersMiddleware`: CSP (skripte samo sa našeg domena), `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy`, `Permissions-Policy`, HSTS van Development-a, bez `Server: Kestrel`. Angular `inlineCritical` isključen (inače CSP blokira `onload` za CSS). Test i provera produkcijskog builda. |
| SW11 | nisko | Šifrovani backup je artifact javnog repozitorijuma. | ✅ Ispravljeno (5. 12. 2026.) – PODESAVANJA 9a traži lozinku od bar 24 nasumična znaka; privatno skladište (R2) kad se aktivira. |
| SW12 | nisko | Nepostojeće `/hubs/*` i `/Resources/*` mogu da vrate stranicu aplikacije mimo lozinke sajta. | ✅ Ispravljeno (5. 12. 2026.) – 404 kao za `/api`. Test. |
| SW13 | nisko | Android: `allowBackup`, cleartext i mixed content, izbor servera. | ✅ `allowBackup="false"` (5. 12. 2026.). ➖ Cleartext, mixed content i izbor servera ostaju (potrebni za probu na lokalnoj mreži); u PODESAVANJA.md zabeleženo da se pred objavu na Play prodavnici isključe. |
| SW14 | nisko | Ko ima prosleđen link može preuzeti gostujuću porudžbinu i videti pun telefon i adresu. | ✅ Ispravljeno (5. 12. 2026.) – preuzimaju se samo porudžbine sa istim telefonom kao nalog (poslednjih 9 cifara). Test. |
| SW15 | info | Ranjivi paketi (npm `@angular/common`, `ws`; NuGet `System.Security.Cryptography.Pkcs`). | ✅ Ispravljeno (5. 12. 2026.) – `npm audit fix` (produkcija: 0 propusta), MailKit 4.18.2 i Pkcs 10.0.15 (NuGet: 0). ➖ Dev alati imaju propuste koji traže `--force` (samo build mašina). |
| SW16 | info | Token obrisanog naloga daje 500; CI bez `permissions`; nema `.dockerignore`; kontejner kao root; e-mail adrese u logovima. | ✅ Ispravljeno (5. 12. 2026.) – 401 (SW1), `permissions: contents: read`, `.dockerignore`, `USER app`, e-mail adrese u logovima reda za e-mail skrivene (`ma***@gmail.com`). |

## Otpornost na zloupotrebu

| ID | Ozbiljnost | Nalaz | Status |
|---|---|---|---|
| SO1 | kritično | Gostujuće porudžbine bez ograničenja: skripta zauzima svu robu i pali zvono prodavcima (oko 60 u sekundi). | ✅ Ispravljeno (5. 12. 2026.) – politika `orders`: 10 porudžbina u minuti po IP adresi (gost i kupac); najviše 3 korpe na čekanju po broju telefona (`Orders:MaxPendingPerPhone`, u Development-u isključeno). Testovi. |
| SO2 | visoko | `OrderWatchdog` bez granice: masovni spam zaglavi krug i automatsko odbijanje. | ✅ Ispravljeno (5. 12. 2026.) – najviše 100 porudžbina po krugu (najstarije prve), adminu jedno zbirno obaveštenje po krugu. |
| SO3 | visoko | Kestrel prima 30 MB; liste bez gornje granice (memorija). | ✅ Ispravljeno (5. 12. 2026.) – telo najviše 1 MB (413 već po `Content-Length`), upload 6 MB, korpa najviše 100 stavki, liste id-jeva najviše 500. Test. |
| SO4 | visoko | E-mailovi bez reda i ograničenja (spam na tuđe adrese, Brevo kvota). | ✅ Ispravljeno (5. 12. 2026.) – `EmailQueue`: jedan radnik, red do 500, najviše 5 poruka na sat po primaocu (podrška: po pošiljaocu). |
| SO5 | srednje | Nema globalnog ograničenja za API. | ✅ Ispravljeno (5. 12. 2026.) – 600 zahteva u minuti po IP adresi za `/api` (više kupaca iza iste mobilne mreže ima rezervu). |
| SO6 | srednje | Prevelik zahtev daje 500 i troši Sentry kvotu. | ✅ Ispravljeno (5. 12. 2026.) – 413/400 sa porukom, bez prijave u Sentry. Test. |
| SO7 | srednje | Pool i timeout-i ka Neon-u nisu podešeni. | ✅ Ispravljeno (5. 12. 2026.) – najviše 40 veza, čekanje 10 s, upit najviše 30 s (osim ako `DATABASE_URL` kaže drugačije); PODESAVANJA preporučuje Neon pooler host. |
| SO8 | srednje | Anonimne SignalR veze i pretplate bez ograničenja. | ✅ Ispravljeno (5. 12. 2026.) – pregovor o vezi 30 u minuti po IP adresi, najviše 10 pretplata po vezi, poruka najviše 8 KB, Kestrel najviše 2000 WebSocket veza. |
| SO9 | srednje | Greška za nepostojeće proizvode vraća 1 MB. | ✅ Ispravljeno (5. 12. 2026.) – najviše 5 brojeva u poruci (i najviše 100 stavki). |
| SO10 | nisko | Neograničen broj push tokena po nalogu. | ✅ Ispravljeno (5. 12. 2026.) – najviše 10 po nalogu (brišu se najduže neaktivni), token najviše 512 znakova. |
| SO11 | nisko | Pretraga: `%` i `_` kao džokeri, bez granice dužine. | ✅ Ispravljeno (5. 12. 2026.) – traže se kao obični znaci, pretraga najviše 100 znakova. Test. ➖ Trigram indeks kad katalog naraste. |
| SO12 | nisko | Izveštaji bez datuma čitaju celu bazu. | ➖ Prihvaćeno: samo SuperAdmin (uz SW1 ukradeni token prestaje da važi); održavanje baze (arhiva) drži bazu malom. |
| SO13 | nisko | Upload slike dekodira celu sliku. | ✅ Ispravljeno (5. 12. 2026.) – vidi SW3. |
| SO14 | nisko | Kompresija velikih odgovora. | ✅ Rešeno kroz SO9 i SO3 (nema više ogromnih odgovora). |

## Ostaje za kasnije (otvoreno, svesno odloženo)

| ID | Šta | Kada i ko |
|---|---|---|
| SW2 | `ADMIN_PASSWORD` na Render-u – dok nije postavljen, `admin/admin1234` radi na živom API-ju. | Vlasnik, **odmah** (PODESAVANJA.md, odeljak 0). |
| SW9 | Ograničenja broja zahteva gledaju poslednju adresu iz `X-Forwarded-For` (dodaje je Render). Ako se ispred Render-a doda još jedan proxy (npr. Cloudflare za sopstveni domen), svi korisnici bi delili jednu adresu. | 🤖 Prilagoditi `Helpers/RequestIp` kad se doda proxy (PODESAVANJA.md, 0a). |
| SW11 | Šifrovani backup je artifact javnog repozitorijuma; štiti ga samo lozinka (najmanje 24 nasumična znaka). | Seliti backup u privatni R2 bucket kad se R2 aktivira (PODESAVANJA.md, 9a i 11). |
| SW13 | APK dozvoljava nešifrovan HTTP i mixed content, a na ekranu za prijavu se bira server (potrebno za probu na lokalnoj mreži). | 🤖 Isključiti u release APK-u pred objavu na Google Play (PODESAVANJA.md, 0a). |
| SW15 | Alati za razvoj (build mašina, ne produkcija) imaju poznate propuste koje `npm audit fix` ne rešava bez `--force` (veće verzije). | Ažurirati Angular/alate pri sledećoj većoj nadogradnji i ponovo pokrenuti `npm audit`. |
| SO7 | Server drži najviše 40 veza ka bazi; Neon „pooled” adresa podnosi više korisnika. | Vlasnik: `DATABASE_URL` sa hostom `-pooler` (PODESAVANJA.md, 12). |
| SO11 | Pretraga čita celu tabelu proizvoda (nema trigram indeksa). | 🤖 `pg_trgm` GIN indeks kad katalog pređe nekoliko hiljada proizvoda. |
| SO12 | Izveštaji bez datuma čitaju celu bazu (samo SuperAdmin). | Prihvaćeno; po potrebi podrazumevani period od 90 dana. |

## Provereno i ispravno (iz izveštaja agenata)

- Nema pravih tajni u istoriji git-a; `google-services.json`, keystore i `demo.json` nikad nisu ušli.
- Prava pristupa (tuđe porudžbine, proizvodi, admin endpointi), SignalR grupe iz baze, kod za praćenje 144 bita.
- Zaboravljena lozinka (256 bita, SHA-256, 2 h, jednokratno), pozivnice, admin reset (CSPRNG), brisanje naloga.
- Swagger samo u Development-u, bez stack trace-a u produkciji, Sentry bez ličnih podataka, demo nalozi zaključani bez `DEMO_ACCOUNTS`.
- Ograničenja prijave (10/min) i podrške (5/10 min), honeypot, paging (`take` ≤ 100), dužine polja, Kestrel limit zaglavlja i URL-a.
