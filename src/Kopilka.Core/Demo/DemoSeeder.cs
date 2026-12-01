using Kopilka.Core.Data;
using Kopilka.Core.Domain;

namespace Kopilka.Core.Demo;

/// <summary>
/// Демонстрационные данные (ФТ-8): один реалистичный месяц для --demo.
/// Заполняет только пустую базу — повторный запуск ничего не дублирует.
/// Даты — 2–28 число месяца запуска: демо стабильно в любом месяце,
/// включая февраль. На демо-сцене видны все механики: журнал с итогами,
/// три бюджета в разных статусах («в норме», «внимание», «превышен»),
/// активные шаблоны регулярных платежей и счёт по умолчанию.
/// </summary>
public static class DemoSeeder
{
    /// <summary>
    /// Заполняет пустую базу демо-данными. Возвращает false, если
    /// база уже не пуста — демо не перезаписывается. Проверяются все
    /// таблицы, которые заполняет сидер: база с одним бюджетом или
    /// одной настройкой тоже не пуста, иначе повторная вставка
    /// упёрлась бы в уникальный индекс.
    /// </summary>
    public static bool Seed(KopilkaDbContext context, DateOnly today)
    {
        if (context.Transactions.Any()
            || context.Budgets.Any()
            || context.RecurringPayments.Any()
            || context.Settings.Any())
        {
            return false;
        }

        int year = today.Year;
        int month = today.Month;
        DateOnly Day(int day) => new(year, month, day);

        // Доходы: 90 550,00.
        Add(context, account: 2, category: 1, 85_000_00, Day(5), "зарплата за прошлый месяц");
        Add(context, account: 1, category: 2, 3_500_00, Day(20), "подарок");
        Add(context, account: 2, category: 2, 850_00, Day(25), "кэшбэк");
        Add(context, account: 2, category: 2, 1_200_00, Day(10), "проценты по вкладу");

        // Продукты: 13 574,25.
        Add(context, 1, 3, 1_250_50, Day(2), "пятёрочка");
        Add(context, 2, 3, 890_20, Day(3), "магнит");
        Add(context, 1, 3, 420_60, Day(5), "хлеб и молоко");
        Add(context, 2, 3, 2_340_80, Day(8), "закупка на неделю");
        Add(context, 1, 3, 760_40, Day(11), "овощи и фрукты");
        Add(context, 2, 3, 1_120_90, Day(13), "продукты на выходные");
        Add(context, 1, 3, 980_00, Day(16), "магнит");
        Add(context, 2, 3, 1_450_30, Day(19), "закупка на неделю");
        Add(context, 1, 3, 640_10, Day(22), "хлеб и молоко");
        Add(context, 2, 3, 1_780_00, Day(24), "пятёрочка");
        Add(context, 1, 3, 1_050_45, Day(26), "рыба и мясо");
        Add(context, 2, 3, 890_00, Day(28), "продукты на выходные");

        // Транспорт: 1 850,00 — лимит 1 200 превышен.
        Add(context, 1, 4, 400_00, Day(3), "проездной на месяц");
        Add(context, 2, 4, 250_00, Day(9), "такси");
        Add(context, 1, 4, 350_00, Day(15), "парковка");
        Add(context, 2, 4, 300_00, Day(17), "бензин");
        Add(context, 1, 4, 250_00, Day(24), "такси");
        Add(context, 2, 4, 300_00, Day(28), "мойка");

        // Развлечения: 4 200,00 — лимит 4 500, статус «внимание».
        Add(context, 2, 5, 1_800_00, Day(7), "кино и ужин");
        Add(context, 2, 5, 2_400_00, Day(21), "концерт");

        // Прочие расходы: 30 650,00 (включая начисления шаблонов).
        Add(context, 1, 6, 1_100_00, Day(4), "аптека");
        Add(context, 2, 6, 25_000_00, Day(5), "аренда квартиры");
        Add(context, 2, 6, 600_00, Day(11), "связь");
        Add(context, 1, 6, 700_00, Day(14), "подарки");
        Add(context, 2, 6, 900_00, Day(15), "интернет");
        Add(context, 2, 6, 950_00, Day(18), "ремонт");
        Add(context, 2, 6, 600_00, Day(20), "подписка на сервис");
        Add(context, 1, 6, 800_00, Day(23), "книги");

        // Бюджеты месяца: три категории в разных статусах.
        context.Budgets.Add(new Budget
        {
            CategoryId = 3, Month = MonthKey(year, month), LimitKopecks = 18_000_00,
        });
        context.Budgets.Add(new Budget
        {
            CategoryId = 4, Month = MonthKey(year, month), LimitKopecks = 1_200_00,
        });
        context.Budgets.Add(new Budget
        {
            CategoryId = 5, Month = MonthKey(year, month), LimitKopecks = 4_500_00,
        });

        // Шаблоны: начисления этого месяца уже в журнале, LastApplied
        // проставлен — при старте дублей нет, а следующий месяц
        // отработает при открытии.
        context.RecurringPayments.Add(new RecurringPayment
        {
            CategoryId = 6, AccountId = 2, AmountKopecks = 25_000_00,
            DayOfMonth = 5, Comment = "аренда квартиры", IsActive = true,
            LastApplied = Day(5),
        });
        context.RecurringPayments.Add(new RecurringPayment
        {
            CategoryId = 6, AccountId = 2, AmountKopecks = 900_00,
            DayOfMonth = 15, Comment = "интернет", IsActive = true,
            LastApplied = Day(15),
        });
        context.RecurringPayments.Add(new RecurringPayment
        {
            CategoryId = 6, AccountId = 2, AmountKopecks = 600_00,
            DayOfMonth = 20, Comment = "подписка на сервис", IsActive = true,
            LastApplied = Day(20),
        });

        // Счёт по умолчанию для новых транзакций — «Карта».
        context.Settings.Add(new Setting
        {
            Key = SettingsKeys.DefaultAccountId, Value = "2",
        });

        context.SaveChanges();
        return true;
    }

    private static void Add(
        KopilkaDbContext context, long account, long category,
        long amountKopecks, DateOnly date, string? comment) =>
        context.Transactions.Add(new Transaction
        {
            AccountId = account,
            CategoryId = category,
            AmountKopecks = amountKopecks,
            Date = date,
            Comment = comment,
        });

    private static string MonthKey(int year, int month) =>
        $"{year:D4}-{month:D2}";
}
