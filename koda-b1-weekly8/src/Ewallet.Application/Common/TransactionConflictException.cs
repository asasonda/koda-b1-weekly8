namespace Ewallet.Application.Common;

public sealed class TransactionConflictException : Exception
{
    public TransactionConflictException(string message) : base(message) {}
}