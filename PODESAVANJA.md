# Podešavanja koja treba aktivirati

Spisak stvari koje aplikacija podržava, ali ne rade dok se ne podese.
Kad nešto završiš, štikliraj ga ovde (`[x]`).

Env varijable na Render-u se podešavaju u **Render Dashboard → servis → Environment**,
a posle izmene treba pokrenuti **Manual Deploy** (ili sačekati sledeći deploy).
U nazivima env varijabli dvostruka donja crta `__` znači „pod-podešavanje”
(npr. `Email__SmtpUser` = `Email:SmtpUser` iz `appsettings.json`).

---

## Mapa servisa – šta je šta

Aplikacija koristi nekoliko spoljnih servisa. Svaki ima svoj nalog; ovde je pregled, a detalji su u odeljcima ispod.

| Servis | Čemu služi | Stanje (24. 11. 2026.) | Za komercijalni rad |
|---|---|---|---|
| **GitHub** | kod i automatska provera (CI: testovi pri svakom push-u) | ✅ radi | – |
| **Render** | server (API) i web verzija aplikacije | ✅ radi, besplatni plan (uspava se posle neaktivnosti) | plaćeni plan, da se ne uspava i ne briše disk (odeljak 2) |
| **Neon** | baza podataka (Postgres), `DATABASE_URL` | ✅ radi | proveriti backup i plan (odeljak 9) |
| **Firebase** | zvono i obaveštenja na telefonu kad je aplikacija zatvorena | ⚠️ ključ upisan bez `{ }` na početku i kraju – push ne radi; napraviti nov ključ i zalepiti ceo fajl (odeljak 3) | isto |
| **Cloudflare R2** | trajno čuvanje slika proizvoda | ⏸ odloženo – do tada slike dodate preko aplikacije nestanu pri deploy-u/restartu | obavezno (odeljak 7) |
| **Brevo** | e-mail (pozivnice, zaboravljena lozinka, odbijena porudžbina) | ⏸ nije podešeno | obavezno (odeljak 1) |
| **Sentry** | prijava grešaka sa servera | ⏸ nije podešeno | preporučeno (odeljak 8) |
| **Google Play** | objava Android aplikacije | ⏸ APK se deli ručno (debug) | ključ za potpis + nalog (odeljak 4c) |
| **OpenStreetMap / OSM.de** | mapa tezgi | ✅ radi, bez naloga | kod većeg saobraćaja servis sa ključem (odeljak 4b) |

Tajne vrednosti (ključevi, lozinke) se upisuju samo na Render (Environment) ili lokalno – nikad u git i nikad u poruke.
Ako ključ izađe, napravi nov i stari obriši.

---

## 0. Trenutno: DEMO faza

Aplikacija je za sada demo: test nalozi i demo prodavci/proizvodi ostaju, admin može da ostane sa `admin1234`.
Na Render-u je za to potrebna **samo jedna** varijabla:

- [x] `DEMO_ACCOUNTS` = `true` dodat na Render (pre sledećeg deploy-a)

Bez nje server u produkciji **zaključava** test naloge koji imaju poznate lozinke (kupac, kurir1/2, marko… –
`kupac1234`, `kurir1234`, `vendor1234`) i prijava na njih javlja „Nalog je onemogućen”. Admin se ne zaključava.

Kako se dodaje: Render → servis → **Environment** → **Add Environment Variable** → Key `DEMO_ACCOUNTS`,
Value `true` → **Save Changes** (Render sam restartuje servis). Pri pokretanju server otključa test naloge.
Provera: u Render **Logs** posle restarta stoji `Test nalozi: uključeni (DEMO_ACCOUNTS=true)`;
ako piše `zaključani (DEMO_ACCOUNTS=nije postavljen)`, varijabla nije sačuvana na pravom servisu.
Prihvata se i `True`, `1`, `yes`, `da`.

### Privremena lozinka za web stranicu (dok aplikacija nije u produkciji)

Da ne može svako da otvori sajt, pregledač pre ulaska traži korisničko ime i lozinku (standardni prozor pregledača).
Na Render-u → Environment dodaj:

- [ ] `SiteLock__User` = korisničko ime (npr. `admin`)
- [ ] `SiteLock__Password` = lozinka (samo na Render-u – nikad u kod ni u poruke)

Bez obe varijable sajt je otvoren kao ranije; za otključavanje ih samo obriši. Zaključana je samo web stranica:
Android aplikacija (APK), API, obaveštenja i slike rade bez ove lozinke, a podatke i dalje čuva prijava u aplikaciji.
Pregledač zapamti lozinku do zatvaranja; linkovi iz e-maila (praćenje, nova lozinka) takođe traže ovu lozinku.
Pri prelasku u produkciju (odeljak 0a) obe varijable se brišu.

`ADMIN_PASSWORD` u demo fazi nije obavezan. Bez njega admin radi sa `admin1234`, a u Render logu pri svakom
pokretanju stoji upozorenje – to je očekivano dok traje demo. Imaj na umu da je `admin1234` zapisan u README-u,
pa ko zna adresu aplikacije može da uđe kao admin; u demo podacima nema ničeg pravog, pa to sada nije problem.

Ostala zaštita radi i u demo fazi: lozinke najmanje 8 znakova, posle 10 pogrešnih pokušaja nalog je zaključan
15 minuta, najviše 10 pokušaja prijave u minuti sa jedne IP adrese.

---

## 0a. Prelazak u produkciju – kada javiš „ide u produkciju”

Redom, pre nego što aplikaciju dobiju pravi kupci i prodavci. Stavke označene sa 🤖 radi Claude u kodu
(javi mu kad kreće), ostalo se podešava na Render-u i u spoljnim servisima.

**Nalozi i demo podaci**
- [ ] `ADMIN_PASSWORD` na Render-u = jaka lozinka (najmanje 8 znakova, bar jedno malo slovo).
      Pri pokretanju server zameni `admin1234` ovom lozinkom; posle se prijavljuješ njom.
- [ ] **Obriši** `DEMO_ACCOUNTS` sa Render-a. Test nalozi se pri pokretanju sami zaključaju.
- [ ] **Obriši** `SiteLock__User` i `SiteLock__Password` sa Render-a, da sajt bude otvoren kupcima.
- [ ] 🤖 Uklanjanje demo prodavaca, tezgi, proizvoda i test porudžbina iz baze (četiri pijace ostaju).
      Uradi backup/granu baze na Neon-u pre toga (odeljak 9).
- [ ] 🤖 Iz README-a izbaciti demo lozinke.
- [ ] Pravi prodavci: Admin → Prodavci → napravi prodavca i pošalji pozivnicu (traži e-mail, odeljak 1).
- [ ] Pravi kuriri: Admin → Korisnici → „Dodaj kurira”, sa pravim lozinkama.

**Obavezni servisi**
- [ ] E-mail (Brevo) – odeljak 1. Bez njega ne rade pozivnice, zaboravljena lozinka i e-mail o odbijenoj porudžbini.
- [ ] Slike u Cloudflare R2 – odeljak 7. Bez toga slike prodavaca nestaju pri svakom deploy-u.
- [ ] Backup baze (Neon) – odeljak 9.

**Preporučeno**
- [ ] Push obaveštenja (Firebase) – odeljak 3: `google-services.json` i `pushEnabled` su urađeni, ostaje `FIREBASE_CREDENTIALS_JSON` na Render-u.
- [ ] Praćenje grešaka (Sentry) – odeljak 8.
- [ ] Cena kurira – odeljak 4.

**Pravno i objava**
- [ ] Podaci o firmi u pravnim tekstovima – odeljak 5 (🤖 upisuje kad dobije podatke).
- [ ] 🤖 APK za objavu: bez `http://` (odeljak 6), potpisan ključem za Google Play.

**Provera posle deploy-a**
- [ ] Prijava kao `admin` novom lozinkom radi, a `admin1234` više ne.
- [ ] Prijava kao `kupac` / `kupac1234` javlja „Nalog je onemogućen”.
- [ ] Probna porudžbina od početka do kraja (kupac → prodavac → kurir), pa je otkaži/odbij.

---

## 1. Slanje e-mailova (Brevo) – VAŽNO

- [ ] Napravljen Brevo nalog
- [ ] Potvrđena adresa pošiljaoca
- [ ] Env varijable dodate na Render

**Bez ovoga ne rade:**
- ❌ pozivnice prodavcima (Admin → Prodavci → pozovi) – slanje pada sa greškom
- ❌ kopija pitanja za podršku na zivkovic_kac@live.com (pitanja i dalje stižu u admin panel „Podrška”)
- ❌ e-mail sa linkom za praćenje za goste (link se i dalje vidi na ekranu posle kupovine)
- ❌ „Zaboravili ste lozinku?” – link za novu lozinku ne stiže (administrator i dalje može da postavi privremenu lozinku u Admin → Korisnici → 🔑)
- ❌ e-mail kupcu sa razlogom kad prodavac odbije porudžbinu

Sve ostalo (porudžbine, kuriri, obaveštenja u aplikaciji) radi i bez toga.

### Uputstvo
1. Napravi besplatan nalog na <https://www.brevo.com> (besplatno do 300 e-mailova dnevno).
2. Idi na **Senders, Domains & Dedicated IPs → Senders** i dodaj/potvrdi adresu pošiljaoca.
   - Aplikacija podrazumevano šalje sa `noreply@pijacaudzepu.rs`. Ako taj domen još nije tvoj,
     potvrdi adresu koju imaš (npr. svoj Gmail ili adresu na svom domenu) i postavi je kao `Email__SenderEmail`.
   - Brevo odbija poruke od nepotvrđenog pošiljaoca.
3. Idi na **SMTP & API → SMTP**:
   - „Login” je vrednost za `Email__SmtpUser`
   - klikni **Generate a new SMTP key** – ključ je vrednost za `Email__SmtpPass` (vidi se samo jednom, sačuvaj ga)
4. Na Render-u dodaj:

   | Env varijabla | Vrednost |
   |---|---|
   | `Email__SmtpUser` | Login iz Brevo-a |
   | `Email__SmtpPass` | SMTP ključ iz Brevo-a |
   | `Email__SenderEmail` | potvrđena adresa pošiljaoca (samo ako nije `noreply@pijacaudzepu.rs`) |
   | `Support__Email` | adresa na koju stižu pitanja (podrazumevano `zivkovic_kac@live.com`, ne mora da se podešava) |

5. Proba: pošalji pitanje preko stranice „Tehnička podrška” i poruči nešto kao gost sa svojim e-mailom.
   Ako e-mail ne stigne, pogledaj Render logove – poruka `Email nije podešen` znači da varijable nisu učitane.

> Lokalno: iste vrednosti mogu da se upišu u `PijacaUDzepu.API/PijacaUDzepu.API/appsettings.json`
> pod `Email` (`SmtpUser`, `SmtpPass`). **Ne commit-uj ih u git.**

---

## 2. Objava backenda na Render

- [ ] Današnje izmene commit-ovane i push-ovane na `main`

Na Render-u trenutno radi stari kod: nema kurira, rezervacija, praćenja, podrške,
a **blokira mobilnu aplikaciju** (CORS). Dok se ne objavi, APK prikazuje prazan ekran.

---

## 3. Push obaveštenja na telefonu (Firebase)

- [x] Napravljen Firebase projekat sa Android aplikacijom `rs.pijacaudzepu.app` (projekat `pijacaudzepu`)
- [x] `google-services.json` dodat u `PijacaUDzepu.Client/android/app/` (samo lokalno: repozitorijum je javan, fajl je u `.gitignore`; na drugom računaru ga ponovo preuzmi iz Firebase-a)
- [x] `pushEnabled: true` u `PijacaUDzepu.Client/src/environments/environment.mobile.ts`
- [ ] Env varijabla `FIREBASE_CREDENTIALS_JSON` na Render-u (upisana 24. 11. bez `{ }` – zameniti novim ključem, ceo fajl)

Bez ovoga obaveštenja stižu samo dok je aplikacija otvorena.

> **Pažnja:** APK sa `pushEnabled: true` u pozadini prepušta zvono Androidu (push sa servera). Dok na Render-u
> nema `FIREBASE_CREDENTIALS_JSON`, telefon u pozadini ne zvoni uopšte – zato ova varijabla mora biti upisana.

### Uputstvo
1. <https://console.firebase.google.com> → **Add project**.
2. U projektu **Add app → Android**, package name: `rs.pijacaudzepu.app`.
3. Preuzmi `google-services.json` i stavi ga u `PijacaUDzepu.Client/android/app/`.
4. U `environment.mobile.ts` promeni `pushEnabled: false` u `pushEnabled: true`.
   **Ne uključuj pre koraka 3** – bez tog fajla aplikacija se ruši pri prijavi.
5. Firebase → **Project settings → Service accounts → Generate new private key**.
   Ceo sadržaj preuzetog JSON fajla (Notepad → Ctrl+A, Ctrl+C – **od `{` do `}`**) upiši na Render kao
   `FIREBASE_CREDENTIALS_JSON`. Provera: u Render → Logs posle pokretanja piše „Firebase push obaveštenja su uključena.”;
   ako piše „FIREBASE_CREDENTIALS_JSON nije ispravan”, ključ nije ceo. Ključ ne deli nikome (ni u porukama): ako izađe,
   napravi nov i stari obriši (Google Cloud → IAM & Admin → Service Accounts → Keys).
6. `npm run build:android` u `PijacaUDzepu.Client`, pa napravi novi APK.

---

## 4a. Upozorenje za porudžbine koje čekaju (opciono)

Server sam proverava svakog minuta i javlja adminu (obaveštenje u aplikaciji + push) kada porudžbina
čeka prodavca duže od 10 minuta ili kurira duže od 20 minuta; prodavcu tada ponovo zazvoni („Još 5 min,
pa se porudžbina sama otkazuje”). Porudžbinu na koju prodavac ne odgovori za 15 minuta server sam odbija
(kupac dobija razlog „Prodavac nije odgovorio na vreme”), a ostale porudžbine iz iste korpe idu kuriru.
Sama se odbijaju samo porudžbine iz poslednja 2 sata: posle nadogradnje stare zaboravljene porudžbine ne dobijaju
odbijanje i e-mail, nego ih administrator zatvara u „Otvorene porudžbine” (pre puštanja pogledajte tu listu).
Pragovi se menjaju na Render-u (bez novog APK-a):

| Env varijabla | Podrazumevano |
|---|---|
| `Alerts__PendingMinutes` | `10` |
| `Alerts__CourierMinutes` | `20` |
| `Orders__AutoRejectMinutes` | `15` (rok za odgovor prodavca; opomena mora biti kraća) |

---

## 4b. Lokacija tezge na mapi (proba)

Prodavac u „Moj profil” pritisne „Ovde sam” kada je na tezgi; tačku vide kurir i kupac koji je rezervisao robu.
Mapa je OpenStreetMap (besplatno, bez ključa i kartice).

- [ ] Proveriti centre pijaca u „Pijace” → izmeni → „Centar na mapi” (u Google mapama dugo držite prst na sredini
      pijace, na računaru desni klik → kopirajte koordinate, npr. `45.2529, 19.8371`). Četiri demo pijace imaju centre iz
      OpenStreetMap-a; pijaca bez centra ne prima tačke tezgi, a tačka tezge mora biti do 1,5 km od centra.
- [ ] Novi APK posle ove izmene (Android dozvola za lokaciju je u APK-u).
- Isključivanje bez novog koda i APK-a: na Render-u `Features__StallLocation` = `false` (mapa i dugme „Ovde sam”
  nestaju, sačuvane tačke ostaju u bazi i vraćaju se kad se ponovo uključi).
- Podloga mape je OSM.de (besplatno, nazivi ulica latinicom ili dvojezično; neke ulice u OSM podacima imaju samo
  ćirilicu). Menja se na Render-u bez novog APK-a: `Maps__TileUrl` (npr. `https://tile.openstreetmap.org/{z}/{x}/{y}.png`
  ili servis sa ključem kao MapTiler/Stadia Maps, za čistu latinicu i veći saobraćaj) i `Maps__Attribution`.
- Google Play: lokacija se koristi samo dok je aplikacija otvorena (ne u pozadini), pa nije potrebna posebna
  izjava za lokaciju u pozadini; u obrascu „Data safety” navesti „Približna/tačna lokacija – funkcionalnost aplikacije”.

---

## 4. Cena kurira

- [ ] Upisana dogovorena cena

Trenutno je **300 din** po porudžbini, tj. po pijaci (jednom za celu korpu, bez obzira na broj tezgi). Na Render-u:

| Env varijabla | Vrednost |
|---|---|
| `Delivery__CourierFee` | npr. `350` |

Aplikacija čita cenu sa servera, pa za ovo ne treba novi APK.

---

## 4c. Potpis APK-a za Google Play (jednom, pre objave)

Verzija se menja samo u `PijacaUDzepu.Client/package.json` („version”); Android i „Moj nalog” je čitaju odatle.

- [ ] Napraviti ključ (jednom, **čuvati zauvek** – bez njega nova verzija ne može da se objavi preko stare):
      `keytool -genkeypair -v -keystore pijaca-release.jks -alias pijaca -keyalg RSA -keysize 2048 -validity 10000`
      (keytool je u JDK-u: `C:\Users\<ime>\AppData\Local\Java\jdk-21…\bin`). Fajl `pijaca-release.jks` staviti u
      `PijacaUDzepu.Client/android/` i napraviti rezervnu kopiju van računara (npr. šifrovani USB).
- [ ] U `PijacaUDzepu.Client/android/keystore.properties` upisati (ovaj fajl i `.jks` nikad ne idu u git – već su u `.gitignore`):
      ```
      storeFile=pijaca-release.jks
      storePassword=…
      keyAlias=pijaca
      keyPassword=…
      ```
- Potpisan APK: `npm run apk:release` u `PijacaUDzepu.Client` → `android/app/build/outputs/apk/release/app-release.apk`.
  Za Google Play se obično pravi AAB: `cd android && gradlew bundleRelease`.

---

## 5. Podaci o firmi u pravnim tekstovima

- [ ] Popunjeni podaci

U `PijacaUDzepu.Client/src/app/legal/legal-content.ts`, objekat `LEGAL_INFO`:
naziv firme, adresa, PIB, matični broj, kontakt e-mail, telefon i **naziv kurirske službe**
(sada stoje kao `[...]`). Uslove korišćenja i politiku privatnosti bi pre objave trebalo da pogleda pravnik.
U politici privatnosti navedi i da korisnik može sam da obriše nalog (Moj nalog → Obriši nalog) i šta se tada
čuva (porudžbine bez ličnih podataka) – to traži i Google Play pri objavi.

---

## 6. Lokalni server u APK-u (testiranje na telefonu)

- [ ] Odlučeno kako

APK može da radi i sa API-jem na računaru (ekran za prijavu → „Server: Promeni” → `http://IP-računara:5000`),
ali Android 9+ blokira `http://`. Opcije:
1. **Dozvola samo u debug APK-u** (preporuka) – fajl `android/app/src/debug/AndroidManifest.xml`
   sa `android:usesCleartextTraffic="true"`; APK za objavu ostaje zaštićen.
2. HTTPS tunel do računara (Cloudflare Tunnel / ngrok) – bez izmena u Androidu.

Ako se izabere opcija 2, iz `PijacaUDzepu.Client/capacitor.config.ts` ukloniti `cleartext` i `allowMixedContent`.

---

## 7. Slike u Cloudflare R2 – VAŽNO pre produkcije

- [ ] Napravljen R2 bucket sa javnim pristupom
- [ ] Napravljen API token
- [ ] Env varijable dodate na Render

**Bez ovoga** slike koje prodavci ubace čuvaju se na disku Render servera, a taj disk se briše
pri svakom deploy-u i restartu – slike nestaju, a u bazi ostaju linkovi koji ne rade.
Lokalno (bez R2 varijabli) slike se i dalje čuvaju u `wwwroot/Resources/Images`.

### Uputstvo
1. <https://dash.cloudflare.com> → **R2 Object Storage** (besplatno do 10 GB, preuzimanje uvek besplatno;
   traži se kartica, ali se ne naplaćuje u okviru besplatnog limita).
2. **Create bucket**, npr. `pijacaudzepu-images`, lokacija Automatic (ili Eastern Europe).
3. U bucket-u **Settings → Public access**:
   - brzo rešenje: uključi **R2.dev subdomain** – dobijaš adresu tipa `https://pub-xxxx.r2.dev`
     (Cloudflare je ograničava, nije za veliki saobraćaj);
   - za produkciju: **Custom Domains → Connect domain**, npr. `slike.pijacaudzepu.rs`
     (domen mora biti na Cloudflare-u).
4. **R2 → Manage R2 API Tokens → Create API token**, dozvola **Object Read & Write**, samo za taj bucket.
   Zapiši **Access Key ID** i **Secret Access Key** (secret se vidi samo jednom).
   **Account ID** piše na glavnoj R2 stranici.
5. Na Render-u dodaj:

   | Env varijabla | Vrednost |
   |---|---|
   | `R2__AccountId` | Account ID |
   | `R2__AccessKeyId` | Access Key ID |
   | `R2__SecretAccessKey` | Secret Access Key |
   | `R2__Bucket` | `pijacaudzepu-images` |
   | `R2__PublicUrl` | javna adresa iz koraka 3, bez `/` na kraju |

   R2 se uključuje tek kad je svih pet podešeno; ako neka fali, ostaje lokalni disk.
6. Proba: kao prodavac promeni sliku proizvoda – u bucket-u treba da se pojavi fajl u `products/`,
   a slika treba da ostane i posle sledećeg deploy-a.

> Slike ubačene na Render pre ovoga su već izgubljene (ili će biti pri sledećem deploy-u) –
> prodavci treba da ih ponovo ubace. Seed slike (Unsplash) nisu pogođene.

---

## 8. Praćenje grešaka (Sentry) – preporučeno

- [ ] Napravljen Sentry projekat
- [ ] `SENTRY_DSN` dodat na Render

Bez ovoga greške iz produkcije vidiš samo u Render logovima (i to kratko). Sa Sentry-jem stižu na e-mail,
sa detaljima i brojem korisnika koje su pogodile.

1. <https://sentry.io> → besplatan nalog (Developer plan) → **Create Project** → platforma **ASP.NET Core**.
2. Kopiraj **DSN** (izgleda kao `https://…@o….ingest.sentry.io/…`).
3. Na Render-u dodaj `SENTRY_DSN` = taj DSN i pokreni deploy.
4. U Sentry-ju podesi **Alerts** (npr. e-mail za svaku novu grešku).

---

## 9. Backup baze (Neon) – proveri jednom

- [ ] Proveren period čuvanja istorije (point-in-time restore) na Neon planu
- [ ] Probno vraćanje urađeno

1. Neon konzola → projekat → **Settings → Storage / History retention**: vidi koliko dana unazad može da se vrati baza
   (besplatan plan ima kratak period – za prave porudžbine preporučen je plaćeni plan sa dužim).
2. Probaj vraćanje bez rizika: **Branches → Create branch** od stanja „pre sat vremena” i pogledaj podatke u njoj.
   Glavna baza se ne dira; posle obriši probnu granu.
3. Zapiši gde je uputstvo, da u hitnom slučaju ne tražiš.

---

## 10. Sopstveni domen (kada pređeš sa onrender.com)

- [ ] Domen povezan na Render (Render → Settings → Custom Domains)

Posle povezivanja 🤖 menja adresu na tri mesta, pa novi deploy i novi APK:
- `PijacaUDzepu.Client/src/index.html` – `og:image` (slika koja se vidi kad se link pošalje na WhatsApp/Viber);
- `PijacaUDzepu.Client/src/app/services/api-server.ts` – podrazumevani server mobilne aplikacije;
- `FrontendUrl` / `FrontendUrls` na API-ju (linkovi u e-mailovima i CORS).
