using DryLatexBackend;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting.WindowsServices;

// Runs in a window (run.bat) or as the "DryLatexServer" Windows service (install-service.bat).
// A service starts in C:\Windows\System32, so it reads its settings from the program's own folder instead.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : default,
});
builder.Services.AddWindowsService(options => options.ServiceName = "DryLatexServer");

//  ADD SERVICES HERE (BEFORE Build)
builder.WebHost.UseUrls("http://0.0.0.0:5205");

// passwords live in appsettings.Local.json, which is NOT committed to git
// (copy appsettings.Local.example.json to appsettings.Local.json and fill it in)
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("LatexDb")))
{
    ErrorLog.Write(Errors.ConfigMissing.Code, "startup", Errors.ConfigMissing.Message, null);
    throw new InvalidOperationException($"{Errors.ConfigMissing.Code} {Errors.ConfigMissing.Message}");
}

// add any database columns this version needs (e.g. DryLatexType); logs SRV-03 if it can't
DatabaseSchema.Upgrade(builder.Configuration.GetConnectionString("LatexDb")!);

builder.Services.AddControllers(options =>
    {
        // empty fields are checked by our own INP-xx rules instead of the framework's English "field is required"
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // body the server can't read at all (wrong JSON / wrong types) -> INP-07 in the same format as every other error
        options.InvalidModelStateResponseFactory = context =>
        {
            string fields = string.Join(", ", context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .Select(entry => entry.Key));
            ErrorLog.Write(Errors.BadRequest.Code,
                $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}", "invalid fields: " + fields, null);
            return new ObjectResult(Errors.ToResponse(Errors.BadRequest, null)) { StatusCode = Errors.BadRequest.Status };
        };
    });

// one shared printer connection manager for the whole server (printer accepts only one connection at a time)
builder.Services.Configure<PrinterOptions>(builder.Configuration.GetSection("Printer"));
builder.Services.AddSingleton<PrinterService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//  Add CORS here (before Build)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy => policy.AllowAnyOrigin()
                        .AllowAnyMethod()
                        .AllowAnyHeader());
});

var app = builder.Build();

// first in the pipeline: every failure below becomes a coded error for the phone + a line in logs/
app.UseMiddleware<ErrorMiddleware>();

// Use CORS here (after Build)
app.UseCors("AllowAll");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// DO NOT use HTTPS redirection
// app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

ErrorLog.Printer($"server starting, printer {app.Configuration["Printer:Host"]}:{app.Configuration["Printer:Port"]}");
app.Run();