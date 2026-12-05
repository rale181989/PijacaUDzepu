namespace PijacaUDzepu.API.Helpers;

// Poruke koje API vraća korisniku (greške i potvrde) na jeziku aplikacije. Klijent šalje izabrani jezik u
// Accept-Language (sr/en/ru), LanguageMiddleware ga postavlja za ceo zahtev. Ključ je srpska poruka, pa kod
// ostaje čitljiv: throw new InvalidOperationException(L.T("Porudžbina nije pronađena.")).
// Poruka koje nema u rečniku ostaje na srpskom (test LocalizationTests proverava da su sve L.T poruke prevedene).
public static class L
{
    private static readonly AsyncLocal<string?> Current = new();

    public static string Lang
    {
        get => Current.Value ?? "sr";
        set => Current.Value = value;
    }

    // "en-US,en;q=0.9" -> "en"; nepodržan ili prazan jezik -> "sr"
    public static string FromHeader(string? acceptLanguage)
    {
        var first = (acceptLanguage ?? "").Split(',')[0].Split(';')[0].Trim();
        var code = first.Split('-')[0].ToLowerInvariant();
        return code is "en" or "ru" ? code : "sr";
    }

    public static bool Has(string sr) => Translations.ContainsKey(sr);

    public static string T(string sr, params object?[] args)
    {
        var template = Lang != "sr" && Translations.TryGetValue(sr, out var t) ? (Lang == "en" ? t.En : t.Ru) : sr;
        return args.Length == 0 ? template : string.Format(template, args);
    }

    public static readonly IReadOnlyDictionary<string, (string En, string Ru)> Translations = new Dictionary<string, (string, string)>
    {
        // Opšte
        ["Došlo je do greške. Pokušajte ponovo."] = ("Something went wrong. Please try again.", "Произошла ошибка. Попробуйте ещё раз."),
        ["Previše pokušaja. Sačekajte malo pa pokušajte ponovo."] = ("Too many attempts. Please wait a moment and try again.", "Слишком много попыток. Подождите немного и попробуйте снова."),
        ["Fajl je prazan."] = ("The file is empty.", "Файл пустой."),
        ["Maksimalna veličina fajla je 5MB."] = ("The maximum file size is 5 MB.", "Максимальный размер файла — 5 МБ."),
        ["Dozvoljeni formati: jpg, jpeg, png, webp."] = ("Allowed formats: jpg, jpeg, png, webp.", "Допустимые форматы: jpg, jpeg, png, webp."),
        ["Neispravan format slike."] = ("Invalid image format.", "Неверный формат изображения."),
        ["Početni datum mora biti pre krajnjeg."] = ("The start date must be before the end date.", "Начальная дата должна быть раньше конечной."),
        ["Stanje za ovu jedinicu mora biti ceo broj."] = ("Stock for this unit must be a whole number.", "Остаток для этой единицы должен быть целым числом."),
        ["Porudžbina još nije završena, pa ne može da se obriše."] = ("The order is not finished yet, so it cannot be deleted.", "Заказ ещё не завершён, поэтому его нельзя удалить."),
        ["Ova lozinka je previše česta. Izaberite drugu."] = ("This password is too common. Choose another one.", "Этот пароль слишком распространён. Выберите другой."),
        ["Korpa može imati najviše 100 stavki."] = ("The cart can have at most 100 items.", "В корзине может быть не более 100 позиций."),
        ["Zahtev je prevelik ili neispravan."] = ("The request is too large or invalid.", "Запрос слишком большой или некорректный."),
        ["Sa ovim brojem telefona već čekaju {0} porudžbine. Sačekajte odgovor prodavca pa poručite ponovo."] = ("{0} orders with this phone number are already waiting. Wait for the vendor's answer, then order again.", "С этим номером телефона уже ожидают {0} заказа. Дождитесь ответа продавца и закажите снова."),
        ["Slika je prevelika. Najviše 30 megapiksela."] = ("The image is too large. At most 30 megapixels.", "Изображение слишком большое. Не более 30 мегапикселей."),
        ["Tezga nije na izabranoj pijaci."] = ("The stall is not at the selected market.", "Прилавок не на выбранном рынке."),
        ["Tezga je već dodeljena drugom prodavcu."] = ("The stall already belongs to another vendor.", "Прилавок уже закреплён за другим продавцом."),
        ["Korpa je prazna."] = ("The cart is empty.", "Корзина пуста."),
        ["Čišćenje baze je već u toku."] = ("Database cleanup is already running.", "Очистка базы данных уже выполняется."),

        // Nalozi i prijava
        ["Pogrešno korisničko ime ili lozinka."] = ("Wrong username or password.", "Неверное имя пользователя или пароль."),
        ["Nalog je onemogućen. Obratite se administratoru."] = ("This account is disabled. Please contact the administrator.", "Аккаунт отключён. Обратитесь к администратору."),
        ["Previše pogrešnih pokušaja. Nalog je privremeno zaključan, pokušajte ponovo za 15 minuta."] = ("Too many wrong attempts. The account is temporarily locked, try again in 15 minutes.", "Слишком много неудачных попыток. Аккаунт временно заблокирован, попробуйте через 15 минут."),
        ["Korisničko ime je zauzeto."] = ("This username is already taken.", "Это имя пользователя уже занято."),
        ["Korisnik nije pronađen."] = ("User not found.", "Пользователь не найден."),
        ["Aktivna pozivnica za ovog prodavca već postoji."] = ("An active invitation for this vendor already exists.", "Активное приглашение для этого продавца уже существует."),
        ["Pozivnica nije validna ili je istekla."] = ("The invitation is invalid or has expired.", "Приглашение недействительно или истекло."),
        ["Pozivnica poslata."] = ("Invitation sent.", "Приглашение отправлено."),
        ["Link je istekao ili je već iskorišćen. Zatražite novi."] = ("The link has expired or has already been used. Please request a new one.", "Ссылка истекла или уже использована. Запросите новую."),
        ["Pogrešna lozinka."] = ("Wrong password.", "Неверный пароль."),
        ["Pogrešna trenutna lozinka."] = ("The current password is wrong.", "Текущий пароль неверный."),
        ["Lozinka promenjena."] = ("Password changed.", "Пароль изменён."),
        ["Ako nalog postoji i ima e-mail adresu, poslali smo link za novu lozinku."] = ("If the account exists and has an email address, we have sent a link to set a new password.", "Если аккаунт существует и у него есть e-mail, мы отправили ссылку для нового пароля."),
        ["Lozinka je promenjena. Možete se prijaviti."] = ("Your password has been changed. You can log in now.", "Пароль изменён. Теперь вы можете войти."),
        ["Nalog je obrisan."] = ("The account has been deleted.", "Аккаунт удалён."),
        ["Ovo je jedini administratorski nalog i ne može se obrisati."] = ("This is the only administrator account and cannot be deleted.", "Это единственный аккаунт администратора, его нельзя удалить."),
        ["Imate porudžbine u toku. Nalog možete obrisati kada budu završene."] = ("You have orders in progress. You can delete the account once they are finished.", "У вас есть активные заказы. Аккаунт можно удалить после их завершения."),
        ["Imate dostave u toku. Nalog možete obrisati kada ih završite."] = ("You have deliveries in progress. You can delete the account once you finish them.", "У вас есть активные доставки. Аккаунт можно удалить после их завершения."),
        ["Unesite broj telefona."] = ("Enter your phone number.", "Введите номер телефона."),
        ["Unesite adresu."] = ("Enter your address.", "Введите адрес."),
        ["Lozinka mora imati najmanje 8 znakova."] = ("The password must be at least 8 characters long.", "Пароль должен содержать не менее 8 символов."),
        ["Lozinka mora imati najmanje {0} znakova."] = ("The password must be at least {0} characters long.", "Пароль должен содержать не менее {0} символов."),
        ["Lozinka mora imati bar jedno malo slovo."] = ("The password must contain at least one lowercase letter.", "Пароль должен содержать хотя бы одну строчную букву."),
        ["Trenutna lozinka nije ispravna."] = ("The current password is wrong.", "Текущий пароль неверный."),
        ["Korisničko ime sme da sadrži samo slova, brojeve i znakove - . _ @ +"] = ("The username may contain only letters, digits and the characters - . _ @ +", "Имя пользователя может содержать только буквы, цифры и символы - . _ @ +"),

        // Pijace, prodavci, proizvodi
        ["Pijaca nije pronađena"] = ("Market not found.", "Рынок не найден."),
        ["Tezga nije pronađena"] = ("Stall not found.", "Прилавок не найден."),
        ["Prodavac nije pronađen."] = ("Vendor not found.", "Продавец не найден."),
        ["Niste dodeljeni prodavcu."] = ("You are not assigned to a vendor.", "Вы не привязаны к продавцу."),
        ["Kurir nije pronađen."] = ("Courier not found.", "Курьер не найден."),
        ["Proizvod nije pronađen."] = ("Product not found.", "Товар не найден."),
        ["Proizvod je već dostupan."] = ("The product is already available.", "Товар уже доступен."),
        ["Pitanje nije pronađeno."] = ("Request not found.", "Обращение не найдено."),
        ["Radno vreme nije ispravno: početak mora biti pre kraja (npr. 07:00 – 14:00)."] = ("Invalid opening hours: the start must be before the end (e.g. 07:00 – 14:00).", "Неверные часы работы: начало должно быть раньше конца (например, 07:00 – 14:00)."),

        // Radno vreme tezge (VendorAvailability.ClosedMessage)
        ["{0} trenutno ne prima porudžbine."] = ("{0} is not taking orders at the moment.", "{0} сейчас не принимает заказы."),
        ["{0} trenutno ne radi."] = ("{0} is not working at the moment.", "{0} сейчас не работает."),
        ["{0} danas ne radi – otvara se {1}."] = ("{0} is closed today – opens {1}.", "{0} сегодня не работает – открывается {1}."),
        ["{0} je sada zatvoren(a) – otvara se {1} u {2}."] = ("{0} is closed now – opens {1} at {2}.", "{0} сейчас закрыт(а) – открывается {1} в {2}."),
        ["{0} je sada zatvoren(a)."] = ("{0} is closed now.", "{0} сейчас закрыт(а)."),
        ["danas"] = ("today", "сегодня"),
        ["sutra"] = ("tomorrow", "завтра"),
        ["u ponedeljak"] = ("on Monday", "в понедельник"),
        ["u utorak"] = ("on Tuesday", "во вторник"),
        ["u sredu"] = ("on Wednesday", "в среду"),
        ["u četvrtak"] = ("on Thursday", "в четверг"),
        ["u petak"] = ("on Friday", "в пятницу"),
        ["u subotu"] = ("on Saturday", "в субботу"),
        ["u nedelju"] = ("on Sunday", "в воскресенье"),

        // Porudžbine
        ["Za dostavu kurirom unesite adresu."] = ("Enter an address for courier delivery.", "Для доставки курьером укажите адрес."),
        ["Jedna porudžbina može biti samo sa jedne pijace (zbog dostave i preuzimanja). Uklonite iz korpe robu sa druge pijace: {0}."] =
            ("One order can come from one market only (because of delivery and pickup). Remove the goods from the other market from your cart: {0}.",
             "Один заказ может быть только с одного рынка (из-за доставки и самовывоза). Уберите из корзины товары с другого рынка: {0}."),
        ["Sledeći proizvodi nisu dostupni: {0}"] = ("These products are not available: {0}", "Следующие товары недоступны: {0}"),
        ["Proizvodi sa ID {0} nisu pronađeni."] = ("Products with ID {0} were not found.", "Товары с ID {0} не найдены."),
        ["{0}: na stanju je još samo {1}."] = ("{0}: only {1} left in stock.", "{0}: в наличии осталось только {1}."),
        ["{0}: nema više na stanju."] = ("{0}: out of stock.", "{0}: больше нет в наличии."),
        ["Porudžbina nije pronađena."] = ("Order not found.", "Заказ не найден."),
        ["Porudžbina je već zatvorena."] = ("The order is already closed.", "Заказ уже закрыт."),
        ["Već imate proizvod sa nazivom „{0}”."] = ("You already have a product named \"{0}\".", "У вас уже есть товар с названием «{0}»."),
        ["Radno vreme nije ispravno: dan ili vreme ne postoji (vreme kao 07:00)."] = ("The opening hours are not valid: the day or time does not exist (time as 07:00).", "Часы работы указаны неверно: такого дня или времени нет (время как 07:00)."),
        ["Vreme zatvaranja nije ispravno (npr. 14:00)."] = ("The closing time is not valid (e.g. 14:00).", "Время закрытия указано неверно (например, 14:00)."),
        ["Napomena može imati najviše 500 znakova."] = ("The note can have at most 500 characters.", "Примечание может содержать не более 500 символов."),
        ["Unesite ispravan broj telefona."] = ("Enter a valid phone number.", "Введите правильный номер телефона."),
        ["Adresa može imati najviše 200 znakova."] = ("The address can have at most 200 characters.", "Адрес может содержать не более 200 символов."),
        ["Unesite ime."] = ("Enter your name.", "Введите имя."),
        ["Ime može imati najviše 100 znakova."] = ("The name can have at most 100 characters.", "Имя может содержать не более 100 символов."),
        ["Unesite ispravan e-mail."] = ("Enter a valid e-mail address.", "Введите правильный e-mail."),
        ["Lokacija nije ispravna."] = ("The location is not valid.", "Местоположение указано неверно."),
        ["Pijaca {0} još nema centar na mapi. Javite se administratoru."] = ("{0} has no centre on the map yet. Please contact the administrator.", "У рынка {0} ещё нет центра на карте. Обратитесь к администратору."),
        ["Upišite obe koordinate centra pijace (npr. 45.2529, 19.8371)."] = ("Enter both coordinates of the market centre (e.g. 45.2529, 19.8371).", "Укажите обе координаты центра рынка (например, 45.2529, 19.8371)."),
        ["Centar pijace mora biti u Srbiji (npr. 45.2529, 19.8371). Proverite da širina i dužina nisu zamenjene."] = ("The market centre must be in Serbia (e.g. 45.2529, 19.8371). Check that latitude and longitude are not swapped.", "Центр рынка должен быть в Сербии (например, 45.2529, 19.8371). Проверьте, не перепутаны ли широта и долгота."),
        ["Lokacija tezge je isključena."] = ("Stall location is turned off.", "Местоположение прилавка отключено."),
        ["Tačka je predaleko od pijace {0}. Postavite je kada ste na tezgi ili je pomerite na mapi."] = ("The point is too far from {0}. Set it while you are at your stall or move it on the map.", "Точка слишком далеко от рынка {0}. Установите её, находясь у прилавка, или передвиньте на карте."),
        ["Količina mora biti između 0,01 i 1000."] = ("The quantity must be between 0.01 and 1000.", "Количество должно быть от 0,01 до 1000."),
        ["Korisničko ime može imati najviše 50 znakova."] = ("The username can have at most 50 characters.", "Имя пользователя может содержать не более 50 символов."),
        ["Ime može imati najviše 50 znakova."] = ("The first name can have at most 50 characters.", "Имя может содержать не более 50 символов."),
        ["Prezime može imati najviše 50 znakova."] = ("The last name can have at most 50 characters.", "Фамилия может содержать не более 50 символов."),
        ["Naziv proizvoda može imati najviše 100 znakova."] = ("The product name can have at most 100 characters.", "Название товара может содержать не более 100 символов."),
        ["Ovaj e-mail već koristi drugi nalog."] = ("This e-mail is already used by another account.", "Этот e-mail уже используется другим аккаунтом."),
        ["{0}: količina mora biti ceo broj."] = ("{0}: the quantity must be a whole number.", "{0}: количество должно быть целым числом."),
        ["Cena za {0} je promenjena: sada je {1} din. Proverite korpu i poručite ponovo."] = ("The price of {0} has changed: it is now {1} din. Check your cart and order again.", "Цена на {0} изменилась: теперь {1} дин. Проверьте корзину и закажите снова."),
        ["Iznos porudžbine je prevelik. Za velike količine javite se prodavcu."] = ("The order amount is too large. For large quantities contact the vendor.", "Сумма заказа слишком велика. Для больших объёмов свяжитесь с продавцом."),
        ["Proverite unete podatke."] = ("Check the data you entered.", "Проверьте введённые данные."),
        ["Prodavci i kuriri ne mogu da poručuju robu. Odjavite se ili koristite kupčev nalog."] = ("Vendors and couriers cannot order goods. Log out or use a customer account.", "Продавцы и курьеры не могут заказывать товар. Выйдите из аккаунта или используйте аккаунт покупателя."),
        ["Upišite razlog zašto porudžbina nije dostavljena."] = ("Enter the reason why the order was not delivered.", "Укажите причину, по которой заказ не доставлен."),
        ["Nedostavljanje možete prijaviti tek nakon što preuzmete robu."] = ("You can report a failed delivery only after picking up the goods.", "Сообщить о недоставке можно только после получения товара."),
        ["Upišite razlog odbijanja – kupac će ga dobiti."] = ("Enter the reason for rejecting – the customer will receive it.", "Укажите причину отказа – покупатель её получит."),
        ["Ovu porudžbinu dostavlja kurir i on je završava kada je isporuči."] = ("A courier delivers this order and completes it on delivery.", "Этот заказ доставляет курьер, он и завершает его после доставки."),
        ["Samo porudžbine na čekanju mogu biti otkazane."] = ("Only pending orders can be cancelled.", "Отменить можно только ожидающие заказы."),
        ["Otkazivanje porudžbina trenutno nije moguće. Javite se prodavcu."] = ("Orders cannot be cancelled at the moment. Please contact the vendor.", "Отмена заказов сейчас недоступна. Свяжитесь с продавцом."),
        ["Porudžbinu možete oceniti kada je preuzmete."] = ("You can rate the order once you have received it.", "Оценить заказ можно после его получения."),
        ["Porudžbina je već ocenjena."] = ("This order has already been rated.", "Этот заказ уже оценён."),
        ["Link za praćenje nije ispravan."] = ("The tracking link is not valid.", "Ссылка для отслеживания недействительна."),
        ["Link za praćenje nije ispravan ili je istekao."] = ("The tracking link is not valid or has expired.", "Ссылка для отслеживания недействительна или истекла."),
        ["Nije moguć prelaz statusa iz '{0}' u '{1}'."] = ("The status cannot change from '{0}' to '{1}'.", "Нельзя изменить статус с '{0}' на '{1}'."),
        ["na čekanju"] = ("pending", "в ожидании"),
        ["potvrđena"] = ("confirmed", "подтверждён"),
        ["odbijena"] = ("rejected", "отклонён"),
        ["spremna"] = ("ready", "готов"),
        ["u dostavi"] = ("in delivery", "в доставке"),
        ["završena"] = ("completed", "завершён"),
        ["otkazana"] = ("cancelled", "отменён"),
        ["nije dostavljena"] = ("not delivered", "не доставлен"),

        // Kuriri
        ["Uključite smenu da biste prihvatali porudžbine."] = ("Start your shift to accept orders.", "Начните смену, чтобы принимать заказы."),
        ["Ovu porudžbinu kupac preuzima sam na tezgi."] = ("The customer picks this order up at the stall.", "Этот заказ покупатель забирает сам у прилавка."),
        ["Porudžbina još nije spremna za kurira: čeka se odgovor prodavaca."] = ("The order is not ready for a courier yet: waiting for the vendors to answer.", "Заказ ещё не готов для курьера: ждём ответа продавцов."),
        ["Isti proizvod je više puta u porudžbini. Osvežite korpu i poručite ponovo."] = ("The same product appears more than once in the order. Refresh the cart and order again.", "Один и тот же товар указан в заказе несколько раз. Обновите корзину и закажите снова."),
        ["Porudžbinu je već preuzeo drugi kurir ili više nije dostupna."] = ("Another courier has already taken this order or it is no longer available.", "Этот заказ уже взял другой курьер или он больше недоступен."),
        ["Ove porudžbine su već preuzete ili više nisu dostupne."] = ("These orders have already been taken or are no longer available.", "Эти заказы уже взяты или больше недоступны."),
        ["Robu možete preuzeti tek kada prodavac potvrdi porudžbinu."] = ("You can pick up the goods only after the vendor confirms the order.", "Забрать товар можно только после подтверждения заказа продавцом."),
        ["Isporuku možete potvrditi tek nakon što preuzmete robu."] = ("You can confirm delivery only after picking up the goods.", "Подтвердить доставку можно только после получения товара."),
    };
}
