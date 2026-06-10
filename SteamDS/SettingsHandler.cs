using System;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SteamDiscountBot
{
    public class SettingsHandler
    {
        private TelegramBotClient _bot;
        private Database _db;
        private BotHandler _botHandler;

        public SettingsHandler(TelegramBotClient botClient, Database database, BotHandler botHandler)
        {
            _bot = botClient;
            _db = database;
            _botHandler = botHandler;
        }

        public async Task ShowSettings(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            string languageName = GetLanguageDisplayName(settings.Language);
            string message = $"{GetText(lang, "settings_title")}\n\n" +
                $"━━━━━━━━━━━━━━━━━━━━━━━\n" +
                $"🌐 {GetText(lang, "language")} {languageName}\n" +
                $"💰 {GetText(lang, "currency")} {settings.Currency}\n\n" +
                $"━━━━━━━━━━━━━━━━━━━━━━━\n" +
                $"{GetText(lang, "select_option")}\n\n" +
                $"<i>{GetText(lang, "language_note")}</i>\n" +
                $"<i>{GetText(lang, "currency_note")}</i>";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🌐 Change language", "lang"),
                        InlineKeyboardButton.WithCallbackData("💰 Change currency", "currency") },
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Back", "back") }
            });

            await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, replyMarkup: keyboard);
        }

        public async Task ShowLanguageMenu(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🇺🇦 Ukrainian", "set_uk"),
                        InlineKeyboardButton.WithCallbackData("🇬🇧 English", "set_en") },
                new[] { InlineKeyboardButton.WithCallbackData("🇯🇵 Japanese", "set_ja"),
                        InlineKeyboardButton.WithCallbackData("🔙 Back", "back") }
            });

            await _bot.SendMessage(chatId, GetText(lang, "select_language"), replyMarkup: keyboard);
        }

        public async Task ShowCurrencyMenu(long chatId)
        {
            var settings = _db.GetUserSettings(chatId);
            string lang = settings.Language;

            string message = $"{GetText(lang, "select_currency")}\n\n" +
                $"<i>{GetText(lang, "currency_priority_note")}</i>";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🇺🇦 Hryvnia (₴)", "set_UAH"),
                        InlineKeyboardButton.WithCallbackData("💵 Dollar ($)", "set_USD") },
                new[] { InlineKeyboardButton.WithCallbackData("💶 Euro (€)", "set_EUR"),
                        InlineKeyboardButton.WithCallbackData("🇯🇵 Yen (¥)", "set_JPY") },
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Back", "back") }
            });

            await _bot.SendMessage(chatId, message, parseMode: ParseMode.Html, replyMarkup: keyboard);
        }

        public async Task HandleCallbackQuery(CallbackQuery callback)
        {
            if (callback.Message == null) return;
            long chatId = callback.Message.Chat.Id;
            string data = callback.Data ?? "";

            if (data == "lang")
                await ShowLanguageMenu(chatId);
            else if (data == "currency")
                await ShowCurrencyMenu(chatId);
            else if (data == "back")
                await ShowSettings(chatId);
            else if (data == "set_uk")
            {
                _db.SetLanguage(chatId, "uk");
                _db.SetCurrency(chatId, "UAH");
                await _botHandler.RefreshMenu(chatId, callback.From.FirstName ?? "");
                await ShowSettings(chatId);
            }
            else if (data == "set_en")
            {
                _db.SetLanguage(chatId, "en");
                _db.SetCurrency(chatId, "USD");
                await _botHandler.RefreshMenu(chatId, callback.From.FirstName ?? "");
                await ShowSettings(chatId);
            }
            else if (data == "set_ja")
            {
                _db.SetLanguage(chatId, "ja");
                _db.SetCurrency(chatId, "JPY");
                await _botHandler.RefreshMenu(chatId, callback.From.FirstName ?? "");
                await ShowSettings(chatId);
            }
            else if (data.StartsWith("set_"))
            {
                string currency = data.Substring(4);
                _db.SetCurrency(chatId, currency);
                var settings = _db.GetUserSettings(chatId);
                string lang = settings.Language;
                string msg = lang == "uk" ? $"✅ Валюту змінено на {currency}!" : $"✅ Currency changed to {currency}!";
                await _bot.AnswerCallbackQuery(callback.Id, msg, true);
                await ShowSettings(chatId);
            }

            try { await _bot.DeleteMessage(chatId, callback.Message.MessageId); } catch { }
        }

        private string GetLanguageDisplayName(string code)
        {
            return code == "uk" ? "Ukrainian" : (code == "en" ? "English" : "Japanese");
        }

        private string GetText(string lang, string key)
        {
            var texts = new Dictionary<string, Dictionary<string, string>>
            {
                ["uk"] = new()
                {
                    ["settings_title"] = "⚙️ НАЛАШТУВАННЯ БОТА",
                    ["language"] = "Мова:",
                    ["currency"] = "Валюта:",
                    ["select_option"] = "Виберіть дію:",
                    ["language_note"] = "🌐 Після зміни мови меню оновиться автоматично",
                    ["currency_note"] = "💰 Основна валюта визначає, яка валюта буде першою в списку цін.",
                    ["select_language"] = "🌐 Виберіть мову:",
                    ["select_currency"] = "💰 Виберіть основну валюту:",
                    ["currency_priority_note"] = "📌 Ця валюта буде показуватися ПЕРШОЮ у списку цін поруч з кожною грою.",
                    ["active_discounts_btn"] = "📋 Активні знижки",
                    ["stats_btn"] = "🎮 Статистика бота",
                    ["settings_btn"] = "⚙️ Налаштування",
                    ["about_btn"] = "❓ Про бота",
                    ["unsubscribe_btn"] = "🔕 Відписатися"
                },
                ["en"] = new()
                {
                    ["settings_title"] = "⚙️ BOT SETTINGS",
                    ["language"] = "Language:",
                    ["currency"] = "Currency:",
                    ["select_option"] = "Select action:",
                    ["language_note"] = "🌐 After changing the language, the menu will update automatically",
                    ["currency_note"] = "💰 The main currency determines which currency will be first in the price list.",
                    ["select_language"] = "🌐 Select language:",
                    ["select_currency"] = "💰 Select main currency:",
                    ["currency_priority_note"] = "📌 This currency will be shown FIRST in the price list next to each game.",
                    ["active_discounts_btn"] = "📋 Active discounts",
                    ["stats_btn"] = "🎮 Bot statistics",
                    ["settings_btn"] = "⚙️ Settings",
                    ["about_btn"] = "❓ About bot",
                    ["unsubscribe_btn"] = "🔕 Unsubscribe"
                },
                ["ja"] = new()
                {
                    ["settings_title"] = "⚙️ ボット設定",
                    ["language"] = "言語:",
                    ["currency"] = "通貨:",
                    ["select_option"] = "アクションを選択:",
                    ["language_note"] = "🌐 言語変更後、メニューは自動的に更新されます",
                    ["currency_note"] = "💰 主な通貨は、価格リストの最初に表示される通貨を決定します。",
                    ["select_language"] = "🌐 言語を選択:",
                    ["select_currency"] = "💰 主な通貨を選択:",
                    ["currency_priority_note"] = "📌 この通貨は、各ゲームの横にある価格リストの最初に表示されます。",
                    ["active_discounts_btn"] = "📋 アクティブな割引",
                    ["stats_btn"] = "🎮 ボット統計",
                    ["settings_btn"] = "⚙️ 設定",
                    ["about_btn"] = "❓ ボットについて",
                    ["unsubscribe_btn"] = "🔕 登録解除"
                }
            };
            return texts.GetValueOrDefault(lang)?.GetValueOrDefault(key) ?? texts["en"].GetValueOrDefault(key) ?? key;
        }
    }
}