using Common;
using Loan.Api;
using Seed;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiDefaults<LoanDb>("Loan Service", db => db.Enum<LoanStatus>("loan_status").Enum<LitigationStatus>("litigation_status"));
builder.Services.AddValidation();
builder.Services.AddSingleton(new GracePeriod(int.Parse(builder.Configuration.Required("Delinquency:GraceDays"))));
builder.AddServiceTokens();
builder.AddServiceClient<CustomerClient>("Customer");
builder.AddServiceClient<InstitutionClient>("Identity");

var app = builder.Build();
app.UseApiDefaults();
app.MapLoans();
app.MapPayments();
app.MapLitigations();
app.MapInternal();

await app.MigrateAndRunAsync<LoanDb>(args, LoanSeed.RunAsync);
