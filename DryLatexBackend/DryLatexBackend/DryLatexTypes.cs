using MySql.Data.MySqlClient;

namespace DryLatexBackend
{
    // the kinds of ขี้ยาง (dry latex) a bill can be: shape × grade. ยางแผ่น bills have no kind.
    // Same list as BillInput.DryLatexTypes in the app.
    public static class DryLatexTypes
    {
        public static readonly string[] All =
        {
            "จอกขาว", "จอกแห้ง", "จอกเหลือง",
            "ก้อนขาว", "ก้อนแห้ง", "ก้อนเหลือง",
            "เส้นขาว", "เส้นแห้ง",
        };

        public const string Sheet = "ยางแผ่น";

        // every type that has a daily price: the ขี้ยาง kinds + ยางแผ่น
        public static readonly string[] PriceTypes = All.Append(Sheet).ToArray();

        // bills saved before the kind was recorded
        public const string Unknown = "ไม่ระบุ";

        public static bool IsValid(string? kind) => kind != null && All.Contains(kind);
    }

    // Adds database columns/tables that newer versions of the server need. Safe to run on every start.
    // (Same changes by hand: Database/001-add-dry-latex-type.sql and Database/002-add-daily-price.sql)
    public static class DatabaseSchema
    {
        public static void Upgrade(string connString)
        {
            try
            {
                using var conn = new MySqlConnection(connString);
                conn.Open();

                // daily price per type of rubber; see PricesController
                using var prices = new MySqlCommand(DailyPriceTable, conn);
                prices.ExecuteNonQuery();

                using var check = new MySqlCommand(
                    @"SELECT COUNT(*) FROM information_schema.COLUMNS
                      WHERE TABLE_SCHEMA = 'latexapp' AND TABLE_NAME = 'drylatexsum' AND COLUMN_NAME = 'DryLatexType';", conn);
                if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                {
                    using var alter = new MySqlCommand(
                        "ALTER TABLE latexapp.drylatexsum ADD COLUMN DryLatexType VARCHAR(20) NULL;", conn);
                    alter.ExecuteNonQuery();
                    Console.WriteLine("database: added column drylatexsum.DryLatexType");
                }
            }
            catch (Exception ex)
            {
                // the server still starts; requests that need the column/table will answer SRV-03
                ErrorLog.Write(Errors.SchemaOutdated.Code, "startup",
                    "could not upgrade the database, run Database/001-add-dry-latex-type.sql and Database/002-add-daily-price.sql", ex);
            }
        }

        // Price = the first price set that day. A later change goes to ChangedPrice (the price used from then on)
        // and is noted in Remark, e.g. "changed at 10:32 (33.00)". Only the last 7 days are kept.
        public const string DailyPriceTable = @"CREATE TABLE IF NOT EXISTS latexapp.dailyprice (
            PriceDate DATE NOT NULL,
            LatexType VARCHAR(20) NOT NULL,
            Price DECIMAL(10,2) NOT NULL,
            ChangedPrice DECIMAL(10,2) NULL,
            Remark VARCHAR(500) NULL,
            CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (PriceDate, LatexType)
        ) DEFAULT CHARSET = utf8mb4;";
    }
}
