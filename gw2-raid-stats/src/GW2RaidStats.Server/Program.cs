using Microsoft.Extensions.FileProviders;
using GW2RaidStats.Infrastructure;
using GW2RaidStats.Infrastructure.Configuration;

// Enable legacy timestamp behavior for Npgsql to properly handle DateTimeOffset with timezones
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel for long-running imports
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(30);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(30);
});

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Storage configuration
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));

// Yearly recap narration (ElevenLabs text-to-speech)
builder.Services.Configure<GW2RaidStats.Server.Services.ElevenLabsOptions>(
    builder.Configuration.GetSection(GW2RaidStats.Server.Services.ElevenLabsOptions.SectionName));
builder.Services.AddHttpClient("ElevenLabs", c => c.Timeout = TimeSpan.FromMinutes(2));
builder.Services.AddScoped<GW2RaidStats.Server.Services.RecapNarrationService>();
builder.Services.AddSingleton<GW2RaidStats.Server.Services.RecapNarrationJob>();

// Add Infrastructure services (database, import services)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseWebAssemblyDebugging();
}

app.UseHttpsRedirection();

// Serve Blazor WebAssembly static files.
// The app's own files (index.html, css, js) keep the same URL across deploys, so tell browsers
// and Cloudflare to revalidate them (cheap: ETag -> 304) instead of serving a stale copy.
// _framework/ is left alone: Blazor checks those files against blazor.boot.json itself.
static void NoCacheAppFiles(Microsoft.AspNetCore.StaticFiles.StaticFileResponseContext ctx)
{
    if (!ctx.Context.Request.Path.StartsWithSegments("/_framework"))
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache";
    }
}

app.UseBlazorFrameworkFiles();
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = NoCacheAppFiles });

// Serve HTML reports from storage
var storageOptions = app.Configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new StorageOptions();
var encountersPath = storageOptions.EncountersPath;

// Create directory if it doesn't exist (for first run)
if (!Directory.Exists(encountersPath))
{
    Directory.CreateDirectory(encountersPath);
}

// Configure MIME types for .zevtc files
var contentTypeProvider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".zevtc"] = "application/octet-stream";
contentTypeProvider.Mappings[".evtc"] = "application/octet-stream";

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.GetFullPath(encountersPath)),
    RequestPath = "/reports",
    ContentTypeProvider = contentTypeProvider,
    DefaultContentType = "text/html"
});

app.UseRouting();

app.MapControllers();

// Fallback to index.html for Blazor routing
app.MapFallbackToFile("index.html", new StaticFileOptions { OnPrepareResponse = NoCacheAppFiles });

app.Run();
