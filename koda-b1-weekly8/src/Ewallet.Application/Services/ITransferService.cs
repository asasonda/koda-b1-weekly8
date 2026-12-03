using Ewallet.Application.Common;
using Ewallet.Application.DTOs;

namespace Ewallet.Application.Services;

public interface ITransferService
{
    Task<Result<TransactionsTransferResponse>> TransferAsync(TransferRequest request, CancellationToken cancellationToken);
}