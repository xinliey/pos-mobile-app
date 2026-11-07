using System.Globalization;

namespace DryLatexApp
{
    // what GET / POST api/Prices/today send back
    public class DailyPrices
    {
        public string Date { get; set; } = "";       // today, yyyy-MM-dd
        public bool IsSet { get; set; }              // today's prices were already saved (from any phone)
        public string? BasedOn { get; set; }         // when not set: the day the suggested prices come from
        public List<PriceItem> Prices { get; set; } = new List<PriceItem>();
    }

    public class PriceItem
    {
        public string LatexType { get; set; } = "";
        public decimal? Price { get; set; }          // the price in use (null = no price)
        public decimal? FirstPrice { get; set; }     // the first price set today, if it was changed since
        public string? Remark { get; set; }          // e.g. "changed at 10:32 (33.00)"
    }

    // today's prices, shared by the bill page (fills the price box) and the price page
    public static class PriceBook
    {
        public static DailyPrices? Today { get; private set; }

        public static async Task<DailyPrices> LoadAsync()
        {
            Today = await Api.GetAsync<DailyPrices>("api/Prices/today");
            return Today;
        }

        public static async Task<DailyPrices> SaveAsync(List<PriceItem> prices)
        {
            string body = await Api.PostAsync("api/Prices/today", new { Prices = prices });
            Today = System.Text.Json.JsonSerializer.Deserialize<DailyPrices>(body,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? Today;
            return Today!;
        }

        // today's price of one type, or null if today's prices aren't set (or that type has none)
        public static decimal? PriceOf(string type) =>
            Today is { IsSet: true } ? Today.Prices.FirstOrDefault(p => p.LatexType == type)?.Price : null;

        public static string Text(decimal price) => price.ToString("0.##", CultureInfo.InvariantCulture);

        // "07/11/2026" from "2026-11-07"
        public static string DayText(string? isoDate) =>
            DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d)
                ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : isoDate ?? "";
    }
}
