using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Transactions;
using Ewallet.Application.Common;
using Ewallet.Application.DTOs;
using Ewallet.Application.Repositories;
using Ewallet.Infrastructure.Persistence;
using Ewallet.Infrastructure.Persistence.Entities;
using EWallet.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ewallet.Infrastructure.Repositories;

public sealed class EfWalletRepository : IWalletRepository
{
    private readonly AppDbContext _db;
    private readonly ILogger<EfWalletRepository> _logger;

    public EfWalletRepository(AppDbContext db, ILogger<EfWalletRepository> logger)
    {
        _db = db;
        _logger = logger;
    }
    public async Task<bool> AddBalanceAsync(long id, decimal amount, CancellationToken cancellationToken)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

        if(wallet is null) return false;
        wallet.AddBalance(amount);
        return true;
    }

    
    public async Task<TransactionsTopUp> CreateTopUp(
        Transactions transactions,
        TopUpRequests topUpRequests,
        long userId,
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        var requestHash = ComputeRequestHash(topUpRequests);

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var existing = await FindRequestAsync(
                userId,
                idempotencyKey,
                cancellationToken
            );

            if (existing is not null)
            {
                return ReplayResponse(existing, requestHash);
            }

            var paymentMethod = await _db.PaymentMethods
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    pm => pm.Id == topUpRequests.PaymentMethodId,
                    cancellationToken
                );

            if (paymentMethod is null)
            {
                throw new InvalidOperationException(
                    "Payment method tidak ditemukan."
                );
            }

            var idempotencyRequest = new TransactionIdempotensiRequest(
                userId,
                idempotencyKey,
                requestHash
            );

            _db.TransactionIdempotensiRequest.Add(idempotencyRequest);

            _db.Transactions.Add(transactions);
            _db.TopUpRequests.Add(topUpRequests);

            await _db.SaveChangesAsync(cancellationToken);

            var response = new TransactionsTopUp(
                transactions.Id,
                transactions.ReferenceNo,
                transactions.ReceiverWalletId,
                transactions.Type,
                transactions.Amount,
                transactions.Status,
                new TopUpSummaryResponse(
                    topUpRequests.Id,
                    new PaymentMethodResponse(
                        paymentMethod.Id,
                        paymentMethod.Code,
                        paymentMethod.Name
                    ),
                    topUpRequests.ExpiresAtUtc.HasValue
                        ? new DateTimeOffset(
                            DateTime.SpecifyKind(
                                topUpRequests.ExpiresAtUtc.Value,
                                DateTimeKind.Utc
                            )
                        )
                        : null
                )
            );

            var responseJson = JsonSerializer.Serialize(response);

            idempotencyRequest.Complete(responseJson);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is Microsoft.Data.SqlClient.SqlException
            {
                Number: 2601 or 2627
            })
        {
            await transaction.RollbackAsync(cancellationToken);

            _db.ChangeTracker.Clear();
            var existing = await FindRequestAsync(
                userId,
                idempotencyKey,
                cancellationToken
            );

            if (existing is not null)
            {
                return ReplayResponse(existing, requestHash);
            }
            throw;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);

            _db.ChangeTracker.Clear();

            _logger.LogError(
                ex,
                "Gagal membuat topup. Key: {Key}",
                idempotencyKey
            );

            throw;
        }
    }

    
    public async Task<Wallets?> GetByIdWallet(long walletId, CancellationToken cancellationToken)
    {
        return await _db.Wallets.FirstOrDefaultAsync(w => w.Id == walletId, cancellationToken);
    }

    public async Task<TopUpRequests?> GetByWalletIdTopUp(long id, CancellationToken cancellationToken)
    {
        return await _db.TopUpRequests.AsNoTracking().Include(tp => tp.PaymentMethods).FirstOrDefaultAsync(tp => tp.WalletId == id, cancellationToken);
    }

    public async Task<bool> ReduceBalanceAsync(long id, decimal amount, CancellationToken cancellationToken)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

        if(wallet is null)
        {
            return false;
        }
        wallet.ReduceBalance(amount);
        return true;
    }

   private static string ComputeRequestHash(TopUpRequests topUpRequest)
    {
        var normalizedRequest = new
        {
            topUpRequest.WalletId,
            topUpRequest.PaymentMethodId,
            topUpRequest.Amount
        };

        var json = JsonSerializer.Serialize(normalizedRequest);
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }

    private Task<TransactionIdempotensiRequest?> FindRequestAsync(
        long userId,
        Guid key,
        CancellationToken cancellationToken)
    {
        return _db.TransactionIdempotensiRequest
            .SingleOrDefaultAsync(
                x => x.UserId == userId && x.Key == key,
                cancellationToken
            );
    }

    private TransactionsTopUp ReplayResponse(
        TransactionIdempotensiRequest savedRequest,
        string requestHash)
    {
        if (savedRequest.RequestHash != requestHash)
        {
            throw new TransactionConflictException(
                "Idempotency Key sudah digunakan untuk payload yang berbeda."
            );
        }

        if (savedRequest.Status != "Completed" ||
            savedRequest.ResponseJson is null)
        {
            throw new TransactionConflictException(
                "Request belum selesai diproses."
            );
        }

        var response = JsonSerializer.Deserialize<TransactionsTopUp>(
            savedRequest.ResponseJson
        ) ?? throw new InvalidOperationException(
            "Response top up tidak valid."
        );

        _logger.LogInformation(
            "Idempotency response ditemukan. Transaction ID: {Id}",
            response.Id
        );

        return response;
    }

}