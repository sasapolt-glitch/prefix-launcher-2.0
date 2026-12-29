using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace PrefixLauncher.Services;

/// Переводы. Ключ — русский текст из интерфейса; если перевода нет, остаётся русский.
public static class Loc
{
    public static readonly (string Code, string Name)[] Languages = { ("ru", "Русский"), ("en", "English"), ("uk", "Українська") };
    static readonly Dictionary<string, (string En, string Uk)> D = Build();

    public static string T(string ru)
    {
        var lang = AppSettings.Current.Language;
        if (lang == "ru" || string.IsNullOrEmpty(ru)) return ru;
        if (D.TryGetValue(ru, out var v)) return lang == "uk" ? v.Uk : v.En;
        // строки вида «Текст: значение» переводим по началу
        var i = ru.IndexOf(": ", StringComparison.Ordinal);
        if (i > 0 && D.TryGetValue(ru[..(i + 2)], out var p)) return (lang == "uk" ? p.Uk : p.En) + ru[(i + 2)..];
        return ru;
    }

    /// Переводит готовый элемент на экране. Привязанные (Binding) тексты не трогаем.
    public static void Translate(DependencyObject o)
    {
        if (AppSettings.Current.Language == "ru") return;
        if (o is TextBlock tb && !BindingOperations.IsDataBound(tb, TextBlock.TextProperty) && tb.Inlines.Count <= 1)
        {
            var t = T(tb.Text);
            if (t != tb.Text) tb.Text = t;
        }
        if (o is ContentControl cc && cc.Content is string s && !BindingOperations.IsDataBound(cc, ContentControl.ContentProperty))
        {
            var t = T(s);
            if (t != s) cc.Content = t;
        }
        if (o is FrameworkElement fe && fe.ToolTip is string tip)
        {
            var t = T(tip);
            if (t != tip) fe.ToolTip = t;
        }
    }

    static Dictionary<string, (string, string)> Build()
    {
        var d = new Dictionary<string, (string, string)>();
        foreach (var line in Table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var p = line.Split('|');
            if (p.Length == 3) d[p[0].Replace('~', ' ')] = (p[1].Replace('~', ' '), p[2].Replace('~', ' '));
        }
        return d;
    }

    // русский|English|Українська   (~ означает пробел в конце строки)
    const string Table = """
Играть|Play|Грати
Моды|Mods|Моди
Скины|Skins|Скіни
Друзья|Friends|Друзі
Уведомления|Alerts|Сповіщення
Новости|News|Новини
Настройки|Settings|Налаштування
Профиль|Profile|Профіль
Внешний вид|Appearance|Вигляд
Папка с игрой|Game folder|Тека гри
Свернуть|Minimize|Згорнути
Выход|Exit|Вихід
Сборки|Modpacks|Збірки
Ресурспаки|Resource packs|Ресурспаки
Шейдеры|Shaders|Шейдери
Найти|Search|Знайти
Скачать|Download|Завантажити
Удалить|Delete|Видалити
Загрузка...|Loading...|Завантаження...
Установлен ✓|Installed ✓|Встановлено ✓
Установлена ✓|Installed ✓|Встановлено ✓
Ничего не найдено|Nothing found|Нічого не знайдено
Ошибка: ~|Error: ~|Помилка: ~
Добавить|Add|Додати
+ Добавить|+ Add|+ Додати
Серверы|Servers|Сервери
Адрес|Address|Адреса
Название|Name|Назва
Сохранить|Save|Зберегти
Сохранено ✓|Saved ✓|Збережено ✓
Убрать|Remove|Прибрати
Принять|Accept|Прийняти
Отклонить|Decline|Відхилити
Копировать|Copy|Копіювати
Добавить в друзья|Add friend|Додати в друзі
Зайти|Join|Зайти
Войти|Sign in|Увійти
Зарегистрироваться|Register|Зареєструватися
Войти через Microsoft|Sign in with Microsoft|Увійти через Microsoft
Добавить офлайн-аккаунт|Add offline account|Додати офлайн-акаунт
Ник|Nickname|Нік
Пароль|Password|Пароль
Офлайн|Offline|Офлайн
Выбрать PNG-файл|Choose PNG file|Вибрати PNG-файл
Применить к аккаунту|Apply to account|Застосувати до акаунта
Модель рук|Arm model|Модель рук
Classic (толстые руки)|Classic (wide arms)|Classic (товсті руки)
Slim (тонкие руки)|Slim (thin arms)|Slim (тонкі руки)
Тяни мышью, чтобы вращать|Drag to rotate|Тягни мишею, щоб обертати
Спереди|Front|Спереду
Сзади|Back|Ззаду
Цвет акцента — меняется сразу во всём лаунчере|Accent color, applied instantly|Колір акценту, змінюється одразу
Открыть на minecraft.wiki|Open on minecraft.wiki|Відкрити на minecraft.wiki
Новости Minecraft|Minecraft news|Новини Minecraft
Оперативная память: ~|Memory (RAM): ~|Оперативна пам'ять: ~
Оптимизация игры|Game optimization|Оптимізація гри
Лимит FPS|FPS limit|Ліміт FPS
Оптимизация Minecraft|Minecraft optimization|Оптимізація Minecraft
Оптимизировать Minecraft|Optimize Minecraft|Оптимізувати Minecraft
Папка игры|Game folder|Тека гри
Prefix Visuals (встроенный мод)|Prefix Visuals (built-in mod)|Prefix Visuals (вбудований мод)
Обновления лаунчера|Launcher updates|Оновлення лаунчера
Проверить обновления|Check for updates|Перевірити оновлення
Проверять при запуске|Check on startup|Перевіряти під час запуску
Не проверять|Don't check|Не перевіряти
Версия лаунчера: ~|Launcher version: ~|Версія лаунчера: ~
Включена|On|Увімкнена
Выключена|Off|Вимкнена
Включён|On|Увімкнений
Выключен|Off|Вимкнений
Снять лимит (рекомендуется)|Remove limit (recommended)|Зняти ліміт (рекомендовано)
Не трогать|Leave as is|Не чіпати
Игра|Game|Гра
Оформление|Look|Оформлення
Обновления|Updates|Оновлення
Язык|Language|Мова
Расположение кнопок|Button layout|Розташування кнопок
Снизу (классика)|Bottom (classic)|Знизу (класика)
Сверху|Top|Зверху
Слева (боковая панель)|Left sidebar|Зліва (бічна панель)
Компактное|Compact|Компактне
Анимации|Animations|Анімації
Включены|On|Увімкнені
Выключены|Off|Вимкнені
Ключ CurseForge|CurseForge key|Ключ CurseForge
Перезапустить сейчас|Restart now|Перезапустити зараз
Язык изменится после перезапуска|The language changes after a restart|Мова зміниться після перезапуску
Доступно обновление|Update available|Доступне оновлення
Что нового|What's new|Що нового
Обновить|Update|Оновити
Позже|Later|Пізніше
Повторить|Retry|Повторити
Открыть страницу|Open page|Відкрити сторінку
Приветствую|Welcome|Вітаю
Игра запущена|Game is running|Гру запущено
Игра закрыта|Game closed|Гру закрито
Подготовка игры...|Preparing the game...|Підготовка гри...
Пока ничего нового|Nothing new yet|Поки нічого нового
Выйти из сборки|Leave modpack|Вийти зі збірки
Скинуть|Reset|Скинути
""";
}
