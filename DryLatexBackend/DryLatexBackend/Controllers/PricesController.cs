using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;

namespace DryLatexBackend.Controllers
{
    // Daily price for each type of rubber (table latexapp.dailyprice, see DatabaseSchema).
    // The app asks for today's prices when the day starts, pre-filled with the last day that had prices,
    // and fills the price box on the bill page when a type is picked.
    [ApiController]
    [Route("api/[controller]")]
    public class PricesController : ControllerBase
    {
        private readonly string _connString;

        public PricesController(IConfiguration configuration)
        {
            _connString = configuration.GetConnectionString("LatexDb")!;
        }

        // today's prices; when nobody has set them yet (isSet = false) the prices are the suggestion
        // from the last day that had prices (basedOn)
        [HttpGet("today")]
        public IActionResult Today()
        {
            return Ok(LoadToday());
        }

        // saves today's prices. The first price of the day for a type goes in Price; changing it later keeps
        // Price, puts the new price in ChangedPrice and adds "changed at HH:mm (price)" to Remark.
        [HttpPost("today")]
        public IActionResult SaveToday([FromBody] PriceSaveRequest request)
        {
            // check everything before writing anything
            var wanted = new Dictionary<string, decimal>();
            foreach (PriceItem item in request.Prices ?? new List<PriceItem>())
            {
                if (item.LatexType == null || !DryLatexTypes.PriceTypes.Contains(item.LatexType))
                    throw new AppException(Errors.BadRequest, detail: $"unknown latex type '{item.LatexType}'");
                if (item.Price == null)
                    continue;   // left empty = no price for this type
                if (item.Price <= 0 || item.Price > 100000)
                    throw new AppException(Errors.InvalidPrice, detail: $"{item.LatexType}={item.Price}") { Note = $"ชนิด: {item.LatexType}" };
                wanted[item.LatexType] = decimal.Round(item.Price.Value, 2, MidpointRounding.AwayFromZero);
            }

            DateTime today = DateTime.Today;
            string now = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);

            using (var conn = new MySqlConnection(_connString))
            {
                conn.Open();
                using var tx = conn.BeginTransaction();

                Dictionary<string, PriceRow> current = ReadDay(conn, tx, today).ToDictionary(r => r.Type);
                foreach (var (type, price) in wanted)
                {
                    if (!current.TryGetValue(type, out PriceRow? row))
                    {
                        using var insert = new MySqlCommand(
                            "INSERT INTO latexapp.dailyprice (PriceDate, LatexType, Price) VALUES (@date, @type, @price);", conn, tx);
                        insert.Parameters.AddWithValue("@date", today);
                        insert.Parameters.AddWithValue("@type", type);
                        insert.Parameters.AddWithValue("@price", price);
                        insert.ExecuteNonQuery();
                    }
                    else if (row.Effective != price)
                    {
                        // changed later in the day: the first price stays, the change gets its own column + time
                        using var update = new MySqlCommand(
                            @"UPDATE latexapp.dailyprice
                              SET ChangedPrice = @price, Remark = CONCAT_WS('; ', Remark, @remark)
                              WHERE PriceDate = @date AND LatexType = @type;", conn, tx);
                        update.Parameters.AddWithValue("@price", price);
                        update.Parameters.AddWithValue("@remark", $"changed at {now} ({price.ToString("0.00", CultureInfo.InvariantCulture)})");
                        update.Parameters.AddWithValue("@date", today);
                        update.Parameters.AddWithValue("@type", type);
                        update.ExecuteNonQuery();
                    }
                }

                // keep 7 days of prices: today and the 6 days before
                using (var cleanup = new MySqlCommand("DELETE FROM latexapp.dailyprice WHERE PriceDate < @keepFrom;", conn, tx))
                {
                    cleanup.Parameters.AddWithValue("@keepFrom", today.AddDays(-6));
                    cleanup.ExecuteNonQuery();
                }

                tx.Commit();
            }

            return Ok(LoadToday());
        }

        private object LoadToday()
        {
            DateTime today = DateTime.Today;
            List<PriceRow> rows;
            DateTime? basedOn = null;

            using (var conn = new MySqlConnection(_connString))
            {
                conn.Open();
                rows = ReadDay(conn, null, today);
                if (rows.Count == 0)
                {
                    // not set yet today: suggest the last day that has prices (the table keeps 7 days)
                    using var last = new MySqlCommand("SELECT MAX(PriceDate) FROM latexapp.dailyprice WHERE PriceDate < @today;", conn);
                    last.Parameters.AddWithValue("@today", today);
                    if (last.ExecuteScalar() is DateTime lastDay)
                    {
                        basedOn = lastDay;
                        rows = ReadDay(conn, null, lastDay);
                    }
                }
            }

            bool isSet = basedOn == null && rows.Count > 0;
            return new
            {
                date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                isSet,
                basedOn = basedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                prices = DryLatexTypes.PriceTypes.Select(type =>
                {
                    PriceRow? row = rows.FirstOrDefault(r => r.Type == type);
                    return new
                    {
                        latexType = type,
                        price = row?.Effective,
                        firstPrice = isSet ? row?.Price : null,
                        remark = isSet ? row?.Remark : null,
                    };
                }).ToList(),
            };
        }

        private static List<PriceRow> ReadDay(MySqlConnection conn, MySqlTransaction? tx, DateTime day)
        {
            var rows = new List<PriceRow>();
            using var cmd = new MySqlCommand(
                "SELECT LatexType, Price, ChangedPrice, Remark FROM latexapp.dailyprice WHERE PriceDate = @date;", conn, tx);
            cmd.Parameters.AddWithValue("@date", day);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new PriceRow(
                    reader["LatexType"].ToString() ?? "",
                    Convert.ToDecimal(reader["Price"], CultureInfo.InvariantCulture),
                    reader["ChangedPrice"] is DBNull ? null : Convert.ToDecimal(reader["ChangedPrice"], CultureInfo.InvariantCulture),
                    reader["Remark"] is DBNull ? null : reader["Remark"].ToString()));
            }
            return rows;
        }

        private record PriceRow(string Type, decimal Price, decimal? ChangedPrice, string? Remark)
        {
            // the price in use: the latest change, or the first price if never changed
            public decimal Effective => ChangedPrice ?? Price;
        }
    }

    public class PriceSaveRequest
    {
        public List<PriceItem>? Prices { get; set; }
    }

    public class PriceItem
    {
        public string? LatexType { get; set; }
        public decimal? Price { get; set; }
    }
}
