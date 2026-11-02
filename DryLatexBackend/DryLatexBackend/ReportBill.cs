namespace DryLatexBackend
{
    // one row of the daily report (GET api/Print/daily-report)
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
    }
}
