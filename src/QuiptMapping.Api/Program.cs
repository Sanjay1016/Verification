using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QuiptMapping.Adapters;
using QuiptMapping.Api.Security;
using QuiptMapping.Api.Services;
using QuiptMapping.Inference;
using QuiptMapping.Ml;
using QuiptMapping.Validation;
using QuiptMapping.XsltGen;

// Web API host: mapping endpoints, optional web UI, Swagger in dev, ML settings from config/ml.json.
var builder = WebApplication.CreateBuilder(args);

// Web API controllers and Swagger/OpenAPI setup.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Quipt Mapping API",
        Version = "v1",
        Description = "Attribute mapping + XSLT 1.0. Optional tabular ONNX + MiniLM (hybrid) per config/ml.json. Catalog profiles (desktops/laptops/smartphones × Amazon/eBay/Best Buy demo) via GET /api/CatalogProfiles and catalogProfileKey on POST /api/Mapping/generate. Raw XSLT as XML: POST /api/Mapping/generate/xslt. Optional API key: set requireApiKey in config/api_security.json for /api/* routes."
    });
});

// Readers for Quipt + channel specs, then the matcher service graph.
builder.Services.AddScoped<QuiptSpecAdapter>();
builder.Services.AddScoped<ChannelSpecAdapter>();
builder.Services.AddInferenceServices();

// Load api_security.json and ml.json from the project folder, then register ML helpers.
var contentRootForConfig = ResolveContentRoot(builder.Environment);
var apiSecurity = ApiSecurityLoader.Load(contentRootForConfig);
builder.Services.AddSingleton(apiSecurity);

var mlConfig = LoadMlConfig(builder.Environment, builder.Configuration);
builder.Services.AddQuiptMappingMl(mlConfig, contentRootForConfig);

// Build XSLT, validate it, and keep the catalog profile list in memory for "guess the channel" mode.
builder.Services.AddScoped<IXsltGenerator, XsltGenerator>();
builder.Services.AddScoped<IXsltValidator, XsltValidator>();
builder.Services.AddSingleton(_ =>
    new CatalogProfileRegistry(RepositoryPaths.ResolveProjectRoot(builder.Environment.ContentRootPath)));
builder.Services.AddScoped<MappingService>();

// Log to the console (and debug window) for local runs.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var app = builder.Build();

// Serve wwwroot and show Swagger when ASPNETCORE_ENVIRONMENT is Development.
app.UseDefaultFiles();
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Optional API key check from config before controller code runs.
app.UseMiddleware<ApiKeyMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
    .WithTags("Health")
    .WithName("HealthCheck");

// Map /api/... routes to controller classes.
app.MapControllers();

Console.WriteLine();
Console.WriteLine("  Web UI: open the base URL printed above (e.g. http://localhost:5000/)");
Console.WriteLine("  Swagger (Development): add /swagger");
Console.WriteLine();

app.Run();

// Try to start with the folder that contains config/ so paths work from Visual Studio or dotnet run.
static string ResolveContentRoot(IWebHostEnvironment env)
{
    var dir = env.ContentRootPath;
    if (File.Exists(Path.Combine(dir, "config", "ml.json"))) return dir;
    var up = Path.GetFullPath(Path.Combine(dir, "..", ".."));
    if (Directory.Exists(Path.Combine(up, "config"))) return up;
    return Directory.GetCurrentDirectory();
}

// Read ml.json from a few common folders; apply QUIPTMAPPING_MODE from env/config if set.
static MlConfig LoadMlConfig(IWebHostEnvironment env, IConfiguration configuration)
{
    var modeFromConfig = configuration[MlConfigLoader.ModeEnvironmentVariable];
    var candidates = new[]
    {
        Path.Combine(env.ContentRootPath, "config", "ml.json"),
        Path.Combine(Directory.GetCurrentDirectory(), "config", "ml.json"),
        Path.Combine(Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "..")), "config", "ml.json")
    };
    // Use the first path that exists; if none, turn ML off with safe defaults.
    foreach (var p in candidates)
    {
        if (File.Exists(p))
        {
            var json = File.ReadAllText(p);
            var cfg = JsonSerializer.Deserialize<MlConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                      ?? new MlConfig();
            return MlConfigLoader.ApplyEnvironmentOverride(cfg, modeFromConfig);
        }
    }
    return MlConfigLoader.ApplyEnvironmentOverride(new MlConfig { Enabled = false, Mode = "heuristic_only" }, modeFromConfig);
}
