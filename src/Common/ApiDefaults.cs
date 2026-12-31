using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Npgsql.NameTranslation;

namespace Common;

public static class ApiDefaults
{
    private const string ApiVersion = "v1";

    public static bool GeneratesDocuments { get; } = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

    public static void AddApiDefaults<TDb>(this WebApplicationBuilder builder, string title, Action<NpgsqlDbContextOptionsBuilder> mapEnums) where TDb : DbContext
    {
        var config = builder.Configuration;
        config.Sources.Insert(0, new JsonConfigurationSource
        {
            Path = "appsettings.json",
            Optional = true,
            FileProvider = new PhysicalFileProvider(AppContext.BaseDirectory),
        });
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = 1024 * 1024;
        });

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddProblemDetails();
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
            json.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            // Decision: a missing or unknown field is refused. We need this because explicitness is important in this business domain.
            json.SerializerOptions.RespectRequiredConstructorParameters = true;
            json.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        });

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<Actor>();
        builder.Services.AddSingleton<AuditInterceptor>();
        builder.Services.AddDbContext<TDb>((services, db) => db
            .UseNpgsql(config.GetConnectionString("Database"), mapEnums)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(services.GetRequiredService<AuditInterceptor>()));
        builder.Services.AddHealthChecks().AddDbContextCheck<TDb>();

        AddAuth(builder);
        AddOpenApiDocument(builder, title);
    }

    private static readonly NpgsqlNullNameTranslator KeepNames = new();

    // Decision: fixed values are PostgreSQL enums, so the database refuses any other value. The labels are the C# names.
    public static NpgsqlDbContextOptionsBuilder Enum<TEnum>(this NpgsqlDbContextOptionsBuilder db, string name) where TEnum : struct, Enum =>
        db.MapEnum<TEnum>(name, nameTranslator: KeepNames);

    private static void AddAuth(WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(jwt =>
        {
            jwt.MetadataAddress = builder.Configuration.Required("Auth:MetadataAddress");
            jwt.RequireHttpsMetadata = false;
            jwt.MapInboundClaims = false;
            jwt.TokenValidationParameters.ValidIssuer = builder.Configuration.Required("Auth:Issuer");
            jwt.TokenValidationParameters.ValidAudience = builder.Configuration.Required("Auth:Audience");
            jwt.TokenValidationParameters.ValidAlgorithms = ["PS256"];
            jwt.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            jwt.TokenValidationParameters.RoleClaimType = ClaimNames.Role;
        });

        // Decision: an endpoint without an explicit rule is closed, not open.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    private static void AddOpenApiDocument(WebApplicationBuilder builder, string title) =>
        builder.Services.AddOpenApi(ApiVersion, options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo { Title = title, Version = ApiVersion };
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" },
            };
            document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
            return Task.CompletedTask;
        }));

    public static void UseApiDefaults(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            // Decision: a needed service that fails or does not answer in time gives 503, so a caller knows that a later try can work.
            StatusCodeSelector = error => error is HttpRequestException or TaskCanceledException
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages();
        app.Use(AddSecurityHeaders);
        app.UseSwaggerUI(ui => ui.SwaggerEndpoint($"/openapi/{ApiVersion}.json", app.Environment.ApplicationName));
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi().AllowAnonymous();
        app.MapHealthChecks("/health").AllowAnonymous();
    }

    private static Task AddSecurityHeaders(HttpContext http, RequestDelegate next)
    {
        // The exception handler clears the headers, so they are set at the moment the response starts.
        http.Response.OnStarting(() =>
        {
            var headers = http.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            // Decision: Swagger UI needs its own scripts and styles. Every other response is data and may load nothing.
            if (!http.Request.Path.StartsWithSegments("/swagger"))
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                headers.CacheControl = "no-store";
            }
            return Task.CompletedTask;
        });
        return next(http);
    }

    // Decision: each service migrates its own database at start, so one command brings the system up.
    // EF Core takes a database lock during a migration.
    // The argument "seed" adds the demo data and stops, without starting the service.
    public static async Task MigrateAndRunAsync<TDb>(this WebApplication app, string[] args, Func<TDb, DateOnly, Task<int>> seed) where TDb : DbContext
    {
        var seedOnly = args is ["seed"];
        // The OpenAPI generator starts the app during a build, where no database exists.
        if (!GeneratesDocuments) await MigrateAsync(app, seedOnly, seed);
        if (!seedOnly) await app.RunAsync();
    }

    private static async Task MigrateAsync<TDb>(WebApplication app, bool seedOnly, Func<TDb, DateOnly, Task<int>> seed) where TDb : DbContext
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDb>();
        await db.Database.MigrateAsync();
        if (!seedOnly && !app.Configuration.GetValue("Seed:Enabled", false)) return;

        var added = await seed(db, scope.ServiceProvider.GetRequiredService<TimeProvider>().Today());
        if (seedOnly) Console.WriteLine(added == 0 ? "The demo data is already there." : $"Added {added} rows of demo data.");
    }

    public static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    // Decision: due dates follow the calendar day in Kuwait (UTC+3, no summer time).
    public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(3)).DateTime);
}
