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
        // kept well under the phone's 70s print timeout, so the phone never gives up while a print can still happen
        public int QueueTimeoutMs { get; set; } = 20000;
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
                throw new AppException(Errors.PrinterBusy, detail: $"waited {o.QueueTimeoutMs}ms for the previous job");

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
                    throw new AppException(Errors.PrinterDropped, ex, $"printer {o.Host}:{o.Port}");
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

            throw new AppException(Errors.PrinterOffline, last, $"printer {o.Host}:{o.Port}, {o.ConnectAttempts} attempts");
        }
    }
}
