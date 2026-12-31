using Common;
using Identity.Api;
using Seed;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiDefaults<IdentityDb>("Identity Service", db => db.Enum<Role>("user_role").Enum<CustomerAccess>("customer_access"));
builder.Services.AddValidation();
builder.AddLoginRateLimit();
builder.Services.AddSingleton<SigningKey>();
builder.Services.AddSingleton<TokenIssuer>();
// Decision: more PBKDF2 rounds than the framework default of 100000, the OWASP value for PBKDF2 with SHA-512.
builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);
builder.Services.AddSingleton<PasswordHasher<User>>();

var app = builder.Build();
app.UseApiDefaults();
app.UseRateLimiter();
app.MapDiscovery();
app.MapAuth();
app.MapUsers();
app.MapInternal();

await app.MigrateAndRunAsync<IdentityDb>(args, (db, _) => IdentitySeed.RunAsync(db, app.Services.GetRequiredService<PasswordHasher<User>>()));
