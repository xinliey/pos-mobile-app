using System.Globalization;

namespace DryLatexApp
{
    // what GET api/Print/daily-report sends back
    public class DailyReport
    {
        public DateTime Date { get; set; }
        public ReportTotals Normal { get; set; } = new ReportTotals();   // ขี้ยาง
        public ReportTotals Sheet { get; set; } = new ReportTotals();    // ยางแผ่น
        public List<ReportBill> Bills { get; set; } = new List<ReportBill>();
    }

    public class ReportTotals
    {
        public int Count { get; set; }
        public decimal Weight { get; set; }
        public decimal Amount { get; set; }
    }

    public class ReportBill
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Type { get; set; }
        public decimal NetWeight { get; set; }
        public string Price { get; set; } = "";
        public decimal Total { get; set; }
        public string Divide { get; set; } = "";
        public DateTime Time { get; set; }

        // ready-made text for the rows of the report list
        public string AmountText => ReportText.Money(Total);

        public string DetailText
        {
            get
            {
                string time = Time == DateTime.MinValue ? "--:--" : Time.ToString("HH:mm");
                string type = Type == 1 ? "ยางแผ่น" : "ขี้ยาง";
                string text = $"{time}  ·  {type}  ·  {ReportText.Weight(NetWeight)} กก × {Price} บ.";
                if (!string.IsNullOrEmpty(Divide) && Divide != "ไม่แบ่ง")
                    text += $"  ·  แบ่ง {Divide}";
                return text;
            }
        }
    }

    public static class ReportText
    {
        public static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture) + " บาท";

        public static string Weight(decimal kg) => kg.ToString("#,##0.##", CultureInfo.InvariantCulture);
    }
}
