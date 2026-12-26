using System.Diagnostics;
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
        public int WriteTimeoutMs { get; set; } = 15000;  // the printer takes nothing for this long: no paper, cover open, wifi gone
        public int JobTimeoutMs { get; set; } = 60000;    // waiting + connecting + sending together; the phone gives up at 70s
        public int CloseWaitMs { get; set; } = 3000;      // after a job, for the printer to close its side
        // true: a job counts as printed only when the printer has received all of it.
        // false: as soon as Windows has it (the old way), only for a printer that can't work with true
        public bool ConfirmDelivery { get; set; } = true;
        // kept well under the phone's 70s print timeout, so the phone never gives up while a print can still happen
        public int QueueTimeoutMs { get; set; } = 20000;
    }

    // The thermal printer only accepts ONE tcp connection at a time.
    // Every job goes through this single shared service so that:
    //  - only one job talks to the printer at a time (several phones can print at once)
    //  - the connection is always closed, even when something fails, so the printer never stays "occupied"
    //  - a dead printer / wifi drop times out instead of hanging forever
    // Every job, connection attempt and status change is written to logs/printer-yyyy-MM-dd.log.
    public class PrinterService
    {
        private const int PieceSize = 16 * 1024;
        // "ESC @", the reset every receipt starts with: prints nothing
        private static readonly byte[] Reset = { 0x1B, 0x40 };
        // one 24-dot strip of a receipt (384 dots x 3 bytes) of zeros, which a printer ignores
        private static readonly byte[] EmptyStrip = new byte[384 * 3];

        private int _lastJob;
        private string? _lastStatus;
        private bool _cutOff;   // the last job stopped halfway, maybe in the middle of a strip
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly IOptionsMonitor<PrinterOptions> _options;

        public PrinterService(IOptionsMonitor<PrinterOptions> options)
        {
            _options = options;
        }

        // what: which bill this is, for the log
        public async Task PrintAsync(byte[] job, string what)
        {
            var o = _options.CurrentValue;
            int id = Interlocked.Increment(ref _lastJob);
            var clock = Stopwatch.StartNew();
            ErrorLog.Printer($"#{id} start   {what}, {job.Length} bytes{(o.ConfirmDelivery ? "" : ", ConfirmDelivery off")}");

            if (!await _gate.WaitAsync(o.QueueTimeoutMs))
            {
                ErrorLog.Printer($"#{id} PRN-03  waited {o.QueueTimeoutMs}ms for the previous job, nothing sent");
                throw new AppException(Errors.PrinterBusy, detail: $"job #{id}, waited {o.QueueTimeoutMs}ms for the previous job");
            }

            try
            {
                long queued = clock.ElapsedMilliseconds;
                using TcpClient client = await ConnectAsync(o, id);
                long connected = clock.ElapsedMilliseconds;

                int sent = 0;
                try
                {
                    NetworkStream stream = client.GetStream();
                    using var total = new CancellationTokenSource(Math.Max(1, o.JobTimeoutMs - (int)connected));
                    while (sent < job.Length)
                    {
                        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                        stalled.CancelAfter(o.WriteTimeoutMs);
                        int size = Math.Min(PieceSize, job.Length - sent);
                        await stream.WriteAsync(job.AsMemory(sent, size), stalled.Token);
                        sent += size;
                    }
                }
                catch (Exception ex) when (IsConnectionProblem(ex))
                {
                    // cut it off: a normal close keeps sending the rest in the background, which blocks the next bill
                    client.Client.Close(0);
                    _cutOff = true;
                    // not retried: part of the receipt may already be on paper
                    string detail = $"{Reason(ex)}, {sent} of {job.Length} bytes confirmed, {clock.ElapsedMilliseconds - connected}ms";
                    ErrorLog.Printer($"#{id} PRN-02  {detail}");
                    throw new AppException(Errors.PrinterDropped, ex, $"job #{id}, printer {o.Host}:{o.Port}, {detail}");
                }
                long delivered = clock.ElapsedMilliseconds;

                string end = await CloseAsync(client, o.CloseWaitMs);
                ErrorLog.Printer($"#{id} printed queue {queued}ms, connect {connected - queued}ms, send {delivered - connected}ms, "
                    + $"close {clock.ElapsedMilliseconds - delivered}ms ({end})");
                _lastStatus = "online";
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

            string status = "error", reason = "";
            try
            {
                using var client = new TcpClient();
                using var cts = new CancellationTokenSource(o.ConnectTimeoutMs);
                await client.ConnectAsync(o.Host, o.Port, cts.Token);
                await CloseAsync(client, o.CloseWaitMs);
                return status = "online";
            }
            catch (Exception ex) when (IsConnectionProblem(ex))
            {
                reason = $" ({Reason(ex)})";
                return status = "offline";
            }
            finally
            {
                // only changes: the tablets ask every 20 seconds while they have a printer problem
                if (status != _lastStatus)
                    ErrorLog.Printer($"status  {_lastStatus ?? "unknown"} -> {status}{reason}");
                _lastStatus = status;
                _gate.Release();
            }
        }

        private async Task<TcpClient> ConnectAsync(PrinterOptions o, int id)
        {
            Exception? last = null;
            ErrorInfo error = Errors.PrinterOffline;

            // the printer can refuse us for a moment right after the previous job, or while its wifi wakes up
            for (int attempt = 1; attempt <= o.ConnectAttempts; attempt++)
            {
                var client = new TcpClient { NoDelay = true };
                bool answered = false;
                try
                {
                    // without a send buffer a write only finishes when the printer has received it;
                    // with one, a whole receipt "succeeds" even if the printer never takes it
                    if (o.ConfirmDelivery)
                        client.SendBufferSize = 0;

                    using var cts = new CancellationTokenSource(o.ConnectTimeoutMs);
                    await client.ConnectAsync(o.Host, o.Port, cts.Token);
                    answered = true;
                    // a printer that is still occupied can accept and then drop us: find out while retrying can't print twice
                    // after a cut-off job, first fill up the strip it stopped in, or this receipt starts as garbage
                    await client.GetStream().WriteAsync(_cutOff ? EmptyStrip.Concat(Reset).ToArray() : Reset, cts.Token);
                    _cutOff = false;
                    return client;
                }
                catch (Exception ex) when (IsConnectionProblem(ex))
                {
                    client.Client.Close(0);
                    last = ex;
                    error = answered || ex is SocketException { SocketErrorCode: SocketError.ConnectionRefused }
                        ? Errors.PrinterRefused : Errors.PrinterOffline;
                    ErrorLog.Printer($"#{id} connect {o.Host}:{o.Port} attempt {attempt}/{o.ConnectAttempts} failed: {Reason(ex)}");

                    if (attempt < o.ConnectAttempts)
                        await Task.Delay(o.RetryDelayMs * attempt);
                }
            }

            ErrorLog.Printer($"#{id} {error.Code}  could not connect, nothing printed");
            throw new AppException(error, last, $"job #{id}, printer {o.Host}:{o.Port}, {o.ConnectAttempts} attempts, last: {(last == null ? "" : Reason(last))}");
        }

        // Says "done" and waits for the printer to close its side, so the next connection isn't refused.
        // Never throws: the printer already has the whole job (an error here would print the bill twice),
        // and some printers close with a reset or not at all.
        private static async Task<string> CloseAsync(TcpClient client, int waitMs)
        {
            try
            {
                client.Client.Shutdown(SocketShutdown.Send);
                using var cts = new CancellationTokenSource(waitMs);
                var ignored = new byte[256];
                while (await client.Client.ReceiveAsync(ignored, SocketFlags.None, cts.Token) > 0)
                {
                }
                return "printer closed";
            }
            catch (Exception ex)
            {
                return ex is OperationCanceledException ? "printer left it open" : Reason(ex);
            }
        }

        private static bool IsConnectionProblem(Exception ex) => ex is IOException or SocketException or OperationCanceledException;

        // ConnectionRefused = printer on but occupied, timed out / HostUnreachable = off or not on the wifi, ConnectionReset = printer hung up
        private static string Reason(Exception ex) => ex is OperationCanceledException
            ? "timed out"
            : (ex as SocketException ?? ex.InnerException as SocketException)?.SocketErrorCode.ToString() ?? ex.Message;
    }
}
