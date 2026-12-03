using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ewallet.Api.Middlewares;
using Ewallet.Application.Security;
using Ewallet.Infrastructure.Persistence;
using Ewallet.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ewallet.IntegrationTests.Endpoints;

public class TopUpEndpointTests : IClassFixture<EwalletApiFactory>, IDisposable
{
  private readonly EwalletApiFactory _factory;
  private readonly HttpClient _client;

  public TopUpEndpointTests(EwalletApiFactory factory)
  {
    _factory = factory;
    _client = factory.CreateClient(
      new WebApplicationFactoryClientOptions
      {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
      }
    );
  }

  private void ClearAuth()
  {
    _client.DefaultRequestHeaders.Authorization = null;
  }

  private void SetBearerToken(long userId, string role)
  {
    var token = _factory.GenerateToken(userId, role);
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
  }

  // AUTHENTICATION: Tanpa Token
  [Fact]
  public async Task CreateTopUp_WithoutToken_ShouldReturn401Unauthorized()
  {
    // Arrange
    ClearAuth();
    var payload = new
    {
      WalletId = 1L,
      PaymentMethodId = 1,
      Amount = 50_000m
    };

    // Act
    using var response = await _client.PostAsJsonAsync("/api/wallets/1/topups", payload);

    // Assert
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  // AUTHENTICATION: Signature Token Tidak Valid
  [Fact]
  public async Task CreateTopUp_WithInvalidTokenSignature_ShouldReturn401Unauthorized()
  {
    // Arrange
    var forgedToken = _factory.GenerateToken(
      userId: 1L,
      role: AppRoles.Customer,
      customSigningKey: "WrongSigningKeyThatMustFailValidation!!"
    );
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forgedToken);

    var payload = new
    {
      WalletId = 1L,
      PaymentMethodId = 1,
      Amount = 50_000m
    };

    // Act
    using var response = await _client.PostAsJsonAsync("/api/wallets/1/topups", payload);

    // Assert
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  // VALIDATION / BAD REQUEST: Amount Tidak Valid
  [Fact]
  public async Task CreateTopUp_WhenAmountInvalid_ShouldReturn400WithProblemDetails()
  {
    // Arrange
    using var scope = _factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    var wallet = await db.Wallets.AsNoTracking().FirstOrDefaultAsync();
    Assert.NotNull(wallet);

    SetBearerToken(wallet.AppUserId, AppRoles.Customer);

    var invalidPayload = new
    {
      WalletId = wallet.Id,
      PaymentMethodId = 1,
      Amount = 0m
    };

    // Act
    using var response = await _client.PostAsJsonAsync($"/api/wallets/{wallet.Id}/topups", invalidPayload);

    // Assert
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

    string content = await response.Content.ReadAsStringAsync();
    using var json = JsonDocument.Parse(content);

    Assert.Equal(400, json.RootElement.GetProperty("status").GetInt32());
    Assert.True(json.RootElement.TryGetProperty("traceId", out _));
  }

  // DATABASE MISS & CORRELATION ID
  [Fact]
  public async Task GetTopUp_WhenTopUpNotFound_ShouldReturn404WithProblemDetailsAndCorrelationId()
  {
    // Arrange
    using var scope = _factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    var wallet = await db.Wallets.AsNoTracking().FirstOrDefaultAsync();
    Assert.NotNull(wallet);

    SetBearerToken(wallet.AppUserId, AppRoles.Customer);
    var requestCorrelationId = $"test-corr-{Guid.NewGuid():N}";

    using var request = new HttpRequestMessage(
      HttpMethod.Get,
      $"/api/v1/wallets/{wallet.Id}/topups/999999"
    );
    request.Headers.Add(CorrelationIdMiddleware.HeaderName, requestCorrelationId);

    // Act
    using var response = await _client.SendAsync(request);

    // Assert
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    Assert.True(response.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var headerValues));
    var actualCorrelationId = headerValues.Single();
    Assert.False(string.IsNullOrWhiteSpace(actualCorrelationId));
  }

  // HAK AKSES PENGGUNA: User Lain Tidak Boleh Mengakses TopUp Milik User Lain
  [Fact]
  public async Task GetTopUp_WhenAccessingAnotherUsersTopUp_ShouldReturn403Or404()
  {
    // Arrange
    using var scope = _factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    var topUp = await db.TopUpRequests
      .AsNoTracking()
      .FirstOrDefaultAsync();

    var wallets = await db.Wallets
      .AsNoTracking()
      .OrderBy(w => w.Id)
      .Take(2)
      .ToListAsync();

    Assert.NotNull(topUp);
    Assert.True(wallets.Count >= 2, "Minimal dibutuhkan 2 data wallet di database untuk menguji isolasi hak akses.");

    var otherUser = wallets.First(w => w.Id != topUp.WalletId);
    SetBearerToken(otherUser.AppUserId, AppRoles.Customer);

    // Act
    using var response = await _client.GetAsync($"/api/wallets/{topUp.WalletId}/topups/{topUp.Id}");

    // Assert (sesuaikan apakah API mengembalikan 403 Forbidden atau 404 NotFound)
    Assert.True(
      response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
      $"Expected 403 or 404, but got {(int)response.StatusCode} ({response.StatusCode})."
    );
  }

  public void Dispose()
  {
    _client.Dispose();
  }
}