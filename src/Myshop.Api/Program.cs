// Program.cs
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Myshop.Core.Models;
using Myshop.Core.Interfaces;
using Myshop.Api.Hubs;



using Myshop.Api.Security;
using Myshop.Infrastructure.Repo;
using Myshop.Infrastructure.Repositories;
using Myshop.Infrastructure.Context;
using Myshop.Application.Services;
using Myshop.Application.Interfaces;
using Myshop.Application.Emails;
using Myshop.Infrastructure.Emails;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// Load environment-specific appsettings
if (builder.Environment.IsProduction())
{
    builder.Configuration.AddJsonFile("appsettings.Production.json", optional: true, reloadOnChange: true);
}

// Load environment variables (override config files)
builder.Configuration.AddEnvironmentVariables("MYSHOP_");

var jwtSettings = builder.Configuration.GetSection("Jwt");
var jwtKey = Environment.GetEnvironmentVariable("MYSHOP_JWT_KEY") 
    ?? jwtSettings["Key"] 
    ?? throw new InvalidOperationException("JWT Key is not configured. Set MYSHOP_JWT_KEY environment variable.");
builder.Configuration["Jwt:Key"] = jwtKey;
var key = Encoding.UTF8.GetBytes(jwtKey);

// Add DbContext with PostgreSQL
var connectionString = Environment.GetEnvironmentVariable("MYSHOP_DB_CONNECTION")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Database connection string is not configured. Set MYSHOP_DB_CONNECTION environment variable.");

if (builder.Environment.IsProduction() && connectionString.Contains("localhost", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        "Production DB connection is pointing to localhost. Set MYSHOP_DB_CONNECTION (or DATABASE_URL) to your Railway/Render PostgreSQL connection string.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, b => b.MigrationsAssembly("Myshop.Infrastructure")));

builder.Services.AddIdentity<AppUser, IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddCors(options =>
{
    // Merge defaults + configured origins so one bad env value does not block valid frontend domains.
    var defaultOrigins = new[] { "http://localhost:5173" };

    var configuredOriginsRaw = string.Join(
        ",",
        Environment.GetEnvironmentVariable("MYSHOP_ALLOWED_ORIGINS"),
        Environment.GetEnvironmentVariable("MYSHOP_FRONTEND_URL"),
        builder.Configuration["AllowedOrigins"]);

    var origins = configuredOriginsRaw.Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Concat(defaultOrigins)
        .Select(o => o.TrimEnd('/'))
        .Where(o => !string.IsNullOrWhiteSpace(o))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
    
    options.AddPolicy("ReactApp", policy =>
    {
        policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwtIssuer = Environment.GetEnvironmentVariable("MYSHOP_JWT_ISSUER") 
        ?? jwtSettings["Issuer"] 
        ?? "Myshop.Api";
    var jwtAudience = Environment.GetEnvironmentVariable("MYSHOP_JWT_AUDIENCE") 
        ?? jwtSettings["Audience"] 
        ?? "Myshop.Client";
    
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        RoleClaimType = ClaimTypes.Role
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            
            // Check if request is for SignalR hub
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/orders"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddScoped<IVendorContext, VendorContext>();
builder.Services.AddScoped<IVendorService, VendorService>();
// builder.Services.AddScoped<IVendorRepo, VendorRepo>();

builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepo, OrderRepo>();
// builder.Services.AddScoped<ICommissionService, CommissionService>();
builder.Services.AddScoped<IProductRepo, ProductRepo>();
builder.Services.AddScoped<IVendorRepo, VendorRepo>();
 builder.Services.AddScoped<IEmailService, SmtpEmailService>();     // dev
// After builder.Services.AddControllers(); — add:
builder.Services.AddSignalR();
builder.Services.AddScoped<IOrderNotifier, SignalROrderNotifier>();
builder.Services.AddHttpClient();

// After app.MapControllers(); — add:
// ── Email ──────────────────────────────────────────────────────────────────────
//  if (builder.Environment.IsProduction())
    //builder.Services.AddScoped<IEmailService, SendGridEmailService>();
//else
  //  builder.Services.AddScoped<IEmailService, SmtpEmailService>();

builder.Services.AddHttpContextAccessor();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<AppDbContext>();
    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    
    await DataSeeder.SeedAsync(context, userManager, roleManager);
}

app.MapHub<OrderHub>("/hubs/orders", options =>
{
    options.ApplicationMaxBufferSize = 64 * 1024;
    options.TransportMaxBufferSize = 64 * 1024;
}).RequireCors("ReactApp");

app.UseSession();
app.UseHttpsRedirection();
app.UseCors("ReactApp");
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
