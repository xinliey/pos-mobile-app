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
            "หาเครื่องปริ้นไม่เจอ",
            new[]
            {
                "เช็กว่าเครื่องปริ้นเปิดอยู่ และต่อ WiFi ของร้าน",
                "ปิดเครื่องปริ้น 10 วินาที แล้วเปิดใหม่",
                "รอ 30 วินาที แล้วลองอีกครั้ง",
            }, false);

        public static readonly ErrorInfo PrinterDropped = new("PRN-02", 503,
            "เครื่องปริ้นหยุดกลางคัน",
            new[]
            {
                "เช็กกระดาษ และปิดฝาให้สนิท",
                "ทิ้งใบเสร็จของบิลนี้ทุกใบที่ออกมา แม้จะดูครบ",
                "ปริ้นใหม่อีกครั้ง",
            }, false);

        public static readonly ErrorInfo PrinterBusy = new("PRN-03", 503,
            "เครื่องปริ้นยังพิมพ์บิลอื่นอยู่",
            new[]
            {
                "รอบิลก่อนหน้าออกให้เสร็จ แล้วลองอีกครั้ง",
                "ถ้าเครื่องนิ่ง เช็กกระดาษ แล้วปิด-เปิดเครื่องปริ้น",
            }, false);

        // the printer answers but takes no job: another connection still holds it, or it is still starting up
        public static readonly ErrorInfo PrinterRefused = new("PRN-04", 503,
            "เครื่องปริ้นไม่รับงาน",
            new[]
            {
                "ปิดเครื่องปริ้น 10 วินาที แล้วเปิดใหม่",
                "รอ 30 วินาที แล้วลองอีกครั้ง",
            }, false);

        // ---------- DB: database ----------
        public static readonly ErrorInfo DatabaseOffline = new("DB-01", 503,
            "ต่อฐานข้อมูลไม่ได้",
            new[]
            {
                "รีสตาร์ทคอมเซิร์ฟเวอร์ แล้วรอ 3 นาที",
                "ลองอีกครั้ง",
            }, false);

        public static readonly ErrorInfo DatabaseLogin = new("DB-02", 500,
            "เซิร์ฟเวอร์เข้าฐานข้อมูลไม่ได้",
            Array.Empty<string>(), true);

        public static readonly ErrorInfo DatabaseQuery = new("DB-03", 500,
            "ฐานข้อมูลผิดพลาด",
            new[] { "ลองอีกครั้ง 1 ครั้ง" }, true);

        public static readonly ErrorInfo BillNotFound = new("DB-04", 404,
            "ไม่พบบิลนี้ อาจถูกลบแล้ว",
            new[] { "กดย้อนกลับ แล้วดูรายการบิลอีกครั้ง" }, false);

        public static readonly ErrorInfo PrintedButNotSaved = new("DB-05", 500,
            "ปริ้นแล้ว แต่บิลไม่ถูกบันทึก",
            new[]
            {
                "ห้ามกดปริ้นซ้ำ",
                "จดชื่อ น้ำหนัก ราคา ของบิลนี้ไว้",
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
            "เซิร์ฟเวอร์ผิดพลาด",
            new[] { "ลองอีกครั้ง 1 ครั้ง" }, true);

        // the database is missing a column this version needs (e.g. DryLatexType)
        public static readonly ErrorInfo SchemaOutdated = new("SRV-03", 500,
            "ฐานข้อมูลยังไม่ได้อัปเดต",
            new[] { "รีสตาร์ทคอมเซิร์ฟเวอร์ แล้วรอ 3 นาที" }, true);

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
                text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {code}  {where}  {detail}");
                if (ex != null)
                    text.AppendLine("    " + Short(ex).Replace("\n", "\n    "));

                Append("errors", text.ToString());
                Console.WriteLine($"[{code}] {where} {detail} {ex?.Message}");
            }
            catch
            {
                // logging must never break the request
            }
        }

        // the messages, where each one was thrown, and the lines of our own code: the rest is .NET's own and only makes it long
        private static string Short(Exception ex)
        {
            var keep = new List<string>();
            bool top = true;
            foreach (string line in ex.ToString().Split('\n'))
            {
                bool call = line.StartsWith("   at ");
                if (line.StartsWith("--- End of stack trace") || (call && !top && !line.Contains("DryLatexBackend")))
                    continue;
                keep.Add(line);
                top = !call;
            }
            return string.Join("\n", keep);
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

                // one line for what staff can fix; where in the code only for what the creator has to look into
                ErrorLog.Write(error.Code, $"{context.Request.Method} {context.Request.Path}", detail ?? ex.GetBaseException().Message,
                    error.ContactCreator ? ex : null);

                if (context.Response.HasStarted)
                    throw;

                context.Response.Clear();
                context.Response.StatusCode = error.Status;
                await context.Response.WriteAsJsonAsync(Errors.ToResponse(error, note));
            }
        }
    }
}
