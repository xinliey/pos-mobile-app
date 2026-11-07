using System.Globalization;

namespace DryLatexApp
{
    public class Bill
    {
        public int Id { get; set; }

        public string Name { get; set; }
        public string TotalWeight { get; set; }
        //public string Weight { get; set; }
        public string Bucket { get; set; }
        public string Deduct { get; set; }
        public string Price { get; set; }
        public string Total { get; set; }
        public string Divide { get; set; }
        public int Type { get; set; }
        // จอกขาว, ก้อนแห้ง, ... for ขี้ยาง, empty for ยางแผ่น and for bills saved before it was recorded
        public string? DryLatexType { get; set; }

        // ready-made text for the cards in the edit lists
        public string DryLatexTypeText => string.IsNullOrWhiteSpace(DryLatexType) ? "ไม่ระบุ" : DryLatexType;
        public string WeightText => $"{TotalWeight} กก";
        public string PriceText => $"{Price} บาท/กก";
        public string TotalText =>
            decimal.TryParse(Total, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal total)
                ? ReportText.Money(total)
                : $"{Total} บาท";
      
    }
}
