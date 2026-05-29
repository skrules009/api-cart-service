using Microsoft.EntityFrameworkCore;

using Serilog;
using api_cart_service.Data;
using api_cart_service.Repositories;
using api_cart_service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NAGP.Authentication;

// ==================== CONFIGURATION ====================
var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true)
    .AddEnvironmentVariables();
// ===================== Authentications ====================
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
{
    options.Authority = "https://login.microsoftonline.com/8d891756-83c0-4f87-a9eb-5577b0adad46/v2.0";

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateAudience = true,
        ValidAudience = "api://ecommerce-api-nagp2026"
    };
});

builder.Services.AddAuthorization();
// ==================== LOGGING ====================
Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Debug()
        .WriteTo.Console()
        .WriteTo.File("logs/cart-service-.txt", rollingInterval: RollingInterval.Day)
        .CreateLogger();

builder.Host.UseSerilog();

// ==================== DEPENDENCY INJECTION ====================
builder.Services.AddDbContext<CartDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

builder.Services.AddScoped<ICartRepository, CartRepository>();
builder.Services.AddScoped<ICartService, CartServiceImpl>();

// ==================== API & CONTROLLERS ====================
builder.Services.AddControllers();

// ==================== SWAGGER / OPENAPI ====================
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Cart Service API",
        Version = "v1",
        Description = "Microservice for managing shopping carts"
    });
});

// ==================== CORS ====================
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policyBuilder =>
    {
        policyBuilder
            .AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});

// ==================== HEALTH CHECKS ====================
builder.Services.AddHealthChecks();

// ==================== BUILD APP ====================
// Add authentication services
//builder.Services.AddHttpContextAccessor();
//builder.Services.AddScoped<UserContext>();
//builder.Services.AddScoped<AuthorizationHelper>();

var app = builder.Build();

// Add authentication middleware (BEFORE routing)
app.UseMiddleware<AuthenticationMiddleware>();

// ==================== MIDDLEWARE - LOGGING ====================
app.UseSerilogRequestLogging();

// ==================== MIDDLEWARE - SWAGGER ====================
if (app.Environment.IsDevelopment())
{
    Log.Information("Development environment detected - enabling Swagger");

    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Cart Service v1");
        options.RoutePrefix = string.Empty;
    });
}

// ==================== MIDDLEWARE - SECURITY & CORS ====================
app.UseHttpsRedirection();
app.UseCors("AllowAll");

// ==================== MIDDLEWARE - ROUTING ====================
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// ==================== ENDPOINTS ====================
app.MapGet("/health", () => new { status = "Healthy" });
app.MapControllers();

// ==================== DATABASE MIGRATIONS ====================
Log.Information("Applying database migrations...");
// ==================== APPLY MIGRATIONS & SEED DATA ====================
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CartDbContext>();

    try
    {
        // Check if database exists
        var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();

        if (pendingMigrations.Any())
        {
            Log.Information("📦 Pending migrations found. Applying migrations...");
            await dbContext.Database.MigrateAsync();
            Log.Information("✅ Migrations applied successfully");
        }
        else
        {
            Log.Information("✅ Database is up to date. No migrations needed.");
        }


    }
    catch (Exception ex)
    {
        Log.Error(ex, "❌ Error during database migration or seeding");
        throw;
    }
}


// ==================== RUN APPLICATION ====================
try
{
    Log.Information("Starting Cart Service");
    Log.Information("Swagger UI will be available at: https://localhost:7004/");
    Log.Information("Health check available at: https://localhost:7004/health");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Cart Service terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}