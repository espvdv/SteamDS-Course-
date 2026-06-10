using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;

namespace SteamDiscountBot
{
    class Program
    {
        static string token = "8694079849:AAFgZDYPyi7duUW2pT7ReCu2K-dj6dJcxGE";
        private static Timer? _dailyTimer;
        private static Timer? _threeHourTimer;
        private static SteamParser? _parser;
        private static BotHandler? _handler;
        private static Database? _db;
        private static DiscountDatabase? _discountDb;

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("🚀 ЗАПУСК БОТА STEAM DISCOUNTS");
            Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━");

            _db = new Database();
            _db.CreateTable();

            _discountDb = new DiscountDatabase();
            _discountDb.CreateTables();

            var bot = new TelegramBotClient(token);
            _handler = new BotHandler(bot, _db, _discountDb);
            _parser = new SteamParser(_discountDb);

            bot.StartReceiving(_handler.HandleUpdateAsync, _handler.HandleErrorAsync);

            Console.WriteLine("🤖 Бот успішно запущено!");
            Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━");

            _ = Task.Run(async () => await UpdateDiscounts());

            DateTime now = DateTime.Now;
            DateTime nextRun = new DateTime(now.Year, now.Month, now.Day, 20, 0, 0);
            if (now >= nextRun) nextRun = nextRun.AddDays(1);

            Console.WriteLine($"⏰ Наступна щоденна розсилка: {nextRun:HH:mm} {nextRun:dd.MM.yyyy}");

            TimeSpan delay = nextRun - now;
            _dailyTimer = new Timer(async _ =>
            {
                await UpdateDiscounts();
                await SendDailyDiscounts();
                DateTime newRun = DateTime.Today.AddDays(1).AddHours(20);
                _dailyTimer?.Change(newRun - DateTime.Now, TimeSpan.FromMilliseconds(-1));
            }, null, delay, TimeSpan.FromMilliseconds(-1));

            DateTime now3h = DateTime.Now;
            DateTime next3hRun = new DateTime(now3h.Year, now3h.Month, now3h.Day,
                (now3h.Hour / 3) * 3, 0, 0).AddHours(3);
            if (now3h >= next3hRun) next3hRun = next3hRun.AddHours(3);

            Console.WriteLine($"⏰ Наступна 3-годинна розсилка: {next3hRun:HH:mm} {next3hRun:dd.MM.yyyy}");

            TimeSpan delay3h = next3hRun - now3h;
            _threeHourTimer = new Timer(async _ =>
            {
                await SendThreeHourDiscounts();
            }, null, delay3h, TimeSpan.FromHours(3));

            Console.WriteLine("✅ Планувальники запущено!");
            Console.WriteLine("📅 Щоденна розсилка: о 20:00");
            Console.WriteLine("⏰ Розсилка нових знижок: кожні 3 години");
            Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━");
            Console.WriteLine("Бот готовий до роботи!");
            Console.WriteLine("Напишіть /start вашому боту в Telegram");
            Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━");
            Console.WriteLine("Натисніть Enter для зупинки...");

            await Task.Delay(-1);
        }

        static async Task UpdateDiscounts()
        {
            if (_parser == null || _discountDb == null)
            {
                Console.WriteLine("⚠️ Парсер або база даних не ініціалізовані");
                return;
            }

            Console.WriteLine($"\n🔄 Оновлення знижок...");
            var games = await _parser.GetCurrentDiscountsAsync();
            int newCount = 0;
            foreach (var game in games)
            {
                if (!_discountDb.IsDiscountExists(game.AppId))
                    newCount++;
                _discountDb.AddOrUpdateDiscount(game);
            }
            Console.WriteLine($"✅ Оновлено. Нових: {newCount}, Всього: {_discountDb.GetAllActiveDiscounts().Count}");
        }

        static async Task SendDailyDiscounts()
        {
            if (_handler == null || _db == null)
            {
                Console.WriteLine("⚠️ Обробник або база даних не ініціалізовані");
                return;
            }

            var users = _db.GetAllUsers();
            if (users.Count == 0)
            {
                Console.WriteLine("⚠️ Немає підписників для розсилки");
                return;
            }

            Console.WriteLine($"\n📨 Щоденна розсилка знижок {users.Count} підписникам...");
            foreach (var userId in users)
            {
                await _handler.SendDiscountToUser(userId, "📅 Щоденний дайджест знижок Steam:");
                await _handler.SendCurrentDiscountsListDirect(userId);
                await Task.Delay(100);
            }
            Console.WriteLine($"✅ Щоденну розсилку завершено");
        }

        static async Task SendThreeHourDiscounts()
        {
            if (_handler == null || _db == null || _discountDb == null)
            {
                Console.WriteLine("⚠️ Обробник або база даних не ініціалізовані");
                return;
            }

            var threeHoursAgo = DateTime.Now.AddHours(-3);
            var newDiscounts = _discountDb.GetNewDiscountsSince(threeHoursAgo);

            if (newDiscounts.Count == 0)
            {
                Console.WriteLine($"ℹ️ [{DateTime.Now:HH:mm}] Немає нових знижок за останні 3 години");
                return;
            }

            var users = _db.GetAllUsers();
            if (users.Count == 0)
            {
                Console.WriteLine("⚠️ Немає підписників для розсилки");
                return;
            }

            Console.WriteLine($"\n📨 3-годинна розсилка {users.Count} підписникам...");
            Console.WriteLine($"🆕 Знайдено {newDiscounts.Count} нових знижок за останні 3 години");

            foreach (var userId in users)
            {
                await _handler.SendThreeHourDiscountsList(userId, newDiscounts);
                await Task.Delay(100);
            }
            Console.WriteLine($"✅ 3-годинну розсилку завершено");
        }
    }
}