using EWallet.Domain.Entities;

namespace Ewallet.UnitTest.Domain;

public class TopUpRequestTest
{
    [Fact]
    public void Constructor_WhenValidData_ShouldCreateTopUpRequest()
    {
        // Arrange
        long transactionId = 1;
        long walletId = 2;
        int paymentMethodId = 1;
        decimal amount = 100_000m;
        var expiresAt = DateTime.UtcNow.AddHours(1);

        // Act
        var result = new TopUpRequests(
            transactionId,
            walletId,
            paymentMethodId,
            amount,
            "PENDING",
            "PROVIDER-001",
            expiresAt,
            null
        );

        // Assert
        Assert.Equal(transactionId, result.TransactionId);
        Assert.Equal(walletId, result.WalletId);
        Assert.Equal(paymentMethodId, result.PaymentMethodId);
        Assert.Equal(amount, result.Amount);
        Assert.Equal("PENDING", result.Status);
        Assert.Equal("PROVIDER-001", result.ProviderReference);
        Assert.Equal(expiresAt, result.ExpiresAtUtc);
        Assert.Null(result.PaidAtUtc);
    }

    [Fact]
    public void Constructor_WhenTransactionIdIsInvalid_ShouldThrowArgumentException()
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                0, 2, 1, 100_000m,
                "PENDING", null, null, null
            )
        );
    }

    [Fact]
    public void Constructor_WhenWalletIdIsInvalid_ShouldThrowArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                1, 0, 1, 100_000m,
                "PENDING", null, null, null
            )
        );
    }

    [Fact]
    public void Constructor_WhenPaymentMethodIdIsInvalid_ShouldThrowArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                1, 2, 0, 100_000m,
                "PENDING", null, null, null
            )
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void Constructor_WhenAmountIsInvalid_ShouldThrowArgumentException(decimal amount)
    {
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                1, 2, 1, amount,
                "PENDING", null, null, null
            )
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Constructor_WhenStatusIsEmpty_ShouldThrowArgumentException(string status)
    {
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                1, 2, 1, 100_000m,
                status, null, null, null
            )
        );
    }

    [Fact]
    public void Constructor_WhenTransactionExists_ShouldCreateTopUpRequest()
    {
        // Arrange
        var transaction = new Transactions(
            "REF001",
            (long?)null,
            2,
            "TOPUP",
            100_000m,
            "Top up wallet"
        );

        // Act
        var result = new TopUpRequests(
            transaction,
            2,
            1,
            100_000m,
            "PROVIDER-001"
        );

        // Assert
        Assert.Same(transaction, result.Transactions);
        Assert.Equal(2, result.WalletId);
        Assert.Equal(1, result.PaymentMethodId);
        Assert.Equal(100_000m, result.Amount);
        Assert.Equal("PENDING", result.Status);
        Assert.Equal("PROVIDER-001", result.ProviderReference);
        Assert.NotNull(result.ExpiresAtUtc);

        Assert.True(
            result.ExpiresAtUtc.Value >=
            result.CreatedAtUtc.AddHours(1)
        );
    }

    [Fact]
    public void Constructor_WhenTransactionIsNull_ShouldThrowArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            new TopUpRequests(
                null!,
                2,
                1,
                100_000m,
                null
            )
        );
    }

    [Fact]
    public void ConfirmationSuccess_WhenStatusIsPending_ShouldChangeStatusToPaid()
    {
        // Arrange
        var topUp = CreateTopUpRequest();

        // Act
        topUp.ConfirmationSuccess();

        // Assert
        Assert.Equal("PAID", topUp.Status);
    }

    [Fact]
    public void ConfirmationSuccess_WhenStatusIsNotPending_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var topUp = CreateTopUpRequest();
        topUp.Failed();

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(
            () => topUp.ConfirmationSuccess()
        );

        Assert.Equal(
            "Hanya Transaction Pending yang dapat di konfirmasi",
            exception.Message
        );
    }

    [Fact]
    public void Failed_WhenCalled_ShouldChangeStatusToFailed()
    {
        // Arrange
        var topUp = CreateTopUpRequest();

        // Act
        topUp.Failed();

        // Assert
        Assert.Equal("FAILED", topUp.Status);
    }

    [Fact]
    public void Expired_WhenCalled_ShouldChangeStatusToExpired()
    {
        // Arrange
        var topUp = CreateTopUpRequest();

        // Act
        topUp.Expired();

        // Assert
        Assert.Equal("EXPIRED", topUp.Status);
    }


    private static TopUpRequests CreateTopUpRequest()
    {
        return new TopUpRequests(
            1,
            2,
            1,
            100_000m,
            "PENDING",
            null,
            DateTime.UtcNow.AddHours(1),
            null
        );
    }
}
