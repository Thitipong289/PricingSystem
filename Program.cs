using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PricingSystem.Data;
using PricingSystem.Endpoints;
using PricingSystem.Services;
using PricingSystem.Services.Rules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=pricing.db"));

builder.Services.AddSingleton<JsonSerializerOptions>(_ => new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
});

builder.Services.AddSingleton<IRuleHandler, WeightTierHandler>();
builder.Services.AddSingleton<IRuleHandler, RemoteZoneSurchargeHandler>();
builder.Services.AddSingleton<IRuleHandler, TimeWindowPromotionHandler>();
builder.Services.AddSingleton<IRuleHandler, SupportedZoneHandler>();

builder.Services.AddSingleton<IBulkJobQueue, BulkJobQueue>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddHostedService<BulkPricingWorker>();

var app = builder.Build();

app.UseCors("AllowAll");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", timestamp_utc = DateTime.UtcNow }));
app.MapQuoteEndpoints();
app.MapRuleEndpoints();

app.Run();

public partial class Program { }
