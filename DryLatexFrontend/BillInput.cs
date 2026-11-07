using System.Globalization;

namespace DryLatexApp
{
    public record BillNumbers(string Weight, string Bucket, string Deduct, string Price);

    // Same rules and INP-xx codes as the server (ValidateRequest in PrintController.cs).
    // Checked here first so the user gets an answer instantly, even when the server can't be reached.
    public static class BillInput
    {
        // kinds of ขี้ยาง (shape × grade), same list as DryLatexTypes.All on the server
        public static readonly string[] DryLatexTypes =
        {
            "จอกขาว", "จอกแห้ง", "จอกเหลือง",
            "ก้อนขาว", "ก้อนแห้ง", "ก้อนเหลือง",
            "เส้นขาว", "เส้นแห้ง",
        };

        public const string Sheet = "ยางแผ่น";

        // every type with a daily price: the ขี้ยาง kinds + ยางแผ่น
        public static readonly string[] PriceTypes = DryLatexTypes.Append(Sheet).ToArray();

        // a price typed in the daily price page: empty = not set, otherwise a number > 0
        public static bool TryReadPrice(string? text, out decimal? price)
        {
            price = null;
            if (string.IsNullOrWhiteSpace(text))
                return true;
            if (!TryRead(text, allowEmpty: false, out decimal value) || value <= 0)
                return false;
            price = value;
            return true;
        }

        // ขี้ยาง (type 0) must say which kind; ยางแผ่น (type 1) has none
        public static AppError? CheckDryLatexType(int type, string? kind)
        {
            if (type == 0 && (kind == null || !DryLatexTypes.Contains(kind)))
                return AppErrors.InvalidDryLatexType;
            return null;
        }

        // returns null when everything is fine, and the cleaned numbers to send
        public static AppError? Check(string? weightText, string? bucketText, string? deductText, string? priceText,
            out BillNumbers numbers)
        {
            numbers = new BillNumbers("", "", "", "");

            if (!TryRead(weightText, allowEmpty: false, out decimal weight) || weight <= 0)
                return AppErrors.InvalidWeight;
            if (!TryRead(bucketText, allowEmpty: true, out decimal bucket))
                return AppErrors.InvalidBucket;
            if (!TryRead(deductText, allowEmpty: false, out decimal deduct))
                return AppErrors.InvalidDeduct;
            if (!TryRead(priceText, allowEmpty: false, out decimal price) || price <= 0)
                return AppErrors.InvalidPrice;
            if (weight - bucket - deduct <= 0)
                return AppErrors.NetWeightTooLow;

            numbers = new BillNumbers(Text(weight), Text(bucket), Text(deduct), Text(price));
            return null;
        }

        // digits and one "." only: "12,5" is rejected instead of being read as 125
        private static bool TryRead(string? text, bool allowEmpty, out decimal value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
                return allowEmpty;
            return decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
        }

        private static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
