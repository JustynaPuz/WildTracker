using WildTracker.Domain.Repositories;

namespace WildTracker.Unit.Tests.Fakes;

/// <summary>Unit-of-work stand-in for service tests: runs the delegate directly, there is no database to commit to.</summary>
public sealed class PassThroughUnitOfWork : IUnitOfWork
{
    public int Executions { get; private set; }

    public Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default)
    {
        Executions++;
        return action(cancellationToken);
    }

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        Executions++;
        return action(cancellationToken);
    }
}
