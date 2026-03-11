using QuiptMapping.Adapters;
using QuiptMapping.Api.Services;
using QuiptMapping.Inference;
using QuiptMapping.Validation;
using QuiptMapping.XsltGen;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Quipt Mapping API", Version = "v1" });
});

builder.Services.AddScoped<QuiptSpecAdapter>();
builder.Services.AddScoped<ChannelSpecAdapter>();
builder.Services.AddInferenceServices();
builder.Services.AddScoped<IXsltGenerator, XsltGenerator>();
builder.Services.AddScoped<IXsltValidator, XsltValidator>();
builder.Services.AddScoped<MappingService>();

// Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.Run();
