namespace DryLatexBackend
{
    public class PrintRequest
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
        // ยางเส้น / ยางขาว / ยางจอก for ขี้ยาง bills (Type 0), empty for ยางแผ่น
        public string? DryLatexType { get; set; }
      
    }
}
