using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using Microsoft.VisualBasic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Ports;
using System.Text;
using static System.Net.Mime.MediaTypeNames;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Org.BouncyCastle.Asn1.Ocsp;
using System.Xml.Linq;
using System.Globalization;

namespace DryLatexBackend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PrintController : ControllerBase
    {
        public PrintController(IConfiguration configuration, PrinterService printer)
        {
            _configuration = configuration;
            _printer = printer;
            // lives in appsettings.Local.json (not in git), checked at startup in Program.cs
            _connString = configuration.GetConnectionString("LatexDb")!;
        }

        decimal netWeight;

        decimal total;
        private readonly IConfiguration _configuration;
        private readonly PrinterService _printer;
        private readonly string _connString;

        // open http://<server>:5205/api/Print/printer-status in a browser to check the printer
        [HttpGet("printer-status")]
        public async Task<IActionResult> PrinterStatus()
        {
            return Ok(new { status = await _printer.GetStatusAsync() });
        }


        [HttpGet("GetBillList")]
        public IActionResult GetBillList()
        {
            string connString = _connString;
            string list = @"SELECT Id,CustomerName , totalweight,bucket,deduct,price ,TotalAmount,Divide,isSheet,DryLatexType FROM latexapp.drylatexsum where DATE(CreatedAt) = CURDATE() AND isSheet = 0;";
            List<PrintRequest> bills = new List<PrintRequest>();
            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(list, conn))
            {

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        PrintRequest bill = new PrintRequest
                        {
                            Id = Convert.ToInt32(reader["Id"]),
                            Name = reader["CustomerName"].ToString(),
                            TotalWeight = reader["totalweight"].ToString(),
                            Bucket = reader["bucket"].ToString(),
                            Deduct = reader["deduct"].ToString(),

                            Price = reader["price"].ToString(),
                           Total = reader["TotalAmount"].ToString(),
                           Divide = reader["Divide"].ToString(),
                           Type = Convert.ToInt32(reader["isSheet"]),
                           DryLatexType = reader["DryLatexType"].ToString()
                        };
                        bills.Add(bill);
                    }
                }
               
            } return Ok(bills);
        }
        [HttpGet("GetSheetList")]
        public IActionResult GetSheetList()
        {
            string connString = _connString;
            string list = @"SELECT Id,CustomerName , totalweight,bucket,deduct,price ,TotalAmount,Divide,isSheet,DryLatexType FROM latexapp.drylatexsum where DATE(CreatedAt) = CURDATE() AND isSheet = 1;";
            List<PrintRequest> bills = new List<PrintRequest>();
            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(list, conn))
            {

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        PrintRequest bill = new PrintRequest
                        {
                            Id = Convert.ToInt32(reader["Id"]),
                            Name = reader["CustomerName"].ToString(),
                            TotalWeight = reader["totalweight"].ToString(),
                            Bucket = reader["bucket"].ToString(),
                            Deduct = reader["deduct"].ToString(),

                            Price = reader["price"].ToString(),
                            Total = reader["TotalAmount"].ToString(),
                            Divide = reader["Divide"].ToString(),
                            Type = Convert.ToInt32(reader["isSheet"]),
                            DryLatexType = reader["DryLatexType"].ToString()
                        };
                        bills.Add(bill);
                    }
                }

            }
            return Ok(bills);
        }
        [HttpDelete("Delete/{id}")]
        public IActionResult Delete(int id)
        {
            string connString = _connString;
            string del = @"DELETE FROM latexapp.drylatexsum WHERE Id = @Id;";
            List<PrintRequest> bills = new List<PrintRequest>();
            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(del, conn))
            {

                cmd.Parameters.AddWithValue("@Id", id);

                conn.Open();
                int rowsAffected = cmd.ExecuteNonQuery();
                if (rowsAffected > 0)
                {
                    return Ok($"Bill {id} deleted successfully");
                }
                else
                {
                    throw new AppException(Errors.BillNotFound, detail: $"bill id {id}");
                }
            }
            
        }
        [HttpPost("EditData")]
        public IActionResult EditData([FromBody] PrintRequest request)
        {
            ValidateRequest(request);
            calculatemoney(request.TotalWeight, request.Bucket, request.Deduct, request.Price,request.Divide);
            UpdateDB(request.Id,request.Name,request.Price, request.Bucket, request.Deduct,request.TotalWeight,request.Divide,request.Type,request.DryLatexType);
            string totalCostAfterUpdate = total.ToString();
            return Ok(total);

        }
        [HttpPost("EditDataAndPrint")]
        public async Task<IActionResult> EditDataAndPrint([FromBody] PrintRequest request)
        {
            ValidateRequest(request);
            calculatemoney(request.TotalWeight, request.Bucket, request.Deduct, request.Price,request.Divide);
            UpdateDB(request.Id, request.Name, request.Price, request.Bucket, request.Deduct, request.TotalWeight,request.Divide,request.Type,request.DryLatexType);
            string totalCostAfterUpdate = total.ToString();
            try
            {
                await Printing(request);
            }
            catch (AppException ex)
            {
                // the edit is already saved, only the print failed
                ex.Note = "บันทึกการแก้ไขแล้ว แก้ปัญหาเครื่องปริ้นแล้วกด 'บันทึกและปริ้น' อีกครั้งเพื่อปริ้นใหม่";
                throw;
            }

            return Ok(total);

        }

        // the app's report page: totals per type + every bill of today, newest first
        [HttpGet("daily-report")]
        public IActionResult DailyReport()
        {
            List<ReportBill> bills = LoadBills(DateTime.Today, DateTime.Today.AddDays(1));

            return Ok(new
            {
                date = DateTime.Today,
                normal = ReportTotals(bills.Where(b => b.Type == 0)),
                sheet = ReportTotals(bills.Where(b => b.Type == 1)),
                dryLatexTypes = DryLatexTypeTotals(bills),
                bills
            });
        }

        // the app's "ประวัติบิล" tab: every bill from one day to another (both days included), newest first.
        // dates are yyyy-MM-dd, e.g. api/Print/bills?from=2026-11-01&to=2026-11-07
        [HttpGet("bills")]
        public IActionResult Bills([FromQuery] string? from, [FromQuery] string? to)
        {
            if (!TryParseDay(from, out DateTime fromDay) || !TryParseDay(to, out DateTime toDay)
                || toDay < fromDay || (toDay - fromDay).TotalDays > 366)
            {
                throw new AppException(Errors.InvalidDateRange, detail: $"from={from} to={to}");
            }

            return Ok(LoadBills(fromDay, toDay.AddDays(1)));
        }

        private static bool TryParseDay(string? text, out DateTime day) =>
            DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

        // bills created from 'from' up to (not including) 'toExclusive', newest first
        private List<ReportBill> LoadBills(DateTime from, DateTime toExclusive)
        {
            string sql = @"SELECT Id, CustomerName, totalweight, NetWeight, price, TotalAmount, Divide, isSheet, DryLatexType, CreatedAt
                FROM latexapp.drylatexsum
                WHERE CreatedAt >= @from AND CreatedAt < @to
                ORDER BY CreatedAt DESC, Id DESC;";
            List<ReportBill> bills = new List<ReportBill>();
            using (var conn = new MySqlConnection(_connString))
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@from", from);
                cmd.Parameters.AddWithValue("@to", toExclusive);
                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        bills.Add(new ReportBill
                        {
                            Id = Convert.ToInt32(reader["Id"]),
                            Name = reader["CustomerName"].ToString() ?? "",
                            Type = Convert.ToInt32(reader["isSheet"]),
                            DryLatexType = reader["DryLatexType"].ToString() ?? "",
                            TotalWeight = reader["totalweight"].ToString() ?? "",
                            NetWeight = ToDecimal(reader["NetWeight"]),
                            Price = reader["price"].ToString() ?? "",
                            Total = ToDecimal(reader["TotalAmount"]),
                            Divide = reader["Divide"].ToString() ?? "",
                            Time = reader["CreatedAt"] is DateTime createdAt ? createdAt : DateTime.MinValue
                        });
                    }
                }
            }
            return bills;
        }

        private static object ReportTotals(IEnumerable<ReportBill> bills) => new
        {
            count = bills.Count(),
            weight = bills.Sum(b => b.NetWeight),
            amount = bills.Sum(b => b.Total)
        };

        // ขี้ยาง split by kind (ยางเส้น / ยางขาว / ยางจอก); bills saved before the kind existed count as "ไม่ระบุ"
        private static List<object> DryLatexTypeTotals(List<ReportBill> bills)
        {
            List<ReportBill> normal = bills.Where(b => b.Type == 0).ToList();
            List<string> names = DryLatexTypes.All.ToList();
            if (normal.Any(b => !DryLatexTypes.IsValid(b.DryLatexType)))
                names.Add(DryLatexTypes.Unknown);

            return names.Select(name =>
            {
                var ofKind = normal.Where(b => name == DryLatexTypes.Unknown
                    ? !DryLatexTypes.IsValid(b.DryLatexType)
                    : b.DryLatexType == name).ToList();
                return (object)new
                {
                    name,
                    count = ofKind.Count,
                    weight = ofKind.Sum(b => b.NetWeight),
                    amount = ofKind.Sum(b => b.Total)
                };
            }).ToList();
        }

        // NetWeight / TotalAmount can come back as DECIMAL, DOUBLE or text depending on the column type
        private static decimal ToDecimal(object value) =>
            value is DBNull ? 0 : Convert.ToDecimal(value, CultureInfo.InvariantCulture);

        // old text summary (the popup); the app now uses daily-report, kept so older app versions still work
        [HttpPost("end-day")]
        public IActionResult EndDay()
        {
          
            string connString = _connString;
            string sumdry  = @"SELECT"+
    " COALESCE(SUM(CASE WHEN isSheet = 0 THEN NetWeight ELSE 0 END),0) AS weight_normal," +
    " COALESCE(SUM(CASE WHEN isSheet = 0 THEN TotalAmount ELSE 0 END),0) AS cost_normal," +

    " COALESCE(SUM(CASE WHEN isSheet = 1 THEN NetWeight ELSE 0 END),0) AS weight_sheet," +
    " COALESCE(SUM(CASE WHEN isSheet = 1 THEN TotalAmount ELSE 0 END),0) AS cost_sheet" +

" FROM latexapp.drylatexsum"+
" WHERE CreatedAt >= CURDATE()"+
" AND CreatedAt < CURDATE() + INTERVAL 1 DAY;";
            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(sumdry, conn))
            {
               
                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        decimal weightNormal = reader.GetDecimal("weight_normal");
                        decimal costNormal = reader.GetDecimal("cost_normal");

                        decimal weightSheet = reader.GetDecimal("weight_sheet");
                        decimal costSheet = reader.GetDecimal("cost_sheet");
                        var response = $"ขี้ยาง\n" +
               $"น้ำหนักขี้ยาง: {weightNormal}\n" +
               $"เงินขี้ยาง: {costNormal}\n\n" +
               $"ยางแผ่น\n" +
               $"น้ำหนักยางแผ่น: {weightSheet}\n" +
               $"เงินยางแผ่น: {costSheet}";
                        return Ok(response);
                    }
                
                }
            }

            return Ok(new
            {
                drylatex = "ขี้ยาง",
                totalWeight = 0,
                totalCost = 0,

                sheetlatex = "ยางแผ่น",
                totalSheetWeight = 0,
                totalSheetCost = 0
            });

        }
        

        [HttpPost]
        public async Task<IActionResult> Print([FromBody] PrintRequest request)
        {
            ValidateRequest(request);
            calculatemoney(request.TotalWeight, request.Bucket, request.Deduct, request.Price,request.Divide);
            try
            {
                await Printing(request);
            }
            catch (AppException ex)
            {
                // nothing saved yet, so the phone can safely try again
                ex.Note = "บิลนี้ยังไม่ถูกบันทึก แก้ปัญหาแล้วกดปริ้นใหม่ได้เลย";
                throw;
            }
            try
            {
                SaveNewToDB(request.Name, request.Price, request.Bucket, request.Deduct,request.TotalWeight,request.Divide, request.Type, request.DryLatexType); //the rest already exists in entire class
            }
            catch (Exception ex)
            {
                // the receipt is already printed, so the user must NOT press print again
                throw new AppException(Errors.PrintedButNotSaved, ex,
                    $"name={request.Name} weight={request.TotalWeight} bucket={request.Bucket} deduct={request.Deduct} price={request.Price} divide={request.Divide} type={request.Type} kind={request.DryLatexType}");
            }


            return Ok(total); // the app shows it after printing
            //return Ok("ปริ้นสำเร็จ");

        }
        private async Task Printing(PrintRequest request)
        {
            int printtime = request.Divide != "ไม่แบ่ง" ? 2 : 1; //if it's dividen bill , print twice

            byte[] receipt = BuildReceipt(request);

            // all copies go in ONE connection, reconnecting right after a job is what gets refused by the printer
            List<byte> job = new List<byte>();
            for (int i = 0; i < printtime; i++)
            {
                job.AddRange(receipt);
            }

            string bill = request.Id > 0 ? $"bill {request.Id}" : "new bill";
            await _printer.PrintAsync(job.ToArray(),
                $"{bill} {request.Name}: {request.DryLatexType ?? "ยางแผ่น"} {netWeight}kg x {request.Price} = {total}, {request.Divide}, {printtime} copies");
        }

        private byte[] BuildReceipt(PrintRequest request)
        {
            using Bitmap bmp = new Bitmap(384, 750);
            using Graphics g = Graphics.FromImage(bmp);

            g.Clear(Color.White);

            using System.Drawing.Font titleFont = new System.Drawing.Font("Tahoma", 32, FontStyle.Bold);
            using System.Drawing.Font font = new System.Drawing.Font("Tahoma", 30);
            int leftX = 2;
            int rightX = 390;
            int y = 0;

            g.DrawString("ร้านเกษรคลองแงะ", titleFont, Brushes.Black, leftX, y);
            y += 60;
            if (request.Type == 0)
            {
                g.DrawString("บิลขี้ยาง", font, Brushes.Black, leftX, y);
            }
            else
            {
                g.DrawString("บิลยางแผ่น", font, Brushes.Black, leftX, y);
            }

            y += 60;

            if (request.Type == 0 && !string.IsNullOrEmpty(request.DryLatexType))
            {
                g.DrawString($"ชนิด: {request.DryLatexType}", font, Brushes.Black, leftX, y);
                y += 40;
            }

            g.DrawString($"ชื่อ: {request.Name}", font, Brushes.Black, leftX, y);
            y += 40;

            g.DrawString($"วันที่: {DateTime.Now:dd/MM/yyyy}", font, Brushes.Black, leftX, y);
            y += 40;

            g.DrawString("--------------------------------", font, Brushes.Black, leftX, y);
            y += 40;

            DrawLeftRight(g, font, "น้ำหนัก", $"{request.TotalWeight} กก", leftX, rightX, y);
            y += 40;

            DrawLeftRight(g, font, "เข่ง", $"{request.Bucket} กก", leftX, rightX, y);
            y += 40;

            DrawLeftRight(g, font, "หัก", $"{request.Deduct} กก", leftX, rightX, y);
            y += 40;

            DrawLeftRight(g, font, "คงเหลือ", $"{netWeight} กก", leftX, rightX, y);
            y += 40;

            DrawLeftRight(g, font, "ราคา", $"{request.Price} บ.", leftX, rightX, y);
            y += 40;

            g.DrawString("--------------------------------", font, Brushes.Black, leftX, y);
            y += 50;
            if (request.Divide == "ไม่แบ่ง")
            {
                DrawLeftRight(g, titleFont, "เป็นเงิน", $"{total} บาท", leftX, rightX, y);
            }
            else
            {
                var parts = request.Divide.Split('/');
                string bossPart = parts[0];
                string employeePart = parts[1];
                DrawLeftRight(g, font, $"{bossPart}0", $"{bossShare} บาท", leftX, rightX, y);
                y += 60;
                DrawLeftRight(g, font, $"{employeePart}0", $"{employeeShare} บาท", leftX, rightX, y);
            }
            y += 60;

            // the connection itself is handled by PrinterService
            List<byte> bytes = new List<byte>(ConvertBitmap(bmp));
            bytes.AddRange(new byte[]
            {
    0x1B, 0x64, 0x03,   // Feed 3 lines
    0x1D, 0x56, 0x00    // Full cut
            });

            return bytes.ToArray();
        }

        private void DrawLeftRight(
    Graphics g,
    System.Drawing.Font font,
    string left,
    string right,
    int leftX,
    int rightEdge,
    int y)
        {
            g.DrawString(left, font, Brushes.Black, leftX, y);

            SizeF size = g.MeasureString(right, font);

            float rightX = rightEdge - size.Width;

            g.DrawString(right, font, Brushes.Black, rightX, y);
        }

        private byte[] ConvertBitmap(Bitmap bmp)
        {
            int width = bmp.Width;
            int height = bmp.Height;

            List<byte> bytes = new List<byte>();

            bytes.AddRange(new byte[] { 0x1B, 0x40 });
            bytes.AddRange(new byte[] { 0x1B, 0x33, 24 });
            for (int y = 0; y < height; y += 24)
            {
                bytes.AddRange(new byte[]
                {
                    0x1B,0x2A,33,
                    (byte)(width % 256),
                    (byte)(width / 256)
                });

                for (int x = 0; x < width; x++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        byte slice = 0;

                        for (int b = 0; b < 8; b++)
                        {
                            int yy = y + k * 8 + b;

                            if (yy >= height)
                                continue;

                            Color pixel = bmp.GetPixel(x, yy);

                            int gray =
    (pixel.R * 30 +
     pixel.G * 59 +
     pixel.B * 11) / 100;

                            if (gray < 128)
                                slice |= (byte)(1 << (7 - b));
                        }

                        bytes.Add(slice);
                    }
                }


                // bytes.AddRange(new byte[] { 0x1B, 0x4A, 0x00 });//imply new line 
            }

            return bytes.ToArray();
        }

        decimal bossShare = 0;
        decimal employeeShare = 0;
        private void calculatemoney(string W, string b, string d, string p,string divide)
        {

            decimal weight = 0;
            decimal bucket = 0;
            decimal deduct = 0;
            decimal price = 0;
        
            // values were already checked and cleaned by ValidateRequest
            decimal.TryParse(W, NumberStyles.Number, CultureInfo.InvariantCulture, out weight);
            decimal.TryParse(b, NumberStyles.Number, CultureInfo.InvariantCulture, out bucket);
            decimal.TryParse(d, NumberStyles.Number, CultureInfo.InvariantCulture, out deduct);
            decimal.TryParse(p, NumberStyles.Number, CultureInfo.InvariantCulture, out price);


            netWeight = weight - (bucket + deduct);
            total = decimal.Round(netWeight * price, 2, MidpointRounding.AwayFromZero); // to the satang, no more 559.650
            decimal bossRatio = 1m;
            decimal employeeRatio = 0m;

            switch (divide)
            {
                case "6/4":
                    bossRatio = 0.6m;
                    employeeRatio = 0.4m;
                    break;

                case "5/5":
                    bossRatio = 0.5m;
                    employeeRatio = 0.5m;
                    break;

                case "ไม่แบ่ง":
                default:
                    bossRatio = 1m;
                    employeeRatio = 0m;
                    break;
            }
            decimal bossRaw = total * bossRatio;
            decimal employeeRaw = total * employeeRatio;

            bossShare = decimal.Ceiling(bossRaw);
            employeeShare = decimal.Floor(employeeRaw);
           

        }
        private void SaveNewToDB(string name,string price,string bucket,string deduct,string totalweight,string divide,int isSheet,string? dryLatexType)
        {//save new data , id will be automized
            string connString = _connString;
            string sql = @"INSERT INTO latexapp.drylatexsum (CustomerName,totalweight,bucket ,deduct, NetWeight,price, TotalAmount,Divide,isSheet,DryLatexType)
            VALUES (@Name,@totalweight,@bucket,@deduct,@weight,@price,@total,@divide,@issheet,@drylatextype);";

            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@Name", name);
                cmd.Parameters.AddWithValue("@totalweight", totalweight);
                cmd.Parameters.AddWithValue("@bucket", bucket); 
                cmd.Parameters.AddWithValue("@deduct", deduct);
                cmd.Parameters.AddWithValue("@weight", netWeight);
                cmd.Parameters.AddWithValue("@price", price);
                cmd.Parameters.AddWithValue("@total", total);
                cmd.Parameters.AddWithValue("@divide", divide);
                cmd.Parameters.AddWithValue("@issheet", isSheet);
                cmd.Parameters.AddWithValue("@drylatextype", (object?)dryLatexType ?? DBNull.Value);

                conn.Open();
                cmd.ExecuteNonQuery();

            }
        }
        private void UpdateDB(int id, string name , string price, string bucket, string deduct,string totalweight,string divide, int isSheet, string? dryLatexType)
        {
            string connString = _connString;
            string sql = @"Update latexapp.drylatexsum SET CustomerName = @Name, totalweight = @totalweight,bucket = @bucket, deduct=@deduct,NetWeight=@weight ,price = @price,TotalAmount = @total, Divide=@divide , isSheet=@issheet, DryLatexType=@drylatextype WHERE Id = @Id;";
            using (var conn = new MySqlConnection(connString))
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.Parameters.AddWithValue("@Name", name);
                cmd.Parameters.AddWithValue("@totalweight", totalweight);
                cmd.Parameters.AddWithValue("@bucket", bucket);
                cmd.Parameters.AddWithValue("@deduct", deduct);
                cmd.Parameters.AddWithValue("@weight", netWeight);
                cmd.Parameters.AddWithValue("@price", price);
                cmd.Parameters.AddWithValue("@total", total);
                cmd.Parameters.AddWithValue("@divide", divide);
                cmd.Parameters.AddWithValue("@issheet", isSheet);
                cmd.Parameters.AddWithValue("@drylatextype", (object?)dryLatexType ?? DBNull.Value);

                conn.Open();
                if (cmd.ExecuteNonQuery() == 0)
                {
                    // deleted from another phone while this one was editing it
                    throw new AppException(Errors.BillNotFound, detail: $"bill id {id}");
                }
            }
        }

        // Checks the bill before anything is printed or saved. Throws INP-xx, which the phone shows as-is.
        // Also cleans the numbers (" 12.50 " -> "12.50") so the database and receipt get the same value.
        private static void ValidateRequest(PrintRequest request)
        {
            decimal weight = ParseNumber(request.TotalWeight, Errors.InvalidWeight, allowEmpty: false);
            decimal bucket = ParseNumber(request.Bucket, Errors.InvalidBucket, allowEmpty: true);
            decimal deduct = ParseNumber(request.Deduct, Errors.InvalidDeduct, allowEmpty: false);
            decimal price = ParseNumber(request.Price, Errors.InvalidPrice, allowEmpty: false);

            if (weight <= 0)
                throw new AppException(Errors.InvalidWeight, detail: $"weight={request.TotalWeight}");
            if (price <= 0)
                throw new AppException(Errors.InvalidPrice, detail: $"price={request.Price}");
            if (weight - bucket - deduct <= 0)
                throw new AppException(Errors.NetWeightTooLow, detail: $"weight={weight} bucket={bucket} deduct={deduct}");

            if (string.IsNullOrWhiteSpace(request.Divide))
                request.Divide = "ไม่แบ่ง";
            if (request.Divide != "ไม่แบ่ง" && request.Divide != "6/4" && request.Divide != "5/5")
                throw new AppException(Errors.InvalidDivide, detail: $"divide={request.Divide}");

            if (string.IsNullOrWhiteSpace(request.Name))
                request.Name = "ลูกค้า";

            // ขี้ยาง must say which kind; ยางแผ่น never has one
            if (request.Type == 0)
            {
                if (!DryLatexTypes.IsValid(request.DryLatexType))
                    throw new AppException(Errors.InvalidDryLatexType, detail: $"dryLatexType={request.DryLatexType}");
            }
            else
            {
                request.DryLatexType = null;
            }

            request.TotalWeight = weight.ToString(CultureInfo.InvariantCulture);
            request.Bucket = bucket.ToString(CultureInfo.InvariantCulture);
            request.Deduct = deduct.ToString(CultureInfo.InvariantCulture);
            request.Price = price.ToString(CultureInfo.InvariantCulture);
        }

        private static decimal ParseNumber(string? text, ErrorInfo error, bool allowEmpty)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                if (allowEmpty)
                    return 0;
                throw new AppException(error, detail: "empty");
            }

            // digits and one "." only: "12,5" is rejected instead of being read as 125
            if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value) || value < 0)
                throw new AppException(error, detail: $"value='{text}'");

            return value;
        }
    }
}
