using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SteamDiscountBot
{
    public class SteamGame
    {
        public int AppId { get; set; }
        public string Name { get; set; } = "";
        public int DiscountPercent { get; set; }
        public decimal FinalPrice { get; set; }
        public decimal OriginalPrice { get; set; }
        public string Currency { get; set; } = "USD";
        public long DiscountExpiration { get; set; }
    }

    public class SteamParser
    {
        private HttpClient _httpClient;
        private DiscountDatabase _discountDb;

        private readonly Dictionary<string, decimal> _rates = new()
        {
            ["USD"] = 1m,
            ["EUR"] = 0.92m,
            ["UAH"] = 41.5m,
            ["JPY"] = 154.2m
        };

        public SteamParser(DiscountDatabase discountDb)
        {
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
            _discountDb = discountDb;
        }

        public async Task<List<SteamGame>> GetCurrentDiscountsAsync()
        {
            var games = new List<SteamGame>();
            try
            {
                string url = "https://store.steampowered.com/api/featuredcategories";
                string response = await _httpClient.GetStringAsync(url);
                JObject json = JObject.Parse(response);

                var sources = new[] { json["specials"]?["items"], json["top_sellers"]?["items"], json["new_releases"]?["items"] };
                foreach (var source in sources)
                {
                    if (source != null)
                    {
                        foreach (var item in source)
                        {
                            var game = ParseGame(item);
                            if (game != null && game.DiscountPercent > 0) games.Add(game);
                        }
                    }
                }
            }
            catch (Exception ex) { Console.WriteLine($"Помилка: {ex.Message}"); }
            return games;
        }

        private SteamGame? ParseGame(JToken item)
        {
            try
            {
                int discount = item["discount_percent"]?.Value<int>() ?? 0;
                if (discount == 0) return null;

                string currency = item["currency"]?.Value<string>() ?? "USD";
                string name = item["name"]?.Value<string>() ?? "Unknown";

                int finalPriceRaw = item["final_price"]?.Value<int>() ?? 0;
                int originalPriceRaw = item["original_price"]?.Value<int>() ?? 0;

                decimal finalPrice = finalPriceRaw / 100m;
                decimal originalPrice = originalPriceRaw / 100m;

                return new SteamGame
                {
                    AppId = item["id"]?.Value<int>() ?? 0,
                    Name = name,
                    DiscountPercent = discount,
                    FinalPrice = finalPrice,
                    OriginalPrice = originalPrice,
                    Currency = currency,
                    DiscountExpiration = item["discount_expiration"]?.Value<long>() ?? 0
                };
            }
            catch { return null; }
        }

        public decimal ConvertPrice(decimal price, string fromCurrency, string toCurrency)
        {
            if (fromCurrency == toCurrency) return price;

            decimal priceInUSD;

            if (fromCurrency == "USD")
            {
                priceInUSD = price;
            }
            else
            {
                priceInUSD = fromCurrency switch
                {
                    "EUR" => price / 0.92m,
                    "UAH" => price / 41.5m,
                    "JPY" => price / 154.2m,
                    "GBP" => price / 0.79m,
                    "RUB" => price / 90.0m,
                    "CNY" => price / 7.25m,
                    "KRW" => price / 1350m,
                    "BRL" => price / 5.2m,
                    "CAD" => price / 1.36m,
                    "AUD" => price / 1.5m,
                    "HKD" => price / 7.83m,
                    "IDR" => price / 16000m,
                    "TRY" => price / 32.0m,
                    "INR" => price / 83.0m,
                    "SGD" => price / 1.35m,
                    "THB" => price / 36.5m,
                    "MYR" => price / 4.7m,
                    "PHP" => price / 58.0m,
                    "TWD" => price / 32.0m,
                    "ZAR" => price / 19.0m,
                    "PLN" => price / 4.0m,
                    "CZK" => price / 23.0m,
                    "SEK" => price / 10.5m,
                    "NOK" => price / 10.7m,
                    "DKK" => price / 6.9m,
                    _ => price
                };
            }

            decimal result = toCurrency switch
            {
                "USD" => priceInUSD,
                "EUR" => priceInUSD * 0.92m,
                "UAH" => priceInUSD * 41.5m,
                "JPY" => priceInUSD * 154.2m,
                _ => priceInUSD
            };

            return Math.Round(result, 0);
        }

        public (decimal uah, decimal usd, decimal eur, decimal jpy) GetAllPrices(SteamGame game)
        {
            string fromCurrency = game.Currency;
            decimal discountedPrice = game.FinalPrice;

            return (
                uah: ConvertPrice(discountedPrice, fromCurrency, "UAH"),
                usd: ConvertPrice(discountedPrice, fromCurrency, "USD"),
                eur: ConvertPrice(discountedPrice, fromCurrency, "EUR"),
                jpy: ConvertPrice(discountedPrice, fromCurrency, "JPY")
            );
        }

        public string GetCurrencySymbol(string currency) => currency switch
        {
            "USD" => "$",
            "EUR" => "€",
            "UAH" => "₴",
            "JPY" => "¥",
            _ => ""
        };
    }
}