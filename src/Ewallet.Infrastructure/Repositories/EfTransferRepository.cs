using Ewallet.Application.Repositories;
using Ewallet.Infrastructure.Persistence;
using EWallet.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ewallet.Infrastructure.Repositories;

public sealed class EfTransferRepository : ITransferRepository
{
    private readonly AppDbContext _db;

    public EfTransferRepository(AppDbContext db)
    {
        _db = db;
    }
    public async Task<bool> TransferAsync(Transactions transactions, WalletMutations senderMutation, WalletMutations receiverMutation, CancellationToken cancellationToken)
    {

        _db.Transactions.Add(transactions);
        _db.WalletMutations.Add(senderMutation);
        _db.WalletMutations.Add(receiverMutation);
        return true;
    }
}