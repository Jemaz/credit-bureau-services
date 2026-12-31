using System.Net;
using Common;
using Loan.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Unit;

// Proves that a failed call to another service gives 503 and does not leak the error text.
public class OutageTests
{
    [Theory]
    [InlineData(typeof(HttpRequestException), HttpStatusCode.ServiceUnavailable)]
    [InlineData(typeof(TaskCanceledException), HttpStatusCode.ServiceUnavailable)]
    [InlineData(typeof(InvalidOperationException), HttpStatusCode.InternalServerError)]
    public async Task Only_a_failed_service_call_gives_503(Type error, HttpStatusCode expected)
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:MetadataAddress"] = "http://localhost/unused",
            ["Auth:Issuer"] = "issuer",
            ["Auth:Audience"] = "audience",
        });
        builder.AddApiDefaults<LoanDb>("Test", _ => { });
        await using var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseApiDefaults();
        app.MapGet("/fail", string () => throw (Exception)Activator.CreateInstance(error, "secret detail")!).AllowAnonymous();
        await app.StartAsync(ct);

        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var response = await http.GetAsync("/fail", ct);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("secret detail", await response.Content.ReadAsStringAsync(ct));
    }
}
