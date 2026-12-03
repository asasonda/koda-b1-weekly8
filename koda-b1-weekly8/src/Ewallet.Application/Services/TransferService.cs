using Ewallet.Application.DTOs;
using EWallet.Domain.Entities;
using Ewallet.Application.Repositories;
using Ewallet.Application.Common;
using Microsoft.Extensions.Logging;
using Ewallet.Application.Abstraction.Persistence;

namespace Ewallet.Application.Services;

public sealed class TransferService : ITransferService
{
    private readonly ITransferRepository _repository;
    private readonly IWalletRepository _repoWallet;
    private readonly ITransactionRepository _repoTransaction;
    private readonly ILogger<TransferService> _logger;
    private readonly IUnitOfWork _unitOfWork;

    public TransferService(ITransferRepository repository, IWalletRepository repoWallet, ITransactionRepository repoTransaction, ILogger<TransferService> logger, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _repoWallet = repoWallet;
        _repoTransaction = repoTransaction;
        _logger = logger;
        _unitOfWork = unitOfWork;
    }
    public async Task<Result<TransactionsTransferResponse>> TransferAsync(TransferRequest request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Transfer wallet {SenderWalletId} {ReceiverWalletId}", request.SenderWalletId, request.ReceiverWalletId);
        if (request.SenderWalletId == request.ReceiverWalletId)
        {
            _logger.LogInformation("Failed tranfer ke diri sendiri: {SenderWalletId} {ReceiverWalletId}", request.SenderWalletId, request.ReceiverWalletId);
            // throw new InvalidOperationException("Tidak dapat transfer ke wallet sendiri");
            return Result<TransactionsTransferResponse>.Failure(ResultErrorType.Conflict, "Tidak dapat transfer ke wallet sendiri");
        }

        if (request.Amount <= 0)
        {
            _logger.LogInformation("Nominal transfer tidak valid: {Amount}", request.Amount);
            throw new ArgumentException("Nominal transfer harus lebih dari 0");
        }
        
        await using var tx = await _unitOfWork.BeginTrasactionAsync(cancellationToken);
        try
        {
            var sender = await _repoWallet.GetByIdWallet(request.SenderWalletId, cancellationToken);
            var receiver = await _repoWallet.GetByIdWallet(request.ReceiverWalletId, cancellationToken);

            if (sender is null || receiver is null)
            {
                // return null;
                await tx.Rollback(cancellationToken);
                return Result<TransactionsTransferResponse>.Failure(ResultErrorType.NotFound, "wallet pengguna atau penerima tidak ditemukan");
            }

            if (sender.Balance < request.Amount)
            {
                // throw new InvalidOperationException("Saldo tidak mencukupi");
                await tx.Rollback(cancellationToken);
                return Result<TransactionsTransferResponse>.Failure(ResultErrorType.NotFound, "saldo tidak mencukupi");
            }

            var cekReference = await _repoTransaction.GetReferenceNo(cancellationToken);

            int number = 1;
            if (cekReference is not null)
            {
                number = int.Parse(cekReference[3..]) + 1;
            }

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

            var createTransfer = await _repository.TransferAsync(transaction, senderMutation, receiverMutation, cancellationToken);
            
            await _unitOfWork.SaveChangeAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            _logger.LogInformation("Transfer berhasil dengan reference {ReferenceNo}", referenceNo);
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
        catch(TransactionConflictException ex)
        {
            return Result<TransactionsTransferResponse>.Failure(ResultErrorType.Conflict, ex.Message);
        }
        catch
        {
            await tx.Rollback(cancellationToken);
            throw;
        }
    }
}