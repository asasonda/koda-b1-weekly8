using Ewallet.Application.Repositories;
using EWallet.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Ewallet.IntegrasiTest.Integration.Fixtures;

public class EwalletApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            var topUpRepositoryMock = new Mock<ITopUpRequest>();

            var validTopUp = new TopUpRequests(
                transactionId: 10,
                walletId: 1,
                paymentMethodId: 1,
                amount: 50_000m,
                status: "PENDING",
                providerReference: "",
                expiresAtUtc: DateTime.UtcNow.AddHours(1),
                paidAtUtc: null
            );

            topUpRepositoryMock
                .Setup(repo => repo.GetByIdTopUp(1, It.IsAny<CancellationToken>()))
                .ReturnsAsync(validTopUp);

            topUpRepositoryMock
                .Setup(repo => repo.GetByIdTopUp(999, It.IsAny<CancellationToken>()))
                .ReturnsAsync((TopUpRequests?)null);

            topUpRepositoryMock
                .Setup(repo => repo.GetByIdTopUp(5000, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Simulated top-up repository failure"));

            services.RemoveAll<ITopUpRequest>();
            services.AddScoped<ITopUpRequest>(_ => topUpRepositoryMock.Object);
        });
    }
}