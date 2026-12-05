# Pijaca u Džepu

Aplikacija za poručivanje sa novosadskih pijaca. Kupci biraju robu sa tezgi i preuzimaju je sami
ili je dobijaju na adresu preko kurira. Prodavci vode ponudu i porudžbine, kuriri dostave, a
administrator nalog prodavaca, kurira i izveštaje.

Radi kao web aplikacija i kao Android aplikacija (Capacitor). Produkcija: <https://pijacaudzepu.onrender.com>.

## Funkcije

**Kupac** (nalog nije obavezan)
- Katalog sa filterima (pijaca, prodavac, grupa), pretragom bez kvačica (polje čitljivo i na uskim telefonima) i sortiranjem; kod sortiranja po ceni bira se jedinica mere
- Grupe proizvoda: voće, povrće, začinsko bilje, mahunarke, pečurke, mlečni proizvodi, jaja, meso, med i pčelinji proizvodi, zimnica, suvo voće i orašasti plodovi, kolači, kućna hemija, ostalo
- Kupac prvo bira pijacu (aplikacija je pamti); jedna porudžbina je sa jedne pijace, pa roba sa druge pijace ne može u istu korpu – aplikacija nudi „Zadrži korpu” ili „Isprazni korpu i dodaj”
- Korpa sa robom više prodavaca iste pijace; svaki prodavac dobija svoj deo porudžbine; uz stavku jedinica i iznos, a broj na korpi je broj stavki
- Rezervacija (preuzimanje na tezgi) ili dostava kurirom
- Registracija traži telefon i adresu (sprat i stan opciono); upisuju se sami u korpu, a menjaju se u „Moj nalog”
- Praćenje porudžbine bez naloga (link, opciono e-mail), statusi uživo
- Savremen izgled: topla svetla podloga, bele kartice sa mekom senkom, zaglavlje sa prelivom zelene iz logoa, svetle oznake grupa; sitne animacije (kartice se blago pojave, na računaru se podignu pod mišem, dugmad se „utisnu”, srce „poskoči”) koje se gase kad je u sistemu isključeno pokretanje
- Kartice proizvoda u istom redu su jednake visine, a cena i „Dodaj” su uvek poravnati na dnu (i kad neki proizvod nema ocenu ili ima duži naziv)
- Na početnoj kratko „Kako radi”; „Dodaj” odmah dodaje 1; − i + menjaju za pola kilograma ili litra (komadi, veze i pakovanja idu po jedan), a kartica pokazuje koliko je u korpi; dostava kurirom se plaća jednom po porudžbini (pijaci), bez obzira na broj tezgi
- Pretraga razume jedninu i sitne greške („jabuka” nalazi „Jabuke”); filter nudi samo grupe i tezge u kojima ima robe
- Korpa: prodavac, pijaca i tezga uz svaku stavku, ukupno sa dostavom, šta još treba upisati; posle poručivanja „Hvala!” i ukupan iznos cele kupovine
- Detalji porudžbine: gde se preuzima (pijaca, tezga, adresa, „Kako da stignem”) i „Pozovi prodavca”
- Registracija sa opcionim e-mailom (i u „Moj nalog”), uz dobrodošlicu; gostujuće porudžbine sa tog telefona prelaze na nalog
- Moje porudžbine i van menija: ikonica gore desno pored korpe sa crvenim brojem porudžbina u toku (menja se uživo i „poskoči” kad stigne promena); odbijena ili nedostavljena porudžbina je cela crvena u spisku, precrtana, sa razlogom prodavca ili kurira
- Tok porudžbine korak po korak, sa vremenom: poručeno → prodavac potvrdio → dodeljen kurir → kurir preuzeo robu → dostavljeno (rezervacija: rezervisano → potvrđeno → spremno → preuzeto)
- Omiljeni proizvodi – srce na slici (i bez naloga), filter „Omiljeni” i „Obavesti me kad bude dostupno”
- Ocena prodavca i kurira posle preuzimanja; prosečna ocena prodavca na karticama proizvoda
- „Poruči ponovo” – stavke prethodne porudžbine u korpu
- Jezici: srpski, engleski, ruski – i poruke o greškama sa servera stižu na izabranom jeziku; iznosi u srpskom formatu („1.200 din”), ispravna množina („2 stavke”)
- Pristupačnost: dozvoljeno uvećavanje, vidljiv fokus tastature, natpisi na dugmadima za čitače ekrana
- Obavezna polja u svim formama imaju crvenu zvezdicu (*) uz naziv
- Font Inter (ugrađen u aplikaciju, radi i bez mreže), čitljive veličine teksta (najmanje 12 px), dugmad bez velikih slova
- Bezbednost (krug 5. 12. 2026., `docs/testiranje/2026-12-05-bezbednost.md`): token prestaje da važi posle promene lozinke ili gašenja naloga, ograničenja broja porudžbina, zahteva, veličine i e-mailova, zaštita od ogromnih slika, bezbednosna zaglavlja (CSP), zaštita izvoza za Excel, prodavac ne menja sam tezgu
- Na računaru su „Porudžbine” i „Korpa” u gornjem desnom uglu (korpa krajnje desno), na telefonu ikonice gore desno
- „Moje porudžbine” u dva taba: „U toku” (današnje porudžbine: broj, status, „Prati porudžbinu”) i „Istorija” (od ranijih dana, prvo „Nisu završene”, pa „Završene”); svaka završena porudžbina ima „Obriši”, a u zaglavlju je „Obriši sve završene” (kupcu se više ne prikazuje, prodavcu i izveštajima ostaje); potvrda posle porudžbine kaže broj porudžbine
- Posle kruga testiranja agentima (4. 12. 2026., `docs/testiranje/2026-12-04-agenti.md`): bolji kontrast, dugmad u dijalozima i na karticama najmanje 44 px, prodavac potvrđuje jednim dodirom a najhitnija porudžbina je na vrhu, kurir vidi stavke, težinu i iznos pre prihvatanja i ima gotove razloge za „Nije dostavljeno”, kuriri ne dobijaju porudžbine starije od 24 h (`Orders__CourierOfferHours`), brojevi i gotovi razlozi na jeziku kupca
- Brzina: server sažima odgovore (Brotli/gzip, 3–6 puta manje podataka), fajlovi aplikacije se keširaju godinu dana (posle deploy-a stiže nova verzija odmah, jer se index.html uvek proverava), slike u listama se učitavaju tek kad dođu na ekran
- Animacije: slika proizvoda „uleti“ u korpu koja se zadrma, a posle porudžbine kvačica i konfete
- Sajt može da se instalira kao aplikacija (i na iPhone-u: Safari → Podeli → „Dodaj na početni ekran”); link poslat na WhatsApp/Viber prikazuje logo i opis
- Zvanični logo (zeleni krug sa tezgom na telefonu) je u meniju, na prijavi i ikonica instalirane aplikacije; ekran pri pokretanju i favicon su iz istog loga; verzija aplikacije piše u „Moj nalog”; u Android aplikaciji meni ima „Zatvori aplikaciju” (ostaje se prijavljen, obaveštenja o porudžbinama stižu i dalje); dok se spisak učitava, prikazuju se sive kartice umesto spinera

**Prodavac**
- Proizvodi: cena, jedinica, grupa, klasa, slika, dostupnost; dupli dodir na „Sačuvaj” ne pravi duplikat (fotografija sa telefona se smanjuje već u aplikaciji i odmah se vidi na formi; ako slanje slike ne uspe, forma to jasno kaže)
- Porudžbine i van menija: ikonica gore desno na svim stranicama prodavca, sa crvenim brojem porudžbina na čekanju (raste odmah kad stigne nova i „poskoči”)
- Porudžbine u tabovima „Aktivne” i „Završene” (završene, odbijene, otkazane), po stranama; zvono dok ima porudžbina na čekanju
- Posle prijave prodavac stiže na porudžbine; telefon kupca se poziva dodirom
- Rok za odgovor: na kartici piše „Odgovorite do …” (kupac vidi „Prodavac odgovara do …”); porudžbina bez odgovora za 15 minuta sama se odbija (kupac dobija razlog, roba se vraća na stanje), a posle 10 minuta stiže opomena prodavcu i poruka kupcu („Prodavac još nije potvrdio. Čekamo još 5 min, pa … Pozovite prodavca: 06…”, sa dugmetom „Pozovi”)
- Potvrdi / odbij (gotovi razlozi jednim dodirom ili svoj tekst; kupac razlog dobija i e-mailom) / spremno (jedan dodir) / kupac preuzeo (uz potvrdu)
- Lokacija tezge na mapi (može da se isključi, `Features__StallLocation=false`): u „Moj profil” prodavac na tezgi pritisne „Ovde sam” (GPS telefona) ili dodirne mapu na mesto tezge; neprecizan GPS se ne čuva sam, nego čeka da prodavac dodirne tačno mesto. Tačku na mapi grada i pijace (OpenStreetMap, podloga sa latiničnim nazivima, menja se sa `Maps__TileUrl`) vide kurir do preuzimanja robe („Tezga na mapi”, „Do tezge”, ruta po koordinatama preko tezgi koje još nisu preuzete) i kupac dok mu je rezervacija otvorena (detalj porudžbine i /prati); kad prodavac pomeri tačku, vide je odmah. Na telefonu se mapa pomera sa dva prsta, a jednim se skroluje stranica. Tačka mora biti do 1,5 km od centra pijace, koji administrator upisuje u „Pijace” („Centar na mapi”, mora biti u Srbiji)
- Radno vreme po danima, neradni dani i pauza („privremeno ne primam porudžbine”, važi odmah); „Samo danas”: „Danas ne radim” i „Danas zatvaram u …” bez menjanja nedeljnog rasporeda; van radnog vremena kupac vidi kad se tezga otvara i ne može da poruči
- Količina na stanju (opciono): porudžbine je umanjuju, na nuli proizvod izlazi iz ponude
- Brza izmena cene i stanja na listi proizvoda (dugme „Cena”, nazvana polja); proizvod van ponude je posivljen
- Pregled dana: šta treba spremiti (samo prihvaćeno, zbir po proizvodu), šta još čeka vaš odgovor, šta je pri kraju, današnji promet
- Prodavac ne vidi kupčev deo aplikacije (ponudu, korpu) i ne može da poručuje

**Kurir**
- Smena; zvono za nove dostave dok ih ne prihvati ili odbije
- Dostavu dobija tek kada je prodavac potvrdi, a kod korpe sa više tezgi tek kada odgovore svi prodavci (odbijene otpadaju, ostale idu dalje), pa ne kreće na pola rute; prihvati (prvi dobija dostavu, od tada je njegova) ili odbij (sklanja se samo njemu)
- Preuzeo sam robu (kupac vidi da je roba kod kurira) → isporučeno, ili „Nije dostavljeno” uz obavezan razlog (vide ga kupac, prodavac i administrator; stanje se vraća); tabovi „Moje” (dostave u toku) i „Završene” (po stranama)
- Porudžbina od više tezgi iste korpe: grupisano, ide samo jednom kuriru („Prihvati sve” ili „Odbij turu”), ruta sa svim tezgama u Google mapama (za bicikl), ukupno za naplatu i „Isporučeno – cela tura”
- „Odbij” se može vratiti dugmetom „Vrati”; „Preuzeo sam robu” traži potvrdu
- Dnevni obračun: naplaćeno od kupaca, koliko se predaje kom prodavcu (tezga, telefon, kvačica „Predato”), zarada i roba koju treba vratiti na tezgu
- Kurir ne vidi kupčev deo aplikacije i ne može da poručuje

**Administrator**
- Pijace, tezge, prodavci (pozivnice e-mailom), korisnici (pretraga, po stranama), kuriri
- Tehnička podrška (pitanja sa sajta)
- Izveštaji: porudžbine, kupci, kuriri (gde i koliko su vozili), prodavci (promet, odbijanja i razlozi, vreme odgovora, ocena) i najprodavaniji proizvodi – za izabrani period ili sve; svaka tabela se izvozi u Excel
- Upozorenje kada porudžbina predugo čeka prodavca (10 min, posle 15 se sama odbija) ili kurira (20 min); prodavcu ponovo zazvoni
- Otvorene porudžbine (najstarije prve): porudžbinu koja je slučajno ostala otvorena administrator završava jednim dugmetom; ostaje trag „Zatvorio administrator … · datum” koji vide prodavac, kurir i kupac
- Podaci (`/admin-data`): veličina baze i najveće tabele, porudžbine po mesecu i procena rasta, poslednja čišćenja i dugme „Pokreni čišćenje sada”. Server svake noći sam briše ono što više ne treba (istekli linkovi, stara odbijanja kurira, neaktivni telefoni, rešeni zahtevi za podršku…), posle 12 meseci iz završenih porudžbina briše lične podatke (ime gosta, telefon, adresu, e-poštu, napomenu; iznosi i stavke ostaju), a uz privatni R2 bucket posle 24 meseca seli stare porudžbine u arhivu po mesecima i u bazi ostavlja zbir meseca. Rokovi: env `Retention__*` (PODESAVANJA.md, odeljak 11)
- Nedeljni šifrovani backup baze na GitHub-u (`.github/workflows/backup.yml`, čuva se 90 dana; PODESAVANJA.md, odeljak 9a)

**Nalog (sve uloge)**
- „Zaboravili ste lozinku?” – link za novu lozinku na e-mail (važi 2 sata, jednom)
- Moj nalog: telefon i adresa za dostavu, promena lozinke i brisanje naloga (porudžbine ostaju prodavcima bez ličnih podataka)
- Administrator može postaviti privremenu lozinku korisniku bez e-maila

**Bezbednost**
- Dok aplikacija nije u produkciji, web stranica može da se zaključa lozinkom (`SiteLock__User`/`SiteLock__Password` na Render-u, standardni prozor pregledača); Android aplikacija i API rade bez nje
- Lozinke najmanje 8 znakova; posle 10 pogrešnih pokušaja prijava se zaključava na 15 minuta, ali samo sa uređaja/adrese sa koje su stigli (napadač ne može da zaključa tuđi nalog)
- Ograničen broj pokušaja prijave po IP adresi
- U produkciji nema test naloga; admin lozinka iz `ADMIN_PASSWORD`

## Tehnologije
- **API:** ASP.NET Core 8, EF Core + PostgreSQL (Neon), ASP.NET Identity + JWT, SignalR, Firebase Cloud Messaging, MailKit (Brevo), Cloudflare R2 za slike
- **Klijent:** Ionic 8 + Angular 20, Capacitor 8 (Android)
- **Hosting:** Render (Docker); API servira i web klijent

## Pokretanje lokalno
Potreban je PostgreSQL na `localhost:5432` (podešavanje u `appsettings.json`), .NET 8 SDK i Node.js.

```
cd PijacaUDzepu.API/PijacaUDzepu.API
dotnet run                    # http://localhost:5000, Swagger na /swagger; migracije i test podaci se prave sami

cd PijacaUDzepu.Client
npm ci --legacy-peer-deps
npm start                     # http://localhost:4200 (ili: npx ng serve --port 8100)
```

Test nalozi (lokalno u Development režimu, a na Render-u samo uz `DEMO_ACCOUNTS=true` – bez nje javljaju „Nalog je onemogućen”): `admin`/`admin1234`, `kupac`/`kupac1234`,
`kurir1`/`kurir1234`, `marko`/`vendor1234` (i ostali prodavci sa istom lozinkom).

Android: `npm run build:android`, pa `npm run open:android` (Android Studio).

## Testovi
```
cd PijacaUDzepu.API
dotnet test PijacaUDzepu.API.Tests     # pokreće ceo API nad posebnom bazom PijacaUDzepu_Test (lokalni Postgres)

cd PijacaUDzepu.Client
npx ng test --watch=false              # testovi klijenta (Vitest): količine, množina, prevodi, mapa, obaveštenja
npm run lint                           # mora biti bez ijedne greške
```
E2E testovi glavnih tokova u pravom pregledaču (Playwright, `e2e/`): gost rezerviše, kupac poruči kurira do isporuke
(prodavac potvrdi, kurir prihvati, preuzme i isporuči), prodavac odbije sa razlogom, prijava i zaboravljena lozinka,
„Ovde sam” prodavca i mapa kod kupca, administrator zatvara porudžbinu:
```
cd e2e
npm ci && npx playwright install chromium
npx playwright test                    # sam pokreće API i klijent (ili koristi one koji već rade)
```
GitHub Actions (`.github/workflows/ci.yml`) pri svakom push-u na Linuxu pokreće API testove nad Postgres-om, lint,
testove i build klijenta, E2E testove i pravi Docker sliku kakvu objavljuje Render.
Pokrivaju: podelu korpe po prodavcima i iznose, „prvi kurir dobija porudžbinu”, stanje (bez prodaje preko stanja),
zatvorenu tezgu, obavezan razlog odbijanja, izveštaje, lozinke, zaključavanje, zaboravljenu lozinku, obavezne telefon i adresu pri registraciji, sliku proizvoda bez ekstenzije u imenu, razdvajanje aktivnih i završenih porudžbina, zabranu kupovine prodavcima i kuririma, nalaze iz testiranja agentima (`docs/testiranje/`), zatvaranje zaostale porudžbine od strane administratora, tok dostave (kurir tek posle potvrde prodavca, a kod više tezgi tek kada odgovore sve), automatsko odbijanje porudžbine bez odgovora, odbijanje korpe sa dve pijace, „nije dostavljeno” sa razlogom, brisanje naloga i održavanje baze (čišćenje, anonimizacija, arhiva, strana „Podaci”) i kompresiju i keširanje.

## Praćenje grešaka
Ako je na serveru podešen `SENTRY_DSN`, greške iz produkcije stižu u Sentry (sa detaljima, bez ličnih podataka).

## Dokumentacija
- [`CLAUDE.md`](CLAUDE.md) – arhitektura, pravila i komande za razvoj
- [`PODESAVANJA.md`](PODESAVANJA.md) – šta treba podesiti u produkciji (env varijable, Firebase, Brevo, R2…)
- [`docs/uputstvo/`](docs/uputstvo/) – korisničko uputstvo (PowerPoint) za kupce, prodavce i kurire, pravi se iz koda

Fotografije demo proizvoda: izvori, autori i licence su u [docs/slike-proizvoda.md](docs/slike-proizvoda.md).
