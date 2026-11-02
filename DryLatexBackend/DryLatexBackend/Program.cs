using DryLatexBackend;

var builder = WebApplication.CreateBuilder(args);

//  ADD SERVICES HERE (BEFORE Build)
builder.WebHost.UseUrls("http://0.0.0.0:5205");

// passwords live in appsettings.Local.json, which is NOT committed to git
// (copy appsettings.Local.example.json to appsettings.Local.json and fill it in)
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("LatexDb")))
{
    throw new InvalidOperationException(
        "Missing ConnectionStrings:LatexDb. Create appsettings.Local.json next to appsettings.json " +
        "(see appsettings.Local.example.json).");
}

builder.Services.AddControllers();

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

app.Run();