using Ewallet.Application.DTOs;
using EWallet.Domain.Entities;
using Ewallet.Application.Repositories;
using Ewallet.Application.Common;

namespace Ewallet.Application.Services;

public sealed class TopUpRequestService : ITopUpRequestServices
{
    private readonly ITopUpRequest _repository;

    public TopUpRequestService(ITopUpRequest repository)
    {
        _repository = repository;
    }

    public async Task<Result<TopUpResponse>> ConfirmTopUpAsync(long id, CancellationToken cancellationToken)
    {
        if(id <= 0) throw new ArgumentException("Id Tidak valid");

        var confirm = await _repository.ConfirmAsync(id, cancellationToken);

        if (!confirm)
        {
            throw new ArgumentException("Gagal dikonfirmasi");
        }

        var topUp = await _repository.GetByIdTopUp(id, cancellationToken);
        if(topUp is null)
        {
            return Result<TopUpResponse>.Failure(ResultErrorType.NotFound, "TopUp tidak dapat dikonfirmasi");
        }

        return Result<TopUpResponse>.Success(new TopUpResponse(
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
        ));
    }

    public async Task<Result<TopUpResponse>> GetByWalletIdTopUpAsync(long walletId, CancellationToken cancellationToken)
    {
        if(walletId <= 0)
        {
            throw new ArgumentException("Id tidak valid");
        }

        var topUp = await _repository.GetByWalledIdTopUp(walletId,cancellationToken);
        if(topUp is null)
        {
            // return null;
            return Result<TopUpResponse>.Failure(ResultErrorType.NotFound, "Data topUp tidak ditemukan");
        }

        return Result<TopUpResponse>.Success(new TopUpResponse(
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
        ));
    }
}