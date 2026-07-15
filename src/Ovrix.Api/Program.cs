using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Ovrix.Api.Data;
using Ovrix.Api.Security;
using Ovrix.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---- Database (provider-swappable: Sqlite now, Postgres later via appsettings) ----
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var conn = builder.Configuration.GetConnectionString(provider)
           ?? "Data Source=ovrix.db";
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        opt.UseNpgsql(conn);
    else
        opt.UseSqlite(conn);
});

// ---- Auth ----
var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.Key))
    jwtOptions.Key = "dev-only-super-secret-key-change-me-please-32b+"; // dev fallback
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<JwtService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
        };
    });
builder.Services.AddAuthorization();

// ---- Business services ----
builder.Services.AddScoped<CostingService>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<AccountingService>();
builder.Services.AddScoped<SalePostingService>();
builder.Services.AddScoped<PurchasingService>();
builder.Services.AddScoped<VoucherService>();
builder.Services.AddScoped<TaxEngine>();
builder.Services.AddScoped<ProductionService>();

// ---- Web ----
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddCors(o => o.AddPolicy("web", p => p
    .WithOrigins("http://localhost:5173", "http://localhost:3000")
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Create + seed the database on startup (MVP; use migrations for production).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors("web");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Ok(new { service = "Ovrix ESS API", status = "ok" }));

app.Run();
