using System.Diagnostics;
using System.Text.Json;

namespace DryLatexApp
{
    // one problem in the "บันทึกปัญหา" tab
    public class LogEntry
    {
        public DateTime Time { get; set; }
        public string Code { get; set; } = "";
        public string Message { get; set; } = "";
        public string? Note { get; set; }
        public string[] Steps { get; set; } = Array.Empty<string>();
        public bool ContactCreator { get; set; }
        public int Count { get; set; } = 1;      // the same problem happening again right after is counted, not repeated

        // ready-made text for the log tab
        public string HeaderText => $"{Time:dd/MM/yyyy HH:mm}   รหัส {Code}" + (Count > 1 ? $"   (เกิด {Count} ครั้ง)" : "");

        public string FixText
        {
            get
            {
                if (Steps.Length == 0)
                    return "";
                return "วิธีแก้:\n" + string.Join("\n", Steps.Select((s, i) => $"{i + 1}. {s}"));
            }
        }

        public bool HasNote => !string.IsNullOrWhiteSpace(Note);
        public bool HasFix => Steps.Length > 0;

        public string ContactText => AppErrors.ReportLine(Code, ContactCreator, Time);

        public Color ContactColor => ContactCreator ? Colors.Red : Colors.Gray;
    }

    // Every problem shown on this device (except typing mistakes), saved in the app's own folder
    // so it is still there after the app is closed. Newest first, last 200 kept.
    // A problem leaves the log by itself as soon as the app sees it is gone (a server call works again,
    // see CallSucceeded and ProblemWatcher). The rest stay until someone presses "ล้างบันทึก".
    public static class ErrorLogBook
    {
        private const int Keep = 200;
        private static readonly object fileLock = new object();
        private static readonly string path = Path.Combine(FileSystem.AppDataDirectory, "errorlog.json");
        private static List<LogEntry>? entries;

        // gone once the server and its database answer again
        private static readonly string[] ServerProblems = { "NET-01", "NET-02", "DB-01", "DB-02", "SRV-03" };
        // gone once the printer answers again
        private static readonly string[] PrinterProblems = { "PRN-01", "PRN-02", "PRN-03", "PRN-04" };

        // a problem was added, went away by itself, or the log was cleared. Can fire off the main thread.
        public static event Action? Changed;

        public static List<LogEntry> Entries
        {
            get
            {
                lock (fileLock)
                {
                    entries ??= Load();
                    return entries.ToList();
                }
            }
        }

        public static int Count
        {
            get
            {
                lock (fileLock)
                {
                    entries ??= Load();
                    return entries.Count;
                }
            }
        }

        public static bool HasServerProblem => HasAny(ServerProblems);
        public static bool HasPrinterProblem => HasAny(PrinterProblems);

        // a server call worked, so the problems it depends on are gone
        public static void CallSucceeded(string callPath)
        {
            if (callPath == ProblemWatcher.PrinterStatusPath)
            {
                // the server answered, but this check doesn't touch the database
                ServerReached();
                return;
            }

            var gone = new List<string>(ServerProblems);
            if (callPath == "api/print" || callPath == "api/Print/EditDataAndPrint")
                gone.AddRange(PrinterProblems);        // a receipt came out
            if (callPath == "api/Print/GetBillList" || callPath == "api/Print/GetSheetList")
                gone.Add("DB-04");                     // the bill list was loaded again, as DB-04 asks
            Resolve(gone);
        }

        // the server answered with one of its own error messages, so at least the phone can reach it again
        public static void ServerReached() => Resolve(new[] { "NET-01", "NET-02" });

        public static void PrinterWorked() => Resolve(PrinterProblems);

        public static void Add(AppError error)
        {
            try
            {
                lock (fileLock)
                {
                    entries ??= Load();
                    LogEntry? last = entries.FirstOrDefault();
                    // e.g. the server is off and every tab says NET-01: one line "เกิด 5 ครั้ง" instead of five
                    if (last != null && last.Code == error.Code && last.Message == error.Message
                        && (error.Detail == null || last.Note == error.Detail)   // this list is the only place the detail is kept
                        && DateTime.Now - last.Time < TimeSpan.FromMinutes(30))
                    {
                        last.Count++;
                        last.Time = DateTime.Now;
                        last.Note = error.Note ?? error.Detail;
                    }
                    else
                    {
                        entries.Insert(0, new LogEntry
                        {
                            Time = DateTime.Now,
                            Code = error.Code,
                            Message = error.Message,
                            Note = error.Note ?? error.Detail,
                            Steps = error.Steps ?? Array.Empty<string>(),
                            ContactCreator = error.ContactCreator,
                        });
                        if (entries.Count > Keep)
                            entries.RemoveRange(Keep, entries.Count - Keep);
                    }
                    Save();
                }
                RaiseChanged();
            }
            catch (Exception ex)
            {
                // the log must never break the app
                Debug.WriteLine($"Could not log {error.Code}: {ex}");
            }
        }

        public static void Clear()
        {
            lock (fileLock)
            {
                entries = new List<LogEntry>();
                Save();
            }
            RaiseChanged();
        }

        private static void Resolve(IEnumerable<string> codes)
        {
            try
            {
                int removed;
                lock (fileLock)
                {
                    entries ??= Load();
                    removed = entries.RemoveAll(e => codes.Contains(e.Code));
                    if (removed > 0)
                        Save();
                }
                if (removed > 0)
                    RaiseChanged();
            }
            catch (Exception ex)
            {
                // called after every server call: must never break it
                Debug.WriteLine($"Could not clear fixed problems: {ex}");
            }
        }

        private static bool HasAny(string[] codes)
        {
            lock (fileLock)
            {
                entries ??= Load();
                return entries.Any(e => codes.Contains(e.Code));
            }
        }

        private static void RaiseChanged()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error log listener failed: {ex}");
            }
        }

        private static List<LogEntry> Load()
        {
            try
            {
                if (File.Exists(path))
                    return JsonSerializer.Deserialize<List<LogEntry>>(File.ReadAllText(path)) ?? new List<LogEntry>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Could not read the error log: {ex}");
            }
            return new List<LogEntry>();
        }

        private static void Save()
        {
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(entries));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Could not save the error log: {ex}");
            }
        }
    }
}
