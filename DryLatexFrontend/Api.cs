using System.Text;
using System.Text.Json;

namespace DryLatexApp
{
    // Every call to the server goes through here, so the address and the error handling live in one place.
    // Any failure is thrown as an exception that ErrorDialog.ShowAsync turns into a coded message.
    public static class Api
    {
        // address of the server computer: if it changes, change it HERE only
        // (best: give that computer a fixed IP in the router so it never changes)
        public const string BaseUrl = "http://192.168.1.181:5205/";

        // printing can wait for the printer queue + connection retries on the server (about 65s worst case),
        // so the phone must wait longer than that or it could give up on a bill that still gets printed
        public static readonly TimeSpan PrintTimeout = TimeSpan.FromSeconds(70);
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);

        private static readonly HttpClient client = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = System.Threading.Timeout.InfiniteTimeSpan, // each call sets its own timeout
        };

        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public static async Task<T> GetAsync<T>(string path)
        {
            string body = await SendAsync(HttpMethod.Get, path, null, DefaultTimeout);
            try
            {
                T? result = JsonSerializer.Deserialize<T>(body, jsonOptions);
                if (result == null)
                    throw new AppErrorException(AppErrors.BadResponse($"GET {path}: empty body"));
                return result;
            }
            catch (JsonException ex)
            {
                throw new AppErrorException(AppErrors.BadResponse($"GET {path}: {ex.Message}"), ex);
            }
        }

        public static Task<string> PostAsync(string path, object? data = null, TimeSpan? timeout = null)
            => SendAsync(HttpMethod.Post, path, data, timeout ?? DefaultTimeout);

        public static Task<string> DeleteAsync(string path)
            => SendAsync(HttpMethod.Delete, path, null, DefaultTimeout);

        private static async Task<string> SendAsync(HttpMethod method, string path, object? data, TimeSpan timeout)
        {
            using var request = new HttpRequestMessage(method, path);
            if (data != null)
                request.Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");

            using var cts = new CancellationTokenSource(timeout);
            using HttpResponseMessage response = await client.SendAsync(request, cts.Token);
            string body = await response.Content.ReadAsStringAsync(cts.Token);

            if (response.IsSuccessStatusCode)
            {
                // it worked, so problems this call depends on leave the "บันทึกปัญหา" log
                ErrorLogBook.CallSucceeded(path);
                return body;
            }

            AppError error = ReadError(body, (int)response.StatusCode, $"{method} {path}");
            if (error.Code != "NET-03")
                ErrorLogBook.ServerReached();   // our server answered with its own message, so it can be reached
            throw new AppErrorException(error);
        }

        // the server answers every error with { code, message, steps, note, contactCreator }
        private static AppError ReadError(string body, int status, string call)
        {
            try
            {
                AppError? error = JsonSerializer.Deserialize<AppError>(body, jsonOptions);
                if (error != null && !string.IsNullOrEmpty(error.Code))
                    return error;
            }
            catch (JsonException)
            {
                // not our error format, handled below
            }

            // e.g. the app and the server are different versions, or something else answered on that address
            string start = body.Length > 200 ? body.Substring(0, 200) : body;
            return AppErrors.BadResponse($"{call} -> HTTP {status}: {start}");
        }
    }
}
