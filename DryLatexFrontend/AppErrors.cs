using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace DryLatexApp
{
    // Every problem the app shows has a code. Full list + troubleshooting: ERROR_CODES.md
    //   NET-xx  phone <-> server connection   (made here in the app)
    //   APP-xx  bug inside the app             (made here in the app)
    //   INP-xx  wrong input                    (made here AND on the server, same codes)
    //   PRN-xx printer / DB-xx database / SRV-xx server  (sent by the server, shown as-is)
    public class AppError
    {
        public string Code { get; set; } = "";
        public string Message { get; set; } = "";
        public string[] Steps { get; set; } = Array.Empty<string>();
        public string? Note { get; set; }
        public bool ContactCreator { get; set; }

        public AppError() { }

        public AppError(string code, string message, string[] steps, bool contactCreator)
        {
            Code = code;
            Message = message;
            Steps = steps;
            ContactCreator = contactCreator;
        }
    }

    public class AppErrorException : Exception
    {
        public AppError Error { get; }

        public AppErrorException(AppError error, Exception? inner = null)
            : base($"{error.Code} {error.Message}", inner)
        {
            Error = error;
        }
    }

    public static class AppErrors
    {
        // ---------- NET: phone <-> server ----------
        public static AppError ServerUnreachable => new("NET-01",
            "ติดต่อเซิร์ฟเวอร์ไม่ได้",
            new[]
            {
                "ตรวจดูว่ามือถือ/แท็บเล็ตต่อ WiFi ของร้านอยู่ (ไม่ใช่เน็ตมือถือ)",
                "ตรวจดูว่าคอมพิวเตอร์เซิร์ฟเวอร์เปิดอยู่ (โปรแกรมเซิร์ฟเวอร์จะเปิดเองหลังเปิดเครื่องประมาณ 3 นาที)",
                "ถ้ายังไม่หาย ให้รีสตาร์ทคอมพิวเตอร์เซิร์ฟเวอร์ รอ 3 นาที แล้วลองอีกครั้ง",
                "ถ้าเพิ่งกดปริ้น ให้รอ 1 นาที แล้วเปิดหน้ารายการบิลใหม่ ดูก่อนกดซ้ำว่าบิลนี้ถูกบันทึกไปแล้วหรือยัง (กันบิลซ้ำ)",
            }, false);

        public static AppError ServerTimeout => new("NET-02",
            "เซิร์ฟเวอร์ตอบช้าเกินไป",
            new[]
            {
                "ก่อนกดซ้ำ ให้ดูในหน้ารายการบิลว่าบิลนี้ถูกบันทึกไปแล้วหรือยัง (กันบิลซ้ำ)",
                "ตรวจดูสัญญาณ WiFi",
                "ถ้าเกิดบ่อย ให้รีสตาร์ทคอมพิวเตอร์เซิร์ฟเวอร์",
            }, false);

        public static AppError BadResponse(string detail) => new("NET-03",
            "เซิร์ฟเวอร์ตอบกลับมาในรูปแบบที่แอปไม่เข้าใจ",
            new[] { "ลองอีกครั้ง 1 ครั้ง" }, true)
        {
            Note = "รายละเอียดสำหรับผู้พัฒนา: " + detail,
        };

        // ---------- APP: inside the app ----------
        public static AppError Unexpected(Exception ex) => new("APP-01",
            "แอปเกิดข้อผิดพลาดที่ไม่คาดคิด",
            new[] { "ปิดแอปแล้วเปิดใหม่ แล้วลองอีกครั้ง" }, true)
        {
            Note = $"รายละเอียดสำหรับผู้พัฒนา: {ex.GetType().Name}: {ex.Message}",
        };

        // ---------- INP: wrong input (same codes and text as the server) ----------
        public static AppError InvalidWeight => new("INP-01",
            "น้ำหนักไม่ถูกต้อง",
            new[] { "กรอกน้ำหนักเป็นตัวเลขที่มากกว่า 0 เช่น 125.5" }, false);

        public static AppError InvalidBucket => new("INP-02",
            "หักถัง/เข่งไม่ถูกต้อง",
            new[] { "กรอกเป็นตัวเลข 0 ขึ้นไป หรือเว้นว่างไว้ถ้าไม่หัก" }, false);

        public static AppError InvalidDeduct => new("INP-03",
            "หักไม่ถูกต้อง",
            new[] { "กรอกเป็นตัวเลข 0 ขึ้นไป (ถ้าไม่หักให้ใส่ 0)" }, false);

        public static AppError InvalidPrice => new("INP-04",
            "ราคาไม่ถูกต้อง",
            new[] { "กรอกราคาเป็นตัวเลขที่มากกว่า 0 เช่น 45.50" }, false);

        public static AppError NetWeightTooLow => new("INP-05",
            "น้ำหนักหลังหักเหลือ 0 หรือติดลบ",
            new[] { "ตรวจดูว่า หักถัง/เข่ง + หัก รวมกันน้อยกว่าน้ำหนัก" }, false);

        public static AppError InvalidDryLatexType => new("INP-08",
            "ยังไม่ได้เลือกชนิดขี้ยาง",
            new[] { "เลือกชนิดขี้ยาง เช่น จอกขาว, ก้อนแห้ง หรือ เส้นขาว" }, false);

        public static AppError InvalidDateRange => new("INP-09",
            "ช่วงวันที่ไม่ถูกต้อง",
            new[] { "วันเริ่มต้องไม่เกินวันสุดท้าย", "เลือกช่วงไม่เกิน 1 ปี" }, false);

        // which code an exception from a server call means
        public static AppError FromException(Exception ex)
        {
            switch (ex)
            {
                case AppErrorException app:
                    return app.Error;
                case OperationCanceledException:      // our own per-call timeout in Api
                    return ServerTimeout;
                case HttpRequestException:
                case System.Net.WebException:
                case System.Net.Sockets.SocketException:
                case IOException:
                    return ServerUnreachable;
                case JsonException json:
                    return BadResponse(json.Message);
                default:
                    // Android sometimes lets its own network exceptions through (Java.Net.ConnectException, ...)
                    if (ex.GetType().FullName?.StartsWith("Java.Net.") == true)
                        return ServerUnreachable;
                    return Unexpected(ex);
            }
        }
    }

    // the text box the user sees for every problem: what happened, how to fix it, and when to call the creator
    public static class ErrorDialog
    {
        public static Task ShowAsync(Page page, Exception ex) => ShowAsync(page, AppErrors.FromException(ex));

        public static async Task ShowAsync(Page page, AppError error)
        {
            bool isInputError = error.Code.StartsWith("INP");
            string[] steps = error.Steps ?? Array.Empty<string>();

            // keep it in the "บันทึกปัญหา" tab (typing mistakes are fixed on the spot, so they're left out)
            if (!isInputError)
                ErrorLogBook.Add(error);

            var text = new StringBuilder(error.Message);
            if (!string.IsNullOrWhiteSpace(error.Note))
                text.Append("\n\n").Append(error.Note);

            if (steps.Length > 0)
            {
                text.Append(isInputError ? "\n\nวิธีแก้:" : "\n\nวิธีแก้เบื้องต้น:");
                for (int i = 0; i < steps.Length; i++)
                    text.Append($"\n{i + 1}. {steps[i]}");
            }

            if (error.ContactCreator)
                text.Append($"\n\nปัญหานี้แก้เองไม่ได้ กรุณาติดต่อผู้พัฒนา (contact creator) แจ้งรหัส {error.Code}");
            else if (!isInputError)
                text.Append($"\n\nถ้าทำตามแล้วยังไม่หาย กรุณาติดต่อผู้พัฒนา (contact creator) แจ้งรหัส {error.Code}");

            text.Append($"\n\nรหัส {error.Code}  เวลา {DateTime.Now:dd/MM/yyyy HH:mm:ss}");

            string title = isInputError ? $"ข้อมูลไม่ถูกต้อง [{error.Code}]" : $"เกิดข้อผิดพลาด [{error.Code}]";
            try
            {
                await page.DisplayAlertAsync(title, text.ToString(), "ตกลง");
            }
            catch (Exception ex)
            {
                // showing the error must never crash the app (e.g. the page was already closed)
                Debug.WriteLine($"Could not show {error.Code}: {ex}");
            }
        }
    }
}
