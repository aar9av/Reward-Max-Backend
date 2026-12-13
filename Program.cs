using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RewardMax.Api.Data;
using RewardMax.Api.Middleware;
using RewardMax.Api.Options;
using RewardMax.Api.Services;
using RewardMax.Api.Services.Interfaces;
using RewardMax.Api.Workers;

var builder = WebApplication.CreateBuilder(args);

// Load shared secrets from Reward_Max/User_Secrets/.env
builder.Configuration.AddSharedUserSecretsEnv(builder.Environment.ContentRootPath);

// 1. Strongly-typed Configuration Options
builder.Services.Configure<FirebaseOptions>(builder.Configuration.GetSection(FirebaseOptions.SectionName));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection(GeminiOptions.SectionName));
builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection(CacheOptions.SectionName));
builder.Services.Configure<RateLimitingOptions>(builder.Configuration.GetSection(RateLimitingOptions.SectionName));
builder.Services.Configure<CleanupJobOptions>(builder.Configuration.GetSection(CleanupJobOptions.SectionName));

// 2. Database (PostgreSQL via EF Core)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection (or DB_HOST / DB_PASSWORD) is required.");
}

builder.Services.AddDbContext<RewardMaxDbContext>(options =>
    options.UseNpgsql(connectionString));

// 3. Caching (In-Memory + optional Redis Distributed Cache)
builder.Services.AddMemoryCache();
var useRedis = builder.Configuration.GetValue<bool>("Cache:UseRedis");
var redisConn = builder.Configuration.GetConnectionString("Redis");
if (useRedis && !string.IsNullOrWhiteSpace(redisConn))
{
    builder.Services.AddStackExchangeRedisCache(options => options.Configuration = redisConn);
}

builder.Services.AddSingleton<IReferenceDataCacheService, ReferenceDataCacheService>();

// 4. Firebase JWT Authentication
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"];
if (string.IsNullOrWhiteSpace(firebaseProjectId))
{
    throw new InvalidOperationException(
        "Firebase:ProjectId (or FIREBASE_PROJECT_ID) is required.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = $"https://securetoken.google.com/{firebaseProjectId}";
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = $"https://securetoken.google.com/{firebaseProjectId}",
            ValidateAudience = true,
            ValidAudience = firebaseProjectId,
            ValidateLifetime = true
        };
    });

builder.Services.AddAuthorization();

// 5. Rate Limiting (5 requests/minute per authenticated user for adding cards/categories)
var mutationLimit = builder.Configuration.GetValue("RateLimiting:CatalogMutationPermitLimit", 5);
var mutationWindowSeconds = builder.Configuration.GetValue("RateLimiting:CatalogMutationWindowSeconds", 60);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("CatalogMutationPolicy", httpContext =>
    {
        var partitionKey = httpContext.User.FindFirstValue("user_id")
            ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = mutationLimit,
                Window = TimeSpan.FromSeconds(mutationWindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

// 6. Application Services & HTTP Clients
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddHttpClient<IGeminiService, GeminiService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<IFuzzyMatchService, FuzzyMatchService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();

// 7. Background Workers (Startup Cache Warmer + Nightly 12:00 AM Offer Cleanup)
builder.Services.AddHostedService<CacheWarmupHostedService>();
builder.Services.AddHostedService<OfferCleanupWorker>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Reward Max API (.NET 10)",
        Version = "v1",
        Description = "AI-Powered Credit Card Optimizer backend endpoints"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste your Firebase ID JWT token (without the 'Bearer ' prefix)."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Reward Max API v1");
        options.RoutePrefix = "swagger";
    });
}
else if (!string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase))
{
    app.UseHttpsRedirection();
}
// Allow public HTTPS origins (e.g. GitHub Pages) to reach local loopback APIs under Private Network Access
app.Use(async (context, next) =>
{
    if (string.Equals(
            context.Request.Headers["Access-Control-Request-Private-Network"],
            "true",
            StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers["Access-Control-Allow-Private-Network"] = "true";
    }

    await next();
});
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<FirebaseUserSyncMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "RewardMax.Api (.NET 10)" }))
    .AllowAnonymous();

app.MapControllers();

app.Run();
