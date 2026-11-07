using System.Globalization;

namespace DryLatexApp
{
    // what GET api/Print/daily-report sends back
    public class DailyReport
    {
        public DateTime Date { get; set; }
        public ReportTotals Normal { get; set; } = new ReportTotals();   // ขี้ยาง
        public ReportTotals Sheet { get; set; } = new ReportTotals();    // ยางแผ่น
        public List<KindTotals> DryLatexTypes { get; set; } = new List<KindTotals>();   // ขี้ยาง split by kind
        public List<ReportBill> Bills { get; set; } = new List<ReportBill>();
    }

    public class ReportTotals
    {
        public int Count { get; set; }
        public decimal Weight { get; set; }
        public decimal Amount { get; set; }
    }

    // one kind of ขี้ยาง (ยางเส้น / ยางขาว / ยางจอก / ไม่ระบุ)
    public class KindTotals : ReportTotals
    {
        public string Name { get; set; } = "";
    }

    // one bill row: today's report (daily-report) and the history tab (bills?from=&to=)
    public class ReportBill
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Type { get; set; }
        public string DryLatexType { get; set; } = "";
        public string TotalWeight { get; set; } = "";
        public decimal NetWeight { get; set; }
        public string Price { get; set; } = "";
        public decimal Total { get; set; }
        public string Divide { get; set; } = "";
        public DateTime Time { get; set; }

        // "ยางแผ่น", "ยางเส้น", "ยางขาว", "ยางจอก" or "ไม่ระบุ" (old ขี้ยาง bills): what the totals group by
        public string KindName => Type == 1 ? "ยางแผ่น"
            : BillInput.DryLatexTypes.Contains(DryLatexType) ? DryLatexType : "ไม่ระบุ";

        public string TypeText => Type == 1 ? "ยางแผ่น" : $"ขี้ยาง ({KindName})";

        // ready-made text for the rows of the report list
        public string AmountText => ReportText.Money(Total);

        public string DetailText
        {
            get
            {
                string time = Time == DateTime.MinValue ? "--:--" : Time.ToString("HH:mm");
                return $"{time}  ·  {Details}";
            }
        }

        // history rows span many days, so they show the date too
        public string HistoryDetailText
        {
            get
            {
                string when = Time == DateTime.MinValue ? "--" : Time.ToString("dd/MM/yyyy HH:mm");
                return $"{when}  ·  {Details}";
            }
        }

        private string Details
        {
            get
            {
                // scale weight and net weight, so a search for the weight on the scale makes sense
                string weight = string.IsNullOrWhiteSpace(TotalWeight)
                    ? $"{ReportText.Weight(NetWeight)} กก"
                    : $"{TotalWeight} กก (สุทธิ {ReportText.Weight(NetWeight)})";
                string text = $"{TypeText}  ·  {weight} × {Price} บ.";
                if (!string.IsNullOrEmpty(Divide) && Divide != "ไม่แบ่ง")
                    text += $"  ·  แบ่ง {Divide}";
                return text;
            }
        }

        // what the history search box looks in: name, weight (before and after deductions) and type
        public bool Matches(string search)
        {
            string s = search.Trim();
            if (s.Length == 0)
                return true;
            return (Name ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)
                || (TotalWeight ?? "").Contains(s)
                || ReportText.Weight(NetWeight).Replace(",", "").Contains(s)
                || TypeText.Contains(s);
        }
    }

    public static class ReportText
    {
        public static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture) + " บาท";

        public static string Weight(decimal kg) => kg.ToString("#,##0.##", CultureInfo.InvariantCulture);
    }
}
