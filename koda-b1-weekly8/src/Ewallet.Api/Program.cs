using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using Ewallet.Api.Middlewares;
using Ewallet.Api.Seeding;
using Ewallet.Application.Services;
using Ewallet.Infrastructure;
using Ewallet.Infrastructure.Identity;
using Ewallet.Infrastructure.Persistence;
using Ewallet.Infrastructure.Seeding;
using KodaStore.Api.Middleware;
using KodaStore.Application.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing.Tree;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Tokens;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllersWithViews();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddProblemDetails(
    option =>
    {
        option.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions["CorrelationId"] = context.HttpContext.TraceIdentifier;
            // context.ProblemDetails.Instance ??= context.HttpContext.Request.Path.Value;
            // context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        };
    }
);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        name: "sql-server",
        tags: new[] { "ready" }
    );
    
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var jwtOption = builder.Configuration
    .GetSection(JwtOptions
    .SectionName).Get<JwtOptions>() ?? throw new InvalidOperationException("Konfigurasi JWT belum tersedia");

if (string.IsNullOrWhiteSpace(jwtOption.Issuer))
{
    throw new InvalidOperationException("Jwt: Issuer wajib diisi");
}

if (string.IsNullOrWhiteSpace(jwtOption.Audience))
{
    throw new InvalidOperationException("Jwt: Audience wajib diisi");
}

if (jwtOption.AccessTokenMinutes is < 1 or > 60)
{
    throw new InvalidOperationException("Jwt: ACCESS Token Minutes antara 1 - 60");
}
byte[] signingKeyBytes;
try
{
    signingKeyBytes = Convert.FromBase64String(jwtOption.SigningKeyBase64);
}
catch (FormatException e)
{
    throw new InvalidOperationException("Jwt: SigingKeyBase64 tidak menggunakan Base64 yg valid", e);
}

if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT signing key minimal harus 32 byte");
}


builder.Services.AddScoped<IUserServices, UserServices>();
builder.Services.AddScoped<IWalletServices, WalletServices>();
builder.Services.AddScoped<ITopUpRequestServices, TopUpRequestService>();
builder.Services.AddScoped<IPaymentMethodServices, PaymentMethodServices>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<IWalletHistoryService, WalletHistoryService>();

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(option =>
{
    option.AddPolicy("ReactClient", policy =>
    {
        policy.WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
        .AllowCredentials();
    });
});

builder.Services.AddRateLimiter(option =>
{
    option.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    option.AddPolicy("auth-login", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"login:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(3),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        );
    });

    option.AddPolicy("auth-register", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"register:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        );
    });

    option.AddPolicy("auth-refresh", context =>
    {
       var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";
       return RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: $"refresh:{ip}",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(2),
            QueueLimit = 0,
            AutoReplenishment = true
        }
       ); 
    });
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(option =>
    {
        option.MapInboundClaims = false;
        option.IncludeErrorDetails = false;
        option.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOption.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtOption.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AppPolicies.CanManageWallet, policy =>
        policy.RequireRole("CUSTOMER")
    );

    options.AddPolicy(AppPolicies.CanManageUser, policy =>
        policy.RequireRole("ADMIN")
    );
});

if (builder.Environment.IsDevelopment())
{
    builder.Services
    .AddHttpClient("Shipping", client =>
    {
        var baseUrl = builder.Configuration["ExternalServices:Shipping:BaseUrl"];

        client.BaseAddress = new Uri(
            baseUrl ?? throw new InvalidOperationException(
                "Shipping baseUrl belum tersedia"));
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddStandardResilienceHandler(option =>
    {
        
        option.TotalRequestTimeout.Timeout =
            TimeSpan.FromSeconds(12);
        
        option.AttemptTimeout.Timeout =
            TimeSpan.FromSeconds(3);
        option.Retry.MaxRetryAttempts = 2;
        option.Retry.Delay =
            TimeSpan.FromMilliseconds(500);
        option.Retry.UseJitter = true;
        option.Retry.DisableForUnsafeHttpMethods();

        
        option.CircuitBreaker.FailureRatio = 0.5;
        option.CircuitBreaker.MinimumThroughput = 4;
        option.CircuitBreaker.SamplingDuration =
            TimeSpan.FromSeconds(20);
        option.CircuitBreaker.BreakDuration =
            TimeSpan.FromSeconds(10);


    });
}

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    var db = services.GetRequiredService<AppDbContext>();

    await UserSeedData.SeedAsync(
        userManager,
        db,
        CancellationToken.None
    );
}

if (app.Environment.IsDevelopment())
{
    app.MapGet("api/v1/demo/shipping", async Task<IResult> (
        string? scenario, IHttpClientFactory factory, ILoggerFactory loggerFactory, CancellationToken ct
    ) =>
    {
        var logger = loggerFactory.CreateLogger("KodaStore.Shipping");

        using var client = factory.CreateClient("Shipping");
        try
        {
            var path = "/shipping/quote?scenario="
                + Uri.EscapeDataString(scenario ?? "normal");

            using var response = await client.GetAsync(path, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Shipping returned {StatusCode}", (int)response.StatusCode);

                return Results.Problem(
                    title: "Shipping Unavailable",
                    statusCode: 503);
            }

            var body = await response.Content.ReadAsStringAsync(ct);

            return Results.Content(body, "application/json");
        }
        catch (TimeoutRejectedException)
        {
            logger.LogWarning("Shipping Request Time out");

            return Results.Problem(
                title: "Shipping timeout",
                statusCode: 504
            );
        }
        catch (BrokenCircuitException)
        {
            logger.LogWarning("Shipping circuit breaker is open");

            return Results.Problem(
                title: "Shipping temporarily unavailable",
                statusCode: 503
            );
        }
        catch (HttpRequestException e)
        {
            logger.LogError(e, "Shipping connection failed");
            return Results.Problem(
                title: "Shipping connection failed",
                statusCode: 503);
        }

    }).AllowAnonymous();

    using var scope = app.Services.CreateScope();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<long>>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    var bootstrapAdminEmail = app.Configuration["RoleBootstrap:AdminEmail"];

    await RoleSeedData.SeedAsync(
        roleManager,
        userManager,
        bootstrapAdminEmail);
        
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestTimingMiddleware>();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseRouting();

app.UseCors("ReactClient");

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions
    {
        Predicate = _ => false
    }
    ).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

app.MapControllers();

app.Run();