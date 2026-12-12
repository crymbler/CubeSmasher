using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using YG;

/// <summary>
/// Текст интерфейса из String Table "UI". Язык выбирает Unity Localization,
/// YG2LocaleBridge переключает его по YG2.lang.
///
/// Важно: если ключа нет в таблице, Unity Localization возвращает НЕ пустую строку,
/// а текст ошибки вида "No translation found for 'stat.speed' in UI". Раньше он
/// попадал прямо в интерфейс. Теперь такой ответ распознаётся и заменяется
/// запасным текстом из таблицы ниже.
/// </summary>
public static class UiText
{
    public const string Table = "UI";

    private const string MissingPrefix = "No translation found";

    /// <summary>
    /// Запасные тексты: ключ -> (ru, en, tr). Работают, пока ключа нет в String Table.
    /// Добавите ключ в таблицу - фолбэк перестанет использоваться.
    /// </summary>
    private static readonly System.Collections.Generic.Dictionary<string, (string ru, string en, string tr)> Fallback =
        new System.Collections.Generic.Dictionary<string, (string ru, string en, string tr)>
        {
            { "gar.select",        ("Выбрать", "Select", "Seç") },
            { "gar.selected",      ("Выбрано", "Selected", "Seçildi") },

            { "stat.damage",       ("Урон", "Damage", "Hasar") },
            { "stat.radius",       ("Радиус", "Radius", "Yarıçap") },
            { "stat.crit",         ("Шанс крита", "Crit chance", "Kritik şansı") },
            { "stat.crit_damage",  ("Сила крита", "Crit damage", "Kritik hasarı") },
            { "stat.speed",        ("Скорость", "Speed", "Hız") },
            { "stat.parts",        ("Детали", "Parts", "Parçalar") },
            { "stat.delay",        ("Задержка", "Delay", "Gecikme") },

            { "unit.sec",          ("с", "s", "sn") },
            { "unit.m",            ("м", "m", "m") },
            { "unit.percent",      ("%", "%", "%") },
            { "car.hatchback", ("Хэтчбек", "Hatchback", "Hatchback") },
            { "car.hatchback.desc", ("Маленькая машинка, с которой нужно начинать", "A small car to start with", "Başlamak için küçük bir araba") },
            { "car.sedan", ("Седан", "Sedan", "Sedan") },
            { "car.sedan.desc", ("Надёжный семейный седан", "A reliable family sedan", "Güvenilir aile sedanı") },
            { "car.minivan", ("Минивэн", "Minivan", "Minivan") },
            { "car.minivan.desc", ("Просторный минивэн", "A roomy minivan", "Geniş minivan") },
            { "car.sport", ("Спорткар", "Sports car", "Spor araba") },
            { "car.sport.desc", ("Быстрый спорткар", "A fast sports car", "Hızlı bir spor araba") },
            { "car.pickup", ("Пикап", "Pickup", "Pikap") },
            { "car.pickup.desc", ("Пикап с открытым кузовом", "A pickup with an open bed", "Açık kasalı pikap") },
            { "car.crossover", ("Кроссовер", "Crossover", "Crossover") },
            { "car.crossover.desc", ("Городской кроссовер", "A city crossover", "Şehir crossover aracı") },
            { "car.coupe", ("Купе", "Coupe", "Kupe") },
            { "car.coupe.desc", ("Двухдверное купе", "A two-door coupe", "İki kapılı kupe") },
            { "car.wagon", ("Универсал", "Wagon", "Station wagon") },
            { "car.wagon.desc", ("Универсал с большим багажником", "A wagon with a big trunk", "Geniş bagajlı station wagon") },
            { "car.suv", ("Внедорожник", "SUV", "SUV") },
            { "car.suv.desc", ("Внедорожник для любой дороги", "An SUV for any road", "Her yola uygun SUV") },
            { "car.cabrio", ("Кабриолет", "Convertible", "Kabriyole") },
            { "car.cabrio.desc", ("Кабриолет с откидным верхом", "A convertible with a folding roof", "Açılır tavanlı kabriyole") },
            { "car.van", ("Фургон", "Van", "Van") },
            { "car.van.desc", ("Грузовой фургон", "A cargo van", "Kargo van") },
            { "car.rally", ("Ралли-кар", "Rally car", "Ralli arabası") },
            { "car.rally.desc", ("Машина для ралли", "A rally car", "Ralli için araba") },
            { "car.muscle", ("Маслкар", "Muscle car", "Maslkar") },
            { "car.muscle.desc", ("Мощный маслкар", "A powerful muscle car", "Güçlü maslkar") },
            { "car.hothatch", ("Хот-хэтч", "Hot hatch", "Spor hatchback") },
            { "car.hothatch.desc", ("Компактный хот-хэтч с мощным мотором", "A compact hot hatch with a powerful engine", "Güçlü motorlu kompakt spor hatchback") },
            { "car.racer", ("Гоночный болид", "Race car", "Yarış arabası") },
            { "car.racer.desc", ("Гоночный болид", "A race car", "Yarış arabası") },
            { "car.hypercar", ("Гиперкар", "Hypercar", "Hiperkar") },
            { "car.hypercar.desc", ("Гиперкар с огромным двигателем", "A hypercar with a huge engine", "Dev motorlu hiperkar") },
            { "car.monster", ("Монстр-трак", "Monster truck", "Canavar kamyon") },
            { "car.monster.desc", ("Монстр-трак, который давит всё", "A monster truck that crushes everything", "Her şeyi ezen canavar kamyon") },
            { "shop.balance",      ("Баланс: {0}", "Balance: {0}", "Bakiye: {0}") },
        };

    /// <summary>
    /// Таблица, УЖЕ загруженная через LocalizationRefresher. Читаем строки прямо из неё.
    ///
    /// Почему не LocalizedString.GetLocalizedString(): внутри он вызывает
    /// AsyncOperationHandle.WaitForCompletion(), а на WebGL это бросает
    /// «WebGLPlayer does not support synchronous Addressable loading».
    /// Исключение улетало из LocalizedUiLabel.Refresh -> UIWiringInitializer.Initialize
    /// -> Bootstrapper.Awake, обрывало инициализацию, обработчики на кнопки не
    /// навешивались. В редакторе тот же код работает: там ждать синхронно можно.
    /// </summary>
    private static StringTable _table;

    /// <summary>Вызывается из LocalizationRefresher после асинхронной загрузки таблицы.</summary>
    public static void SetTable(StringTable table) => _table = table;

    /// <summary>
    /// Безопасное чтение поля LocalizedString. Возвращает false, если таблица ещё
    /// не загружена — вызывающий берёт свой текстовый фолбэк.
    /// LocalizedString.GetLocalizedString() здесь использовать НЕЛЬЗЯ: внутри он
    /// вызывает Addressables.WaitForCompletion(), а на WebGL это бросает
    /// «WebGLPlayer does not support synchronous Addressable loading».
    /// </summary>
    public static bool TryGet(LocalizedString localized, out string value)
    {
        value = null;
        if (localized == null || localized.IsEmpty || _table == null) return false;

        TableEntryReference reference = localized.TableEntryReference;

        // Ссылка на запись бывает по имени ключа или по id — ResolveKeyName умеет оба
        string key = reference.ResolveKeyName(_table.SharedData);
        if (string.IsNullOrEmpty(key)) key = reference;

        if (string.IsNullOrEmpty(key)) return false;

        StringTableEntry entry = _table.GetEntry(key);
        if (entry == null) return false;

        value = entry.LocalizedValue;
        return !string.IsNullOrEmpty(value) && !IsMissing(value);
    }

    public static string Get(string key, params object[] args)
    {
        if (string.IsNullOrEmpty(key)) return key;

        string text = null;

        if (_table != null)
        {
            StringTableEntry entry = _table.GetEntry(key);
            if (entry != null) text = entry.LocalizedValue;
        }

        // Пусто, вернулся сам ключ или Unity сказал "перевода нет" - берём фолбэк
        if (string.IsNullOrEmpty(text) || text == key || IsMissing(text))
            return FallbackText(key, args);

        if (args != null && args.Length > 0)
        {
            try { text = string.Format(text, args); }
            catch (System.FormatException) { }
        }

        return text;
    }

    /// <summary>Unity Localization сообщает об отсутствии перевода текстом, а не null.</summary>
    private static bool IsMissing(string text)
        => text.StartsWith(MissingPrefix, System.StringComparison.OrdinalIgnoreCase);

    private static string FallbackText(string key, object[] args)
    {
        if (!Fallback.TryGetValue(key, out var v)) return Humanize(key);

        string text = YG2.lang switch
        {
            "en" => v.en,
            "tr" => v.tr,
            _    => v.ru,
        };

        if (args != null && args.Length > 0)
        {
            try { text = string.Format(text, args); }
            catch (System.FormatException) { }
        }
        return text;
    }

    /// <summary>
    /// Ключа нет совсем (например, новый стат без перевода): показываем последний сегмент
    /// ключа с заглавной буквы - "stat.attack_speed" -> "Attack speed". Лучше, чем сырой ключ.
    /// </summary>
    private static string Humanize(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;

        int dot = key.LastIndexOf('.');
        string tail = dot >= 0 && dot < key.Length - 1 ? key.Substring(dot + 1) : key;
        tail = tail.Replace('_', ' ');

        return tail.Length > 0
            ? char.ToUpperInvariant(tail[0]) + tail.Substring(1)
            : key;
    }
}
