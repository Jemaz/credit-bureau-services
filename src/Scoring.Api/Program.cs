using Common;
using Scoring.Api;

var builder = WebApplication.CreateBuilder(args);
builder.AddApiDefaults<ScoringDb>("Scoring Service", db => db.Enum<Grade>("credit_grade"));
builder.Services.AddValidation();
builder.AddServiceTokens();
builder.AddServiceClient<CustomerClient>("Customer");
builder.AddServiceClient<LoanClient>("Loan");
builder.Services.AddScoped<Scorer>();
if (!ApiDefaults.GeneratesDocuments) builder.Services.AddHostedService<ScoringJob>();

var app = builder.Build();
app.UseApiDefaults();
app.MapCreditScores();

await app.MigrateAndRunAsync<ScoringDb>(args, (_, _) => Task.FromResult(0));
