using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace DryLatexBackend
{
    // values come from the "Printer" section of appsettings.json (edit it while the server runs, no restart needed)
    public class PrinterOptions
    {
        public string Host { get; set; } = "192.168.1.250";
        public int Port { get; set; } = 9100;
        public int ConnectTimeoutMs { get; set; } = 3000;
        public int ConnectAttempts { get; set; } = 4;
        public int RetryDelayMs { get; set; } = 1000;
        public int WriteTimeoutMs { get; set; } = 15000;
        public int QueueTimeoutMs { get; set; } = 60000;
    }

    public class PrinterException : Exception
    {
        public PrinterException(string message, Exception? inner = null) : base(message, inner) { }
    }

    // The thermal printer only accepts ONE tcp connection at a time.
    // Every job goes through this single shared service so that:
    //  - only one job talks to the printer at a time (several phones can print at once)
    //  - the connection is always closed, even when something fails, so the printer never stays "occupied"
    //  - a dead printer / wifi drop times out instead of hanging forever
    public class PrinterService
    {
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly IOptionsMonitor<PrinterOptions> _options;
        private readonly ILogger<PrinterService> _logger;

        public PrinterService(IOptionsMonitor<PrinterOptions> options, ILogger<PrinterService> logger)
        {
            _options = options;
            _logger = logger;
        }

        public async Task PrintAsync(byte[] job)
        {
            var o = _options.CurrentValue;

            if (!await _gate.WaitAsync(o.QueueTimeoutMs))
                throw new PrinterException("เครื่องปริ้นกำลังพิมพ์งานอื่นอยู่ กรุณาลองใหม่อีกครั้ง");

            try
            {
                using TcpClient client = await ConnectAsync(o);
                using NetworkStream stream = client.GetStream();
                using var writeTimeout = new CancellationTokenSource(o.WriteTimeoutMs);
                try
                {
                    await stream.WriteAsync(job, writeTimeout.Token);
                    await stream.FlushAsync(writeTimeout.Token);
                    // tell the printer the job is done so it frees the connection right away
                    client.Client.Shutdown(SocketShutdown.Send);
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is OperationCanceledException)
                {
                    // not retried: part of the receipt may already be on paper
                    _logger.LogWarning(ex, "Printer {Host}:{Port} dropped while printing", o.Host, o.Port);
                    throw new PrinterException("การเชื่อมต่อเครื่องปริ้นหลุดระหว่างพิมพ์ กรุณาตรวจสอบกระดาษแล้วลองใหม่", ex);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        // "online", "busy" (printing right now) or "offline"
        public async Task<string> GetStatusAsync()
        {
            var o = _options.CurrentValue;

            // never open a second connection while a job is printing
            if (!await _gate.WaitAsync(0))
                return "busy";

            try
            {
                using var client = new TcpClient();
                using var cts = new CancellationTokenSource(o.ConnectTimeoutMs);
                await client.ConnectAsync(o.Host, o.Port, cts.Token);
                client.Client.Shutdown(SocketShutdown.Both);
                return "online";
            }
            catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException)
            {
                return "offline";
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<TcpClient> ConnectAsync(PrinterOptions o)
        {
            Exception? last = null;

            // the printer can refuse us for a moment right after the previous job, or while its wifi wakes up
            for (int attempt = 1; attempt <= o.ConnectAttempts; attempt++)
            {
                var client = new TcpClient { NoDelay = true };
                try
                {
                    using var cts = new CancellationTokenSource(o.ConnectTimeoutMs);
                    await client.ConnectAsync(o.Host, o.Port, cts.Token);
                    return client;
                }
                catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException)
                {
                    client.Dispose();
                    last = ex;
                    _logger.LogWarning("Printer {Host}:{Port} connect attempt {Attempt}/{Total} failed: {Error}",
                        o.Host, o.Port, attempt, o.ConnectAttempts, ex.Message);

                    if (attempt < o.ConnectAttempts)
                        await Task.Delay(o.RetryDelayMs * attempt);
                }
            }

            throw new PrinterException(
                $"เชื่อมต่อเครื่องปริ้นไม่ได้ ({o.Host}:{o.Port}) กรุณาตรวจสอบว่าเครื่องปริ้นเปิดอยู่และต่อ WiFi เดียวกัน", last);
        }
    }
}
