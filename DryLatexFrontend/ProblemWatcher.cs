using System.Diagnostics;

namespace DryLatexApp
{
    // While the "บันทึกปัญหา" log has a server or printer problem, ask the server every 20 seconds whether it is gone.
    // A check that works removes the problem from the log (ErrorLogBook.CallSucceeded / PrinterWorked),
    // so the red count on the tab goes away by itself once the server or printer is back, even if nobody touches the app.
    public static class ProblemWatcher
    {
        public const string PrinterStatusPath = "api/Print/printer-status";
        private static readonly TimeSpan Every = TimeSpan.FromSeconds(20);
        private static int started;

        public static void Start()
        {
            if (Interlocked.Exchange(ref started, 1) == 1)
                return;
            _ = Task.Run(RunAsync);
        }

        private static async Task RunAsync()
        {
            using var timer = new PeriodicTimer(Every);
            do
            {
                await CheckAsync();
            }
            while (await timer.WaitForNextTickAsync());
        }

        private static async Task CheckAsync()
        {
            if (ErrorLogBook.HasServerProblem)
            {
                try
                {
                    // needs both the server program and its database; if it works, Api clears the problems
                    await Api.GetAsync<DailyPrices>("api/Prices/today");
                }
                catch (Exception ex)
                {
                    // still broken: it stays in the log and is checked again next round
                    Debug.WriteLine($"Server still has a problem: {ex.Message}");
                }
            }

            if (ErrorLogBook.HasPrinterProblem)
            {
                try
                {
                    PrinterStatusReply printer = await Api.GetAsync<PrinterStatusReply>(PrinterStatusPath);
                    // "busy" means it is printing someone's bill right now, so it works
                    if (printer.Status is "online" or "busy")
                        ErrorLogBook.PrinterWorked();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Could not check the printer: {ex.Message}");
                }
            }
        }

        // answer of GET api/Print/printer-status: "online", "busy" or "offline"
        public class PrinterStatusReply
        {
            public string Status { get; set; } = "";
        }
    }
}
