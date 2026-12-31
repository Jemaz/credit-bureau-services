using Common;
using Customer.Api;
using Seed;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiDefaults<CustomerDb>("Customer Service", db => db.Enum<LoanEligibility>("loan_eligibility"));
builder.Services.AddValidation();

var app = builder.Build();
app.UseApiDefaults();
app.MapCustomers();
app.MapInternal();

await app.MigrateAndRunAsync<CustomerDb>(args, CustomerSeed.RunAsync);
