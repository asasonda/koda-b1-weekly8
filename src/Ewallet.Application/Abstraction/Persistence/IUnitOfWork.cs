namespace Ewallet.Application.Abstraction.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangeAsync(CancellationToken cancellationToken);
    Task<IUnitOfWorkTransaction> BeginTrasactionAsync(CancellationToken cancellationToken);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
    Task Rollback(CancellationToken cancellationToken);
}