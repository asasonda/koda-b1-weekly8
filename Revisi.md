# Revisi

## Result Pattern

Result Pattern adalah pola untuk menangani hasil operasi yang bisa berhasil atau gagal tanpa harus selalu menggunakan Exception.

Pada project EWallet, Result Pattern digunakan pada Application Layer untuk memisahkan hasil operasi bisnis dari penanganan HTTP Response pada API Layer.

### Result Structure

`Ewallet.Application/Common/Result.cs`

```csharp
namespace Ewallet.Application.Common;

public enum ResultErrorType
{
    NotFound,
    Conflict
}

public sealed record ResultError(
    ResultErrorType Type,
    string Message
);

public sealed class Result<T>
{
    public T? Value { get; }
    public ResultError? Error { get; }
    public bool IsSuccess => Error is null;

    private Result(T? value, ResultError? error)
    {
        Value = value;
        Error = error;
    }

    public static Result<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Result<T>(value, null);
    }

    public static Result<T> Failure(
        ResultErrorType type,
        string message)
    {
        return new Result<T>(
            default,
            new ResultError(type, message)
        );
    }
}
```

### Error Types

| Error Type | HTTP Status | Description |
|---|---|---|
| `NotFound` | 404 Not Found | Data atau resource tidak ditemukan. |
| `Conflict` | 409 Conflict | Operasi gagal karena kondisi bisnis yang bertentangan. |

### Implementation in Services

### 1. TopUpRequestService

**ConfirmTopUpAsync**

```csharp
public async Task<Result<TopUpResponse>> ConfirmTopUpAsync(
    long id,
    CancellationToken cancellationToken)
{
    if (id <= 0)
        throw new ArgumentException("Id Tidak valid");

    var topUp = await _repository.GetByIdTopUp(
        id, cancellationToken);

    if (topUp is null)
    {
        return Result<TopUpResponse>.Failure(
            ResultErrorType.NotFound,
            "TopUp tidak ditemukan"
        );
    }

    var confirm = await _repository.ConfirmAsync(
        id, cancellationToken);

    if (!confirm)
    {
        return Result<TopUpResponse>.Failure(
            ResultErrorType.Conflict,
            "Gagal dikonfirmasi"
        );
    }

    topUp = await _repository.GetByIdTopUp(
        id, cancellationToken);

    if (topUp is null)
    {
        return Result<TopUpResponse>.Failure(
            ResultErrorType.NotFound,
            "TopUp tidak ditemukan"
        );
    }

    return Result<TopUpResponse>.Success(
        new TopUpResponse(
            topUp.Id,
            topUp.TransactionId,
            topUp.WalletId,
            new PaymentMethodResponse(
                topUp.PaymentMethods.Id,
                topUp.PaymentMethods.Code,
                topUp.PaymentMethods.Name
            ),
            topUp.Amount,
            topUp.Status,
            topUp.CreatedAtUtc,
            topUp.ExpiresAtUtc
        )
    );
}
```

**GetByWalletIdTopUpAsync**

```csharp
public async Task<Result<TopUpResponse>> GetByWalletIdTopUpAsync(
    long walletId,
    CancellationToken cancellationToken)
{
    if (walletId <= 0)
        throw new ArgumentException("Id tidak valid");

    var topUp = await _repository.GetByWalledIdTopUp(
        walletId, cancellationToken);

    if (topUp is null)
    {
        return Result<TopUpResponse>.Failure(
            ResultErrorType.NotFound,
            "Data topUp tidak ditemukan"
        );
    }

    return Result<TopUpResponse>.Success(
        new TopUpResponse(
            topUp.Id,
            topUp.TransactionId,
            topUp.WalletId,
            new PaymentMethodResponse(
                topUp.PaymentMethods.Id,
                topUp.PaymentMethods.Code,
                topUp.PaymentMethods.Name
            ),
            topUp.Amount,
            topUp.Status,
            topUp.CreatedAtUtc,
            topUp.ExpiresAtUtc
        )
    );
}
```

### 2. TransferService

**TransferAsync**

```csharp
public async Task<Result<TransactionsTransferResponse>> TransferAsync(
    TransferRequest request,
    CancellationToken cancellationToken)
{
    _logger.LogDebug(
        "Transfer wallet {SenderWalletId} {ReceiverWalletId}",
        request.SenderWalletId,
        request.ReceiverWalletId
    );

    if (request.SenderWalletId == request.ReceiverWalletId)
    {
        _logger.LogInformation(
            "Failed transfer ke diri sendiri: {SenderWalletId} {ReceiverWalletId}",
            request.SenderWalletId,
            request.ReceiverWalletId
        );

        return Result<TransactionsTransferResponse>.Failure(
            ResultErrorType.Conflict,
            "Tidak dapat transfer ke wallet sendiri"
        );
    }

    if (request.Amount <= 0)
        throw new ArgumentException(
            "Nominal transfer harus lebih dari 0"
        );

    await using var tx =
        await _unitOfWork.BeginTrasactionAsync(cancellationToken);

    try
    {
        var sender = await _repoWallet.GetByIdWallet(
            request.SenderWalletId, cancellationToken);

        var receiver = await _repoWallet.GetByIdWallet(
            request.ReceiverWalletId, cancellationToken);

        if (sender is null || receiver is null)
        {
            await tx.Rollback(cancellationToken);

            return Result<TransactionsTransferResponse>.Failure(
                ResultErrorType.NotFound,
                "Wallet pengguna atau penerima tidak ditemukan"
            );
        }

        if (sender.Balance < request.Amount)
        {
            await tx.Rollback(cancellationToken);

            return Result<TransactionsTransferResponse>.Failure(
                ResultErrorType.Conflict,
                "Saldo tidak mencukupi"
            );
        }

        var cekReference =
            await _repoTransaction.GetReferenceNo(cancellationToken);

        int number = 1;

        if (cekReference is not null)
            number = int.Parse(cekReference[3..]) + 1;

        var referenceNo = $"RF{number:D3}";

        var transaction = new Transactions(
            referenceNo,
            request.SenderWalletId,
            request.ReceiverWalletId,
            "TRANSFER",
            request.Amount,
            request.Description
        );

        var senderBalanceBefore = sender.Balance;
        var receiverBalanceBefore = receiver.Balance;

        sender.ReduceBalance(request.Amount);
        receiver.AddBalance(request.Amount);

        var senderBalanceAfter = sender.Balance;
        var receiverBalanceAfter = receiver.Balance;

        var senderMutation = new WalletMutations(
            transaction,
            sender.Id,
            "OUT",
            request.Amount,
            senderBalanceBefore,
            senderBalanceAfter
        );

        var receiverMutation = new WalletMutations(
            transaction,
            receiver.Id,
            "IN",
            request.Amount,
            receiverBalanceBefore,
            receiverBalanceAfter
        );

        transaction.ConfirmationSuccess();

        await _repository.TransferAsync(
            transaction,
            senderMutation,
            receiverMutation,
            cancellationToken
        );

        await _unitOfWork.SaveChangeAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Transfer berhasil dengan reference {ReferenceNo}",
            referenceNo
        );

        return Result<TransactionsTransferResponse>.Success(
            new TransactionsTransferResponse(
                transaction.Id,
                referenceNo,
                transaction.SenderWalletId,
                transaction.ReceiverWalletId,
                transaction.Type,
                transaction.Amount,
                transaction.Status,
                transaction.CreatedAtUtc,
                transaction.CompletedAtUtc
            )
        );
    }
    catch (TransactionConflictException ex)
    {
        await tx.Rollback(cancellationToken);

        return Result<TransactionsTransferResponse>.Failure(
            ResultErrorType.Conflict,
            ex.Message
        );
    }
    catch
    {
        await tx.Rollback(cancellationToken);
        throw;
    }
}
```

### 3. UserServices

**GetByUserIdAsync**

```csharp
public async Task<Result<UserResponse>> GetByUserIdAsync(
    long id,
    CancellationToken cancellationToken)
{
    if (id <= 0)
        throw new ArgumentException("User ID tidak valid");

    var user = await _repository.GetByIdAsync(
        id, cancellationToken);

    if (user is null)
    {
        return Result<UserResponse>.Failure(
            ResultErrorType.NotFound,
            "User tidak ditemukan"
        );
    }

    return Result<UserResponse>.Success(user);
}
```

**GetDashboardAsync**

```csharp
public async Task<Result<UserResponseDashboard>> GetDashboardAsync(
    long appUserId,
    CancellationToken cancellationToken = default)
{
    var dashboard = await _repository.GetDashboardAsync(
        appUserId, cancellationToken);

    if (dashboard is null)
    {
        return Result<UserResponseDashboard>.Failure(
            ResultErrorType.NotFound,
            "Data dashboard tidak ditemukan"
        );
    }

    return Result<UserResponseDashboard>.Success(dashboard);
}
```

### 4. WalletServices

**GetByIdWalletAsync**

```csharp
public async Task<Result<WalletResponse>> GetByIdWalletAsync(
    long id,
    CancellationToken cancellationToken)
{
    var wallets = await _repository.GetByIdWallet(
        id, cancellationToken);

    if (wallets is null)
    {
        return Result<WalletResponse>.Failure(
            ResultErrorType.NotFound,
            "Wallet tidak ditemukan"
        );
    }

    return Result<WalletResponse>.Success(
        new WalletResponse(
            wallets.Id,
            wallets.WalletNumber,
            wallets.Balance,
            wallets.Status
        )
    );
}
```

**TopUpAsync**

```csharp
public async Task<Result<TransactionsTopUp>> TopUpAsync(
    long walletId,
    TopUpRequest request,
    long userId,
    Guid idempotencyKey,
    CancellationToken cancellationToken)
{
    if (request.Amount <= 0)
        throw new ArgumentException("Nominal harus lebih dari 0");

    var paymentMethod = await _paymentMethod.GetByIdAsync(
        request.PaymentMethodId,
        cancellationToken
    );

    if (paymentMethod is null)
    {
        return Result<TransactionsTopUp>.Failure(
            ResultErrorType.NotFound,
            "Payment method tidak ditemukan"
        );
    }

    if (!paymentMethod.IsActive)
    {
        return Result<TransactionsTopUp>.Failure(
            ResultErrorType.Conflict,
            "Payment method tidak aktif"
        );
    }

    var cekReference = await _transactionRepository.GetReferenceNo(
        cancellationToken
    );

    int number = 1;

    if (cekReference is not null)
        number = int.Parse(cekReference[3..]) + 1;

    var referenceNo = $"RF{number:D3}";

    var transaction = new Transactions(
        referenceNo,
        walletId,
        "TOPUP",
        request.Amount,
        "TopUp Saldo"
    );

    var topUp = new TopUpRequests(
        transaction,
        walletId,
        request.PaymentMethodId,
        request.Amount,
        null
    );

    var result = await _repository.CreateTopUp(
        transaction,
        topUp,
        userId,
        idempotencyKey,
        cancellationToken
    );

    return Result<TransactionsTopUp>.Success(result);
}
```

### Result Handling di Controllers

#### 1. TransferController

```csharp
var result = await _service.TransferAsync(
    request,
    cancellationToken
);

if (!result.IsSuccess)
{
    return result.Error!.Type switch
    {
        ResultErrorType.NotFound => Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Data tidak ditemukan",
            detail: result.Error.Message
        ),

        ResultErrorType.Conflict => Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Transfer gagal",
            detail: result.Error.Message
        ),

        _ => Problem(
            statusCode: StatusCodes.Status500InternalServerError
        )
    };
}

return Ok(new
{
    message = "Transfer berhasil",
    data = result.Value
});
```

#### 2. UserController

```csharp
var result = await _service.GetByUserIdAsync(
    id,
    cancellationToken
);

if (!result.IsSuccess)
{
    return Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "User tidak ditemukan",
        detail: result.Error!.Message
    );
}

return Ok(result.Value);
```

### Benefits

- Mengurangi penggunaan Exception untuk kondisi bisnis yang sudah diperkirakan.
- Memisahkan Business Logic dari HTTP Response.
- Membuat hasil operasi service lebih konsisten.
- Mempermudah proses Unit Testing.
- Memudahkan maintenance dan pengembangan aplikasi.

---

## Unit Testing

Unit Testing digunakan untuk menguji setiap bagian aplikasi secara terpisah guna memastikan business logic berjalan sesuai dengan yang diharapkan.

Pengujian dilakukan menggunakan xUnit dan Moq.

### Test Results Unit Test Transfer Services

![Unit Test Transfer Services](Screenshot/transferServices.png)

### Test Results Unit Test User Services

![Unit Test User Services](Screenshot/UserServiceTest.png)

### Test Results Unit Test TopUp Request

![Unit Test TopUp Request](Screenshot/TopUpRequest.png)

### Test Results Unit Test Fixture & Endpoint

![Unit Test Fixture & Endpoint](Screenshot/integrationtest.png)
