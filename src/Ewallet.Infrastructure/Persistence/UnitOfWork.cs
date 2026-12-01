using Ewallet.Application.Abstraction.Persistence;
using Ewallet.Application.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Ewallet.Infrastructure.Persistence;

public class UnitOfWork(AppDbContext db, ILogger<UnitOfWork> logger) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginTrasactionAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new UnitOfWorkTransaction(transaction);
    }

    public async Task<int> SaveChangeAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            logger.LogWarning(e, "Concurrency Conflict");
            throw new DataConcurrencyException("Data telah berubah oleh pengguna lain", e);
        }
        catch(DbUpdateException e) when (e.InnerException is SqlException {Number: 2601 or 2627 })
        {
            throw new UniqueConstraintViolationException("Data dengan nilai unik sudah tersedia", e);
        }
    }

    private sealed class UnitOfWorkTransaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public Task Rollback(CancellationToken cancellationToken) => transaction.RollbackAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}