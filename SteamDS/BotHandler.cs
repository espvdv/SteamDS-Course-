using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SteamDiscountBot
{
    public class BotHandler
    {
        private readonly TelegramBotClient _bot;
        private readonly Database _db;
        private readonly DiscountDatabase _discountDb;
        private readonly SteamParser _parser;
        private SettingsHandler? _settingsHandler;

        public BotHandler(TelegramBotClient botClient, Database database, DiscountDatabase discountDatabase)
        {
            _bot = botClient;
            _db = database;
            _discountDb = discountDatabase;
            _parser = new SteamParser(discountDatabase);
        }

        public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            if (update.Type == UpdateType.CallbackQuery)
            {
                await HandleCallbackQuery(update.CallbackQuery!);
                return;
            }

            if (update.Type != UpdateType.Message || update.Message?.Text == null) return;

            long chatId = update.Message.Chat.Id;
            string firstName = update.Message.Chat.FirstName ?? "";
            string text = update.Message.Text;

            bool isNewUser = !_db.IsUserExists(chatId);

            if (isNewUser && text != "/start")
            {
                await ShowWelcomeMenu(chatId);
                return;
            }

            switch (text)
            {
                case "/start":
                    await HandleStart(chatId, firstName);
                    break;
                case "/forcediscounts":
                    await ForceUpdateDiscounts(chatId);
                    break;
                case "🚀 Підписатися":
                case "🚀 Subscribe":
                case "🚀 登録":
                    await HandleStart(chatId, firstName);
                    break;
                case "📋 Активні знижки":
                case "📋 Active discounts":
                case "📋 アクティブな割引":
                    await HandleActiveDiscounts(chatId);
                    break;
                case "🎮 Статистика бота":
                case "🎮 Bot statistics":
                case "🎮 ボット統計":
                    await HandleStats(chatId);
                    break;
                case "🔥 Топ знижки 90%+":
                case "🔥 Top discounts 90%+":
                case "🔥 トップ割引90%+":
                    await HandleTopDiscounts(chatId);
                    break;
                case "🏆 Рекордні знижки":
                case "🏆 Record discounts":
                case "🏆 レコード割引":
                    await HandleRecordDiscounts(chatId);
                    break;
                case "⚙️ Налаштування":
                case "⚙️ Settings":
                case "⚙️ 設定":
                    await HandleSettings(chatId);
                    break;
                case "❓ Про бота":
                case "❓ About bot":
                case "❓ ボットについて":
                    await HandleHelp(chatId);
                    break;
                case "🔕 Відписатися":
                case "🔕 Unsubscribe":
                case "🔕 登録解除":
                    await HandleStop(chatId);
                    break;
                case "/stats":
                    await HandleStats(chatId);
                    break;
                case "/stop":
                    await HandleStop(chatId);
                    break;
                case "/help":
                    await HandleHelp(chatId);
                    break;
                case "/settings":
                    await HandleSettings(chatId);
                    break;
                case "/activediscounts":
                    await HandleActiveDiscounts(chatId);
                    break;
                default:
                    await HandleStart(chatId, firstName);
                    break;
            }
        }

        private async Task ForceUpdateDiscounts(long chatId)
        {
            await _bot.SendMessage(chatId, "🔄 Примусове оновлення знижок...", linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            var games = await _parser.GetCurrentDiscountsAsync();
            int count = 0;
            foreach (var game in games)
            {
                _discountDb.AddOrUpdateDiscount(game);
                count++;
            }
            await _bot.SendMessage(chatId, $"✅ Оновлено {count} знижок!", linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            await SendCurrentDiscountsList(chatId);
        }

        private async Task ShowWelcomeMenu(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            string message = GetText(lang, "welcome_menu");

            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new[] { new KeyboardButton(GetText(lang, "subscribe_btn")) }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await _bot.SendMessage(chatId, message, replyMarkup: keyboard, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
        }

        public async Task HandleStart(long chatId, string firstName)
        {
            _db.AddUser(chatId, firstName);
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            string msg = GetText(lang, "welcome") + "\n\n" +
                string.Format(GetText(lang, "hello"), firstName) + "\n\n" +
                GetText(lang, "features") + "\n\n" +
                GetText(lang, "how_it_works") + "\n" +
                GetText(lang, "source_info");

            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new[] { new KeyboardButton(GetText(lang, "active_discounts_btn")), new KeyboardButton(GetText(lang, "stats_btn")) },
                new[] { new KeyboardButton(GetText(lang, "top_discounts_btn")), new KeyboardButton(GetText(lang, "record_discounts_btn")) },
                new[] { new KeyboardButton(GetText(lang, "settings_btn")), new KeyboardButton(GetText(lang, "about_btn")) },
                new[] { new KeyboardButton(GetText(lang, "unsubscribe_btn")) }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = false
            };

            await _bot.SendMessage(chatId, msg, replyMarkup: keyboard, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            await SendCurrentDiscountsList(chatId);
        }

        public async Task RefreshMenu(long chatId, string firstName)
        {
            await HandleStart(chatId, firstName);
        }

        private async Task SendCurrentDiscountsList(long chatId)
        {
            var discounts = _discountDb.GetAllActiveDiscounts();
            var settings = _db.GetUserSettings(chatId);
            string mainCurrency = settings.Currency;
            string lang = settings.Language;

            if (discounts.Count == 0)
            {
                await _bot.SendMessage(chatId, GetText(lang, "no_active_discounts"), linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                return;
            }

            string date = DateTime.Now.ToString("dd.MM.yyyy");
            string header = $"<b>{GetText(lang, "active_discounts_title")} на {date}</b>\n\n━━━━━━━━━━━━━━━━━━━━━━━\n\n";

            string footer = $"━━━━━━━━━━━━━━━━━━━━━━━\n" +
                            $"📊 {GetText(lang, "total_active")} {discounts.Count}\n\n" +
                            $" {GetText(lang, "record_discount_explain")}\n" +
                            $" {GetText(lang, "regular_discount_explain")}";

            int recordCount = 0;
            var items = new List<(ActiveDiscount d, bool isRecord)>();

            foreach (var d in discounts)
            {
                bool isRecord = _discountDb.IsRecordDiscount(d.AppId, d.DiscountPercent);
                int maxRecord = _discountDb.GetMaxDiscountFromHistory(d.AppId);
                Console.WriteLine($"📊 Гра: {d.Name}, ID: {d.AppId}, Поточна: {d.DiscountPercent}%, Макс в історії: {maxRecord}%, isRecord: {isRecord}");
                if (isRecord) recordCount++;
                items.Add((d, isRecord));
            }

            items.Sort((a, b) => b.isRecord.CompareTo(a.isRecord));

            List<string> messages = new List<string>();
            string currentMessage = header;

            foreach (var (d, isRecord) in items)
            {
                DateTime end = DateTimeOffset.FromUnixTimeSeconds(d.DiscountExpiration).LocalDateTime;
                DateTime start = end.AddDays(-7);

                var tempGame = new SteamGame
                {
                    FinalPrice = d.FinalPrice,
                    Currency = d.Currency,
                    DiscountPercent = d.DiscountPercent
                };
                var prices = _parser.GetAllPrices(tempGame);

                string priceString = "";
                if (mainCurrency == "UAH")
                    priceString = $"{prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "USD")
                    priceString = $"{prices.usd:F0}$ | {prices.uah:F0}₴ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "EUR")
                    priceString = $"{prices.eur:F0}€ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.jpy:F0}¥";
                else
                    priceString = $"{prices.jpy:F0}¥ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€";

                string marker = isRecord ? "🏆 " : "• ";
                string escapedName = System.Security.SecurityElement.Escape(d.Name);

                string gameBlock = $"{marker}<a href=\"https://store.steampowered.com/app/{d.AppId}/\"><b>{escapedName}</b></a>\n" +
                                  $"  🎯 <b>-{d.DiscountPercent}%</b> | {priceString}\n" +
                                  $"  📅 <b>{GetText(lang, "from")} {start:dd.MM.yyyy HH:mm} - {GetText(lang, "to")} {end:dd.MM.yyyy HH:mm}</b>\n\n";

                if (currentMessage.Length + gameBlock.Length + footer.Length > 4000)
                {
                    messages.Add(currentMessage);
                    currentMessage = "";
                }

                currentMessage += gameBlock;
            }

            if (currentMessage.Length > 0)
            {
                currentMessage += footer;
                messages.Add(currentMessage);
            }

            foreach (var msg in messages)
            {
                await _bot.SendMessage(chatId, msg, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                await Task.Delay(200);
            }
        }

        private async Task HandleTopDiscounts(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;
            string mainCurrency = settings.Currency;

            var allDiscounts = _discountDb.GetAllActiveDiscounts();
            var topDiscounts = allDiscounts.Where(d => d.DiscountPercent >= 90).OrderByDescending(d => d.DiscountPercent).ToList();

            if (topDiscounts.Count == 0)
            {
                await _bot.SendMessage(chatId, GetText(lang, "no_top_discounts"), linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                return;
            }

            string date = DateTime.Now.ToString("dd.MM.yyyy");
            string message = $"🔥 {GetText(lang, "top_discounts_title")} на {date}\n\n━━━━━━━━━━━━━━━━━━━━━━━\n\n";

            foreach (var d in topDiscounts)
            {
                DateTime end = DateTimeOffset.FromUnixTimeSeconds(d.DiscountExpiration).LocalDateTime;
                DateTime start = end.AddDays(-7);

                var tempGame = new SteamGame
                {
                    FinalPrice = d.FinalPrice,
                    Currency = d.Currency,
                    DiscountPercent = d.DiscountPercent
                };
                var prices = _parser.GetAllPrices(tempGame);

                string priceString = "";
                if (mainCurrency == "UAH")
                    priceString = $"{prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "USD")
                    priceString = $"{prices.usd:F0}$ | {prices.uah:F0}₴ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "EUR")
                    priceString = $"{prices.eur:F0}€ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.jpy:F0}¥";
                else
                    priceString = $"{prices.jpy:F0}¥ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€";

                string escapedName = System.Security.SecurityElement.Escape(d.Name);

                message += $"🔥 <a href=\"https://store.steampowered.com/app/{d.AppId}/\"><b>{escapedName}</b></a>\n";
                message += $"  🎯 <b>-{d.DiscountPercent}%</b> | {priceString}\n";
                message += $"  📅 <b>{GetText(lang, "from")} {start:dd.MM.yyyy HH:mm} - {GetText(lang, "to")} {end:dd.MM.yyyy HH:mm}</b>\n\n";

                if (message.Length > 3500)
                {
                    await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                    message = "";
                }
            }

            if (message.Length > 0)
            {
                await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            }
        }

        private async Task HandleRecordDiscounts(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;
            string mainCurrency = settings.Currency;

            var allDiscounts = _discountDb.GetAllActiveDiscounts();
            var recordDiscounts = new List<ActiveDiscount>();

            foreach (var d in allDiscounts)
            {
                bool isRecord = _discountDb.IsRecordDiscount(d.AppId, d.DiscountPercent);
                if (isRecord)
                {
                    recordDiscounts.Add(d);
                }
            }

            if (recordDiscounts.Count == 0)
            {
                await _bot.SendMessage(chatId, GetText(lang, "no_record_discounts"), linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                return;
            }

            string date = DateTime.Now.ToString("dd.MM.yyyy");
            string message = $"🏆 {GetText(lang, "record_discounts_title")} на {date}\n\n━━━━━━━━━━━━━━━━━━━━━━━\n\n";

            foreach (var d in recordDiscounts)
            {
                DateTime end = DateTimeOffset.FromUnixTimeSeconds(d.DiscountExpiration).LocalDateTime;
                DateTime start = end.AddDays(-7);

                var tempGame = new SteamGame
                {
                    FinalPrice = d.FinalPrice,
                    Currency = d.Currency,
                    DiscountPercent = d.DiscountPercent
                };
                var prices = _parser.GetAllPrices(tempGame);

                string priceString = "";
                if (mainCurrency == "UAH")
                    priceString = $"{prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "USD")
                    priceString = $"{prices.usd:F0}$ | {prices.uah:F0}₴ | {prices.eur:F0}€ | {prices.jpy:F0}¥";
                else if (mainCurrency == "EUR")
                    priceString = $"{prices.eur:F0}€ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.jpy:F0}¥";
                else
                    priceString = $"{prices.jpy:F0}¥ | {prices.uah:F0}₴ | {prices.usd:F0}$ | {prices.eur:F0}€";

                string escapedName = System.Security.SecurityElement.Escape(d.Name);

                message += $"🏆 <a href=\"https://store.steampowered.com/app/{d.AppId}/\"><b>{escapedName}</b></a>\n";
                message += $"  🎯 <b>-{d.DiscountPercent}%</b> | {priceString}\n";
                message += $"  📅 <b>{GetText(lang, "from")} {start:dd.MM.yyyy HH:mm} - {GetText(lang, "to")} {end:dd.MM.yyyy HH:mm}</b>\n\n";

                if (message.Length > 3500)
                {
                    await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                    message = "";
                }
            }

            if (message.Length > 0)
            {
                await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            }
        }

        private async Task HandleActiveDiscounts(long chatId)
        {
            await SendCurrentDiscountsList(chatId);
        }

        private async Task HandleStats(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            int users = _db.GetUsersCount();
            int discounts = _discountDb.GetAllActiveDiscounts().Count;

            var allDiscounts = _discountDb.GetAllActiveDiscounts();
            int recordDiscounts = allDiscounts.Count(d => _discountDb.IsRecordDiscount(d.AppId, d.DiscountPercent));
            int regularDiscounts = discounts - recordDiscounts;
            int topDiscounts = allDiscounts.Count(d => d.DiscountPercent >= 90);

            string langName = GetLanguageDisplayName(settings.Language, lang);

            string msg = $"{GetText(lang, "stats_title")}\n\n" +
                $"━━━━━━━━━━━━━━━━━━━━━━━\n\n" +
                $"{GetText(lang, "total_subscribers")} {users}\n" +
                $"{GetText(lang, "active_discounts")} {discounts}\n" +
                $"{GetText(lang, "record_discounts")} {recordDiscounts}\n" +
                $"{GetText(lang, "regular_discounts")} {regularDiscounts}\n" +
                $"{GetText(lang, "top_discounts_90")} {topDiscounts}\n\n" +
                $"━━━━━━━━━━━━━━━━━━━━━━━\n\n" +
                $"{GetText(lang, "your_language")} {langName}\n" +
                $"{GetText(lang, "your_currency")} {settings.Currency}";

            await _bot.SendMessage(chatId, msg, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
        }

        private async Task HandleStop(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;
            _db.RemoveUser(chatId);
            await _bot.SendMessage(chatId, GetText(lang, "unsubscribed") + "\n\n" + GetText(lang, "subscribe_again"), linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            await ShowWelcomeMenu(chatId);
        }

        private async Task HandleHelp(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            string msg = $"{GetText(lang, "about_title")}\n\n" +
                $"{GetText(lang, "about_text")}\n\n" +
                $"⏰ {GetText(lang, "update_frequency")}\n" +
                $"🕐 {GetText(lang, "three_hour_update")}\n" +
                $"🏆 {GetText(lang, "record_note")}";

            await _bot.SendMessage(chatId, msg, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
        }

        private async Task HandleSettings(long chatId)
        {
            _settingsHandler ??= new SettingsHandler(_bot, _db, this);
            await _settingsHandler.ShowSettings(chatId);
        }

        private async Task HandleCallbackQuery(CallbackQuery callback)
        {
            if (callback.Message == null) return;
            long chatId = callback.Message.Chat.Id;
            string data = callback.Data ?? "";

            if (data.StartsWith("cmd_"))
            {
                switch (data)
                {
                    case "cmd_start":
                        await HandleStart(chatId, callback.From.FirstName ?? "");
                        break;
                    case "cmd_stop":
                        await HandleStop(chatId);
                        break;
                    case "cmd_stats":
                        await HandleStats(chatId);
                        break;
                    case "cmd_help":
                        await HandleHelp(chatId);
                        break;
                    case "cmd_settings":
                        await HandleSettings(chatId);
                        break;
                    case "cmd_activediscounts":
                        await HandleActiveDiscounts(chatId);
                        break;
                }
            }
            else if (_settingsHandler != null)
            {
                await _settingsHandler.HandleCallbackQuery(callback);
            }

            try { await _bot.DeleteMessage(chatId, callback.Message.MessageId); } catch { }
        }

        private string GetLanguageDisplayName(string code, string displayLang)
        {
            if (displayLang == "uk")
                return code == "uk" ? "Українська" : (code == "en" ? "Англійська" : "Японська");
            else if (displayLang == "en")
                return code == "uk" ? "Ukrainian" : (code == "en" ? "English" : "Japanese");
            else
                return code == "uk" ? "ウクライナ語" : (code == "en" ? "英語" : "日本語");
        }

        private string GetText(string lang, string key)
        {
            var texts = new Dictionary<string, Dictionary<string, string>>
            {
                ["uk"] = new()
                {
                    ["welcome_menu"] = "🎮 Ласкаво просимо до бота Steam Знижки!\n\nНатисніть кнопку нижче, щоб підписатися на сповіщення про знижки в Steam.",
                    ["subscribe_btn"] = "🚀 Підписатися",
                    ["active_discounts_btn"] = "📋 Активні знижки",
                    ["stats_btn"] = "🎮 Статистика бота",
                    ["top_discounts_btn"] = "🔥 Топ знижки 90%+",
                    ["record_discounts_btn"] = "🏆 Рекордні знижки",
                    ["settings_btn"] = "⚙️ Налаштування",
                    ["about_btn"] = "❓ Про бота",
                    ["unsubscribe_btn"] = "🔕 Відписатися",
                    ["welcome"] = "🎮 Ласкаво просимо до бота Steam Знижки! 🎮",
                    ["hello"] = "Привіт, {0}! Ви підписані на сповіщення про знижки в Steam!",
                    ["you_will_receive"] = "✅ Ви отримуватимете:",
                    ["features"] = "• Гарячі знижки до 90%\n• Нові релізи зі знижками\n• Топові пропозиції дня",
                    ["how_it_works"] = "📊 Як я відбираю знижки:",
                    ["source_info"] = "• 🔥 Особливі пропозиції (Specials)\n• 📈 Лідери продажів (Top Sellers)\n• 🆕 Новинки (New Releases)\n\n✅ Тільки ігри з головної сторінки Steam!",
                    ["active_discounts_title"] = "АКТУАЛЬНІ ЗНИЖКИ В STEAM",
                    ["record_discounts_title"] = "РЕКОРДНІ ЗНИЖКИ В STEAM",
                    ["top_discounts_title"] = "ТОП ЗНИЖКИ 90%+",
                    ["total_active"] = "Загальна кількість знижок:",
                    ["record_discount_explain"] = "🏆 РЕКОРДНА ЗНИЖКА – найбільша знижка за всю історію гри!",
                    ["regular_discount_explain"] = "• Звичайна знижка – гарна пропозиція, але не рекордна",
                    ["until"] = "до",
                    ["from"] = "з",
                    ["to"] = "до",
                    ["checking_discounts"] = "🔍 Перевіряю рекордні знижки...",
                    ["stats_title"] = "📊 СТАТИСТИКА БОТА",
                    ["total_subscribers"] = "👥 Всього підписників:",
                    ["active_discounts"] = "🎮 Активних знижок:",
                    ["record_discounts"] = "🏆 Рекордних знижок:",
                    ["regular_discounts"] = "📉 Звичайних знижок:",
                    ["top_discounts_90"] = "🔥 Топ знижок (90%+):",
                    ["your_language"] = "🌐 Ваша мова:",
                    ["your_currency"] = "💰 Ваша валюта:",
                    ["unsubscribed"] = "❌ Вас відписано від розсилки",
                    ["subscribe_again"] = "Щоб підписатися знову, просто напишіть /start",
                    ["about_title"] = "📖 ПРО БОТА",
                    ["about_text"] = "Цей бот автоматично відстежує знижки в Steam та надсилає їх підписникам.",
                    ["update_frequency"] = "Розсилка щодня о 20:00",
                    ["three_hour_update"] = "Розсилка нових знижок: кожні 3 години (00:00, 03:00, 06:00, 09:00, 12:00, 15:00, 18:00, 21:00)",
                    ["record_note"] = "Рекордні знижки позначаються 🏆",
                    ["no_active_discounts"] = "❌ На даний момент немає активних знижок.",
                    ["no_top_discounts"] = "❌ На даний момент немає знижок 90% або більше.",
                    ["no_record_discounts"] = "❌ На даний момент немає рекордних знижок.",
                    ["three_hour_title"] = "🆕 НОВІ ЗНИЖКИ ЗА ОСТАННІ 3 ГОДИНИ"
                },
                ["en"] = new()
                {
                    ["welcome_menu"] = "🎮 Welcome to Steam Discounts Bot!\n\nClick the button below to subscribe to Steam discount notifications.",
                    ["subscribe_btn"] = "🚀 Subscribe",
                    ["active_discounts_btn"] = "📋 Active discounts",
                    ["stats_btn"] = "🎮 Bot statistics",
                    ["top_discounts_btn"] = "🔥 Top discounts 90%+",
                    ["record_discounts_btn"] = "🏆 Record discounts",
                    ["settings_btn"] = "⚙️ Settings",
                    ["about_btn"] = "❓ About bot",
                    ["unsubscribe_btn"] = "🔕 Unsubscribe",
                    ["welcome"] = "🎮 Welcome to Steam Discounts Bot! 🎮",
                    ["hello"] = "Hello, {0}! You are subscribed to Steam discount notifications!",
                    ["you_will_receive"] = "✅ You will receive:",
                    ["features"] = "• Hot discounts up to 90%\n• New releases with discounts\n• Top offers of the day",
                    ["how_it_works"] = "📊 How I select discounts:",
                    ["source_info"] = "• 🔥 Specials (best deals)\n• 📈 Top Sellers (popular games)\n• 🆕 New Releases (fresh games)\n\n✅ Only games from Steam's main page!",
                    ["active_discounts_title"] = "ACTIVE STEAM DISCOUNTS",
                    ["record_discounts_title"] = "RECORD STEAM DISCOUNTS",
                    ["top_discounts_title"] = "TOP DISCOUNTS 90%+",
                    ["total_active"] = "Total discounts:",
                    ["record_discount_explain"] = "🏆 RECORD DISCOUNT – the biggest discount in game history!",
                    ["regular_discount_explain"] = "• Regular discount – good offer, but not a record",
                    ["until"] = "until",
                    ["from"] = "from",
                    ["to"] = "to",
                    ["checking_discounts"] = "🔍 Checking record discounts...",
                    ["stats_title"] = "📊 BOT STATISTICS",
                    ["total_subscribers"] = "👥 Total subscribers:",
                    ["active_discounts"] = "🎮 Active discounts:",
                    ["record_discounts"] = "🏆 Record discounts:",
                    ["regular_discounts"] = "📉 Regular discounts:",
                    ["top_discounts_90"] = "🔥 Top discounts (90%+):",
                    ["your_language"] = "🌐 Your language:",
                    ["your_currency"] = "💰 Your currency:",
                    ["unsubscribed"] = "❌ You have been unsubscribed from the mailing list",
                    ["subscribe_again"] = "To subscribe again, just type /start",
                    ["about_title"] = "📖 ABOUT BOT",
                    ["about_text"] = "This bot automatically tracks Steam discounts and sends them to subscribers.",
                    ["update_frequency"] = "Daily newsletter at 20:00",
                    ["three_hour_update"] = "New discounts newsletter: every 3 hours (00:00, 03:00, 06:00, 09:00, 12:00, 15:00, 18:00, 21:00)",
                    ["record_note"] = "Record discounts are marked with 🏆",
                    ["no_active_discounts"] = "❌ No active discounts at the moment.",
                    ["no_top_discounts"] = "❌ No discounts of 90% or more at the moment.",
                    ["no_record_discounts"] = "❌ No record discounts at the moment.",
                    ["three_hour_title"] = "🆕 NEW DISCOUNTS IN THE LAST 3 HOURS"
                },
                ["ja"] = new()
                {
                    ["welcome_menu"] = "🎮 Steam割引ボットへようこそ！\n\nボタンをクリックしてSteam割引通知に登録してください。",
                    ["subscribe_btn"] = "🚀 登録",
                    ["active_discounts_btn"] = "📋 アクティブな割引",
                    ["stats_btn"] = "🎮 ボット統計",
                    ["top_discounts_btn"] = "🔥 トップ割引90%+",
                    ["record_discounts_btn"] = "🏆 レコード割引",
                    ["settings_btn"] = "⚙️ 設定",
                    ["about_btn"] = "❓ ボットについて",
                    ["unsubscribe_btn"] = "🔕 登録解除",
                    ["welcome"] = "🎮 Steam割引ボットへようこそ！ 🎮",
                    ["hello"] = "{0}さん、こんにちは！Steamの割引通知に登録しました！",
                    ["you_will_receive"] = "✅ 受け取る内容:",
                    ["features"] = "• 最大90%のホット割引\n• 割引のある新作\n• その日のトップオファー",
                    ["how_it_works"] = "📊 割引の選び方:",
                    ["source_info"] = "• 🔥 スペシャルオファー\n• 📈 トップセラー\n• 🆕 新着リリース\n\n✅ Steamのメインページからのみゲーム！",
                    ["active_discounts_title"] = "アクティブなSTEAM割引",
                    ["record_discounts_title"] = "レコードSTEAM割引",
                    ["top_discounts_title"] = "トップ割引90%以上",
                    ["total_active"] = "割引の総数:",
                    ["record_discount_explain"] = "🏆 レコード割引 – ゲーム史上最大の割引！",
                    ["regular_discount_explain"] = "• 通常割引 – 良いオファーだが、記録ではない",
                    ["until"] = "まで",
                    ["from"] = "開始",
                    ["to"] = "終了",
                    ["checking_discounts"] = "🔍 レコード割引をチェック中...",
                    ["stats_title"] = "📊 ボット統計",
                    ["total_subscribers"] = "👥 総登録者数:",
                    ["active_discounts"] = "🎮 アクティブな割引:",
                    ["record_discounts"] = "🏆 レコード割引:",
                    ["regular_discounts"] = "📉 通常割引:",
                    ["top_discounts_90"] = "🔥 トップ割引 (90%以上):",
                    ["your_language"] = "🌐 あなたの言語:",
                    ["your_currency"] = "💰 あなたの通貨:",
                    ["unsubscribed"] = "❌ メーリングリストから退会しました",
                    ["subscribe_again"] = "再登録するには、/startと入力してください",
                    ["about_title"] = "📖 ボットについて",
                    ["about_text"] = "このボットは自動的にSteamの割引を追跡し、購読者に送信します。",
                    ["update_frequency"] = "毎日20:00にニュースレター",
                    ["three_hour_update"] = "新規割引ニュースレター: 3時間ごと (00:00, 03:00, 06:00, 09:00, 12:00, 15:00, 18:00, 21:00)",
                    ["record_note"] = "レコード割引は🏆でマークされています",
                    ["no_active_discounts"] = "❌ 現在アクティブな割引はありません。",
                    ["no_top_discounts"] = "❌ 現在90%以上の割引はありません。",
                    ["no_record_discounts"] = "❌ 現在レコード割引はありません。",
                    ["three_hour_title"] = "🆕 過去3時間の新規割引"
                }
            };

            return texts.GetValueOrDefault(lang)?.GetValueOrDefault(key) ?? texts["uk"].GetValueOrDefault(key) ?? key;
        }

        public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            Console.WriteLine($"❌ Помилка: {exception.Message}");
            return Task.CompletedTask;
        }

        public List<long> GetAllUsers() => _db.GetAllUsers();

        public async Task SendDiscountToUser(long userId, string message)
        {
            try
            {
                await _bot.SendMessage(userId, message, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                Console.WriteLine($"✅ Відправлено користувачу {userId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Помилка відправки {userId}: {ex.Message}");
                if (ex.Message.Contains("blocked")) _db.RemoveUser(userId);
            }
        }

        public async Task SendDiscountToAll(string message)
        {
            foreach (var userId in _db.GetAllUsers())
            {
                await SendDiscountToUser(userId, message);
                await Task.Delay(50);
            }
        }

        public async Task SendCurrentDiscountsListDirect(long chatId)
        {
            await SendCurrentDiscountsList(chatId);
        }

        public async Task SendThreeHourDiscountsList(long chatId, List<ActiveDiscount> newDiscounts)
        {
            var settings = _db.GetUserSettings(chatId);
            string mainCurrency = settings.Currency;
            string lang = settings.Language;

            if (newDiscounts.Count == 0) return;

            string timeFrom = DateTime.Now.AddHours(-3).ToString("HH:mm");
            string timeTo = DateTime.Now.ToString("HH:mm");
            string message = $" {GetText(lang, "three_hour_title")} ({timeFrom} - {timeTo})\n\n━━━━━━━━━━━━━━━━━━━━━━━\n\n";

            int recordCount = 0;

            foreach (var d in newDiscounts)
            {
                DateTime end = DateTimeOffset.FromUnixTimeSeconds(d.DiscountExpiration).LocalDateTime;
                DateTime start = end.AddDays(-7);

                var tempGame = new SteamGame
                {
                    FinalPrice = d.FinalPrice,
                    Currency = d.Currency,
                    DiscountPercent = d.DiscountPercent,
                    OriginalPrice = d.OriginalPrice
                };

                var prices = _parser.GetAllPrices(tempGame);

                bool isRecord = _discountDb.IsRecordDiscount(d.AppId, d.DiscountPercent);
                if (isRecord) recordCount++;
                string marker = isRecord ? "🏆 " : "• ";

                decimal priceUAH = prices.uah;
                decimal priceUSD = prices.usd;
                decimal priceEUR = prices.eur;
                decimal priceJPY = prices.jpy;

                string priceString = "";
                if (mainCurrency == "UAH")
                    priceString = $"{priceUAH:F0}₴ | {priceUSD:F0}$ | {priceEUR:F0}€ | {priceJPY:F0}¥";
                else if (mainCurrency == "USD")
                    priceString = $"{priceUSD:F0}$ | {priceUAH:F0}₴ | {priceEUR:F0}€ | {priceJPY:F0}¥";
                else if (mainCurrency == "EUR")
                    priceString = $"{priceEUR:F0}€ | {priceUAH:F0}₴ | {priceUSD:F0}$ | {priceJPY:F0}¥";
                else
                    priceString = $"{priceJPY:F0}¥ | {priceUAH:F0}₴ | {priceUSD:F0}$ | {priceEUR:F0}€";

                string escapedName = System.Security.SecurityElement.Escape(d.Name);

                message += $"{marker}<a href=\"https://store.steampowered.com/app/{d.AppId}/\"><b>{escapedName}</b></a>\n";
                message += $"  🎯 <b>-{d.DiscountPercent}%</b> | {priceString}\n";
                message += $"  📅 <b>{GetText(lang, "from")} {start:dd.MM.yyyy HH:mm} - {GetText(lang, "to")} {end:dd.MM.yyyy HH:mm}</b>\n\n";

                if (message.Length > 3500)
                {
                    await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
                    message = "";
                }
            }

            if (message.Length > 0)
            {
                message += $"━━━━━━━━━━━━━━━━━━━━━━━\n";
                message += $"📊 {GetText(lang, "total_active")} {newDiscounts.Count}\n\n";
                message += $" {GetText(lang, "record_discount_explain")}\n";
                message += $" {GetText(lang, "regular_discount_explain")}";

                await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true });
            }
        }
    }
}