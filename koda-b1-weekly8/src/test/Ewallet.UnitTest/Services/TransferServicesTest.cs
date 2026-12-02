using Ewallet.Application.Abstraction.Persistence;
using Ewallet.Application.DTOs;
using Ewallet.Application.Repositories;
using Ewallet.Application.Services;
using EWallet.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Ewallet.IntegrasiTest.Unit.Services;

public class TransferServiceTests
{
    private readonly Mock<ITransferRepository> _transferRepositoryMock;
    private readonly Mock<IWalletRepository> _walletRepositoryMock;
    private readonly Mock<ITransactionRepository> _transactionRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly TransferService _service;

    public TransferServiceTests()
    {
        _transferRepositoryMock = new Mock<ITransferRepository>();
        _walletRepositoryMock = new Mock<IWalletRepository>();
        _transactionRepositoryMock = new Mock<ITransactionRepository>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _service = new TransferService(
            _transferRepositoryMock.Object,
            _walletRepositoryMock.Object,
            _transactionRepositoryMock.Object,
            NullLogger<TransferService>.Instance,
            _unitOfWorkMock.Object
        );
    }

    [Fact]
    public async Task TransferAsync_WhenSenderAndReceiverAreSame_ShouldThrowInvalidOperationException()
    {
        // Arrange
        long walletId = 1;
        var request = new TransferRequest(walletId, walletId, 10_000m, "Self transfer");

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.TransferAsync(request, CancellationToken.None));

        Assert.Equal("Tidak dapat transfer ke wallet sendiri", exception.Message);
        _unitOfWorkMock.Verify(
            u => u.BeginTrasactionAsync(It.IsAny<CancellationToken>()),
            Times.Never()
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5000)]
    public async Task TransferAsync_WhenAmountIsZeroOrNegative_ShouldThrowArgumentException(decimal amount)
    {
        // Arrange
        var request = new TransferRequest(1, 2, amount, "Invalid amount");

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.TransferAsync(request, CancellationToken.None)
        );

        Assert.Equal("Nominal transfer harus lebih dari 0", exception.Message);
        _unitOfWorkMock.Verify(
            u => u.BeginTrasactionAsync(It.IsAny<CancellationToken>()),
            Times.Never()
        );
    }


    [Fact]
    public async Task TransferAsync_WhenRepositoryFails_ShouldPropagateException()
    {
        // Arrange
        var request = new TransferRequest(1, 2, 10_000m, "DB timeout");

        _unitOfWorkMock
            .Setup(u => u.BeginTrasactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Simulated database timeout"));

        // Act & Assert
        await Assert.ThrowsAsync<TimeoutException>(
            () => _service.TransferAsync(request, CancellationToken.None)
        );
    }
}