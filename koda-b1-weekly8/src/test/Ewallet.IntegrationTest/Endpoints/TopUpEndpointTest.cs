using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ewallet.IntegrasiTest.Integration.Fixtures;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Ewallet.IntegrasiTest.Integration.Endpoints;

public class TopUpEndpointTests : IClassFixture<EwalletApiFactory>, IDisposable
{
    private readonly HttpClient _client;

    public TopUpEndpointTests(EwalletApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task GetTopUp_WhenTopUpNotFound_ShouldReturn404()
    {
        string url = "/api/wallets/999/topups/detail";
        using var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PostTopUp_WhenRequestInvalid_ShouldReturn400()
    {
        string url = "/api/wallets/1/topups";
        var invalidPayload = new
        {
            WalletId = 1L,
            PaymentMethodId = 1,
            Amount = 0m
        };

        using var response = await _client.PostAsJsonAsync(url, invalidPayload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}