using Ewallet.Application.Common;
using Ewallet.Application.DTOs;

namespace Ewallet.Application.Services;

public interface IWalletServices
{
    Task<Result<WalletResponse>> GetByIdWalletAsync(long id, CancellationToken cancellationToken);
    Task<Result<TransactionsTopUp>> TopUpAsync(long id, TopUpRequest request, long userId, Guid idempotencyKey, CancellationToken cancellationToken);
    
    // Task<PaymentMethodResponse?> GetByIdTopUp(long id, CancellationToken cancellationToken);

    // Task<TransactionResponse?> TransferAsync(TransferRequest request, CancellationToken cancellationToken);
}