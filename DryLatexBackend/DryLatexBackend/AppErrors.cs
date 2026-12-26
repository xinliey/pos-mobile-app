using System.Globalization;
using System.Text;
using MySql.Data.MySqlClient;

namespace DryLatexBackend
{
    // Every problem the server can report has a code. Full list + troubleshooting: ERROR_CODES.md
    //   PRN-xx  printer
    //   DB-xx   database
    //   INP-xx  wrong input from the phone
    //   SRV-xx  server program itself
    // (NET-xx and APP-xx are created by the phone app, not here)
    public record ErrorInfo(string Code, int Status, string Message, string[] Steps, bool ContactCreator);

    public static class Errors
    {
        // ---------- PRN: printer ----------
        public static readonly ErrorInfo PrinterOffline = new("PRN-01", 503,
            "เชื่อมต่อเครื่องปริ้นไม่ได้",
            new[]
            {
                "ตรวจดูว่าเครื่องปริ้นเปิดอยู่",
                "ตรวจดูว่าเครื่องปริ้นต่อ WiFi ของร้านอยู่",
                "ปิดเครื่องปริ้น รอ 10 วินาที แล้วเปิดใหม่ รออีก 30 วินาทีแล้วลองอีกครั้ง",
            }, false);

        public static readonly ErrorInfo PrinterDropped = new("PRN-02", 503,
            "การเชื่อมต่อเครื่องปริ้นหลุดระหว่างพิมพ์",
            new[]
            {
                "ตรวจดูว่ากระดาษไม่หมด และปิดฝาเครื่องปริ้นสนิท",
                "ทิ้งใบเสร็จที่ออกมาจากครั้งนี้ทั้งหมด ไม่ว่าครบหรือไม่ครบ",
                "ลองปริ้นอีกครั้ง",
            }, false);

        public static readonly ErrorInfo PrinterBusy = new("PRN-03", 503,
            "เครื่องปริ้นกำลังพิมพ์งานอื่นอยู่นานเกินไป",
            new[]
            {
                "รอให้เครื่องปริ้นพิมพ์งานก่อนหน้าให้เสร็จ",
                "ถ้าเครื่องปริ้นไม่ขยับเลย ให้ตรวจกระดาษและฝาเครื่อง แล้วปิด-เปิดเครื่องปริ้น",
                "ลองปริ้นอีกครั้ง",
            }, false);

        // ---------- DB: database ----------
        public static readonly ErrorInfo DatabaseOffline = new("DB-01", 503,
            "เชื่อมต่อฐานข้อมูลไม่ได้",
            new[]
            {
                "ตรวจดูว่าคอมพิวเตอร์เซิร์ฟเวอร์เปิดอยู่",
                "รีสตาร์ทคอมพิวเตอร์เซิร์ฟเวอร์ รอ 3 นาทีให้โปรแกรมเซิร์ฟเวอร์เปิดเอง",
                "ลองอีกครั้ง",
            }, false);

        public static readonly ErrorInfo DatabaseLogin = new("DB-02", 500,
            "เซิร์ฟเวอร์เข้าฐานข้อมูลไม่ได้ (รหัสผ่านหรือการตั้งค่าไม่ถูกต้อง)",
            Array.Empty<string>(), true);

        public static readonly ErrorInfo DatabaseQuery = new("DB-03", 500,
            "ฐานข้อมูลทำงานผิดพลาด",
            new[] { "ลองอีกครั้ง 1 ครั้ง" }, true);

        public static readonly ErrorInfo BillNotFound = new("DB-04", 404,
            "ไม่พบบิลนี้ อาจถูกลบไปแล้ว",
            new[] { "กลับไปหน้ารายการบิลเพื่อโหลดรายการใหม่" }, false);

        public static readonly ErrorInfo PrintedButNotSaved = new("DB-05", 500,
            "ปริ้นใบเสร็จแล้ว แต่บันทึกบิลลงฐานข้อมูลไม่สำเร็จ",
            new[]
            {
                "อย่ากดปริ้นซ้ำ ใบเสร็จออกไปแล้ว",
                "จดรายละเอียดบิลนี้ไว้ (ชื่อ น้ำหนัก ราคา) เพื่อลงบันทึกทีหลัง",
                "ตรวจดูว่าคอมพิวเตอร์เซิร์ฟเวอร์ทำงานปกติ",
            }, true);

        // ---------- INP: wrong input ----------
        public static readonly ErrorInfo InvalidWeight = new("INP-01", 400,
            "น้ำหนักไม่ถูกต้อง",
            new[] { "กรอกน้ำหนักเป็นตัวเลขที่มากกว่า 0 เช่น 125.5" }, false);

        public static readonly ErrorInfo InvalidBucket = new("INP-02", 400,
            "หักถัง/เข่งไม่ถูกต้อง",
            new[] { "กรอกเป็นตัวเลข 0 ขึ้นไป หรือเว้นว่างไว้ถ้าไม่หัก" }, false);

        public static readonly ErrorInfo InvalidDeduct = new("INP-03", 400,
            "หักไม่ถูกต้อง",
            new[] { "กรอกเป็นตัวเลข 0 ขึ้นไป (ถ้าไม่หักให้ใส่ 0)" }, false);

        public static readonly ErrorInfo InvalidPrice = new("INP-04", 400,
            "ราคาไม่ถูกต้อง",
            new[] { "กรอกราคาเป็นตัวเลขที่มากกว่า 0 เช่น 45.50" }, false);

        public static readonly ErrorInfo NetWeightTooLow = new("INP-05", 400,
            "น้ำหนักหลังหักเหลือ 0 หรือติดลบ",
            new[] { "ตรวจดูว่า หักถัง/เข่ง + หัก รวมกันน้อยกว่าน้ำหนัก" }, false);

        public static readonly ErrorInfo InvalidDivide = new("INP-06", 400,
            "รูปแบบการแบ่งเงินไม่ถูกต้อง",
            new[] { "เลือก ไม่แบ่ง, 6/4 หรือ 5/5" }, false);

        public static readonly ErrorInfo BadRequest = new("INP-07", 400,
            "ข้อมูลที่ส่งมาไม่ครบหรือรูปแบบไม่ถูกต้อง",
            new[] { "ตรวจดูว่ากรอกทุกช่องแล้ว แล้วลองใหม่" }, false);

        public static readonly ErrorInfo InvalidDryLatexType = new("INP-08", 400,
            "ยังไม่ได้เลือกชนิดขี้ยาง",
            new[] { "เลือกชนิดขี้ยาง เช่น จอกขาว, ก้อนแห้ง หรือ เส้นขาว" }, false);

        public static readonly ErrorInfo InvalidDateRange = new("INP-09", 400,
            "ช่วงวันที่ไม่ถูกต้อง",
            new[] { "วันเริ่มต้องไม่เกินวันสุดท้าย", "เลือกช่วงไม่เกิน 1 ปี" }, false);

        // ---------- SRV: server program ----------
        public static readonly ErrorInfo Unexpected = new("SRV-01", 500,
            "เซิร์ฟเวอร์เกิดข้อผิดพลาดที่ไม่คาดคิด",
            new[] { "ลองอีกครั้ง 1 ครั้ง" }, true);

        // the database is missing a column this version needs (e.g. DryLatexType)
        public static readonly ErrorInfo SchemaOutdated = new("SRV-03", 500,
            "ฐานข้อมูลยังไม่ได้อัปเดตให้ตรงกับโปรแกรมเวอร์ชันนี้",
            new[] { "รีสตาร์ทคอมพิวเตอร์เซิร์ฟเวอร์ แล้วรอ 3 นาที (เซิร์ฟเวอร์จะพยายามอัปเดตฐานข้อมูลเองตอนเปิด)" }, true);

        // only written to the console and log file: the server can't start, so the phone sees NET-01
        public static readonly ErrorInfo ConfigMissing = new("SRV-02", 500,
            "Missing ConnectionStrings:LatexDb. Create appsettings.Local.json next to appsettings.json (see appsettings.Local.example.json).",
            Array.Empty<string>(), true);

        // the JSON the phone receives for every error
        public static object ToResponse(ErrorInfo error, string? note) => new
        {
            code = error.Code,
            message = error.Message,
            steps = error.Steps,
            note,
            contactCreator = error.ContactCreator,
        };
    }

    public class AppException : Exception
    {
        public ErrorInfo Error { get; }

        // extra line shown to the user, e.g. "the bill was saved, only printing failed"
        public string? Note { get; set; }

        // technical detail for the log file only
        public string? Detail { get; }

        public AppException(ErrorInfo error, Exception? inner = null, string? detail = null)
            : base($"{error.Code} {error.Message}", inner)
        {
            Error = error;
            Detail = detail;
        }
    }

    // logs/errors-yyyy-MM-dd.log next to the server program: send this file to the creator when asked
    public static class ErrorLog
    {
        private static readonly object _lock = new object();

        public static string Folder => Path.Combine(AppContext.BaseDirectory, "logs");

        public static void Write(string code, string where, string? detail, Exception? ex)
        {
            try
            {
                var text = new StringBuilder();
                text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {code}  {where}");
                if (!string.IsNullOrEmpty(detail))
                    text.AppendLine("    detail: " + detail);
                if (ex != null)
                    text.AppendLine("    " + ex.ToString().Replace("\n", "\n    "));

                Append("errors", text.ToString());
                Console.WriteLine($"[{code}] {where} {detail} {ex?.Message}");
            }
            catch
            {
                // logging must never break the request
            }
        }

        // logs/printer-yyyy-MM-dd.log: every print job, also the ones that work
        public static void Printer(string line)
        {
            try
            {
                Append("printer", $"{DateTime.Now:HH:mm:ss.fff}  {line}{Environment.NewLine}");
            }
            catch
            {
                // logging must never stop a receipt
            }
        }

        private static void Append(string name, string text)
        {
            // invariant: a Thai Windows would otherwise name the file with the Buddhist year (2569)
            string day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            lock (_lock)
            {
                Directory.CreateDirectory(Folder);
                try
                {
                    File.AppendAllText(Path.Combine(Folder, $"{name}-{day}.log"), text);
                }
                catch (IOException)
                {
                    // someone has the file open in a program that locks it (Word, Excel)
                    File.AppendAllText(Path.Combine(Folder, $"{name}-{day}-2.log"), text);
                }
            }
        }
    }

    // turns every exception into { code, message, steps, note, contactCreator } and logs it
    public class ErrorMiddleware
    {
        private readonly RequestDelegate _next;

        public ErrorMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                ErrorInfo error;
                string? note = null;
                string? detail = null;

                switch (ex)
                {
                    case AppException app:
                        error = app.Error;
                        note = app.Note;
                        detail = app.Detail;
                        break;
                    case MySqlException db when db.Number == 1042: // unable to connect to MySQL
                        error = Errors.DatabaseOffline;
                        break;
                    case MySqlException db when db.Number == 1044 || db.Number == 1045 || db.Number == 1049: // access denied / unknown database
                        error = Errors.DatabaseLogin;
                        break;
                    case MySqlException db when db.Number == 1054 || db.Number == 1146: // unknown column / table: database not upgraded for this version
                        error = Errors.SchemaOutdated;
                        break;
                    case MySqlException:
                        error = Errors.DatabaseQuery;
                        break;
                    default:
                        error = Errors.Unexpected;
                        break;
                }

                ErrorLog.Write(error.Code, $"{context.Request.Method} {context.Request.Path}", detail, ex);

                if (context.Response.HasStarted)
                    throw;

                context.Response.Clear();
                context.Response.StatusCode = error.Status;
                await context.Response.WriteAsJsonAsync(Errors.ToResponse(error, note));
            }
        }
    }
}
