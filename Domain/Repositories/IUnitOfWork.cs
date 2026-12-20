namespace WildTracker.Domain.Repositories;

/// <summary>
/// Runs several repository calls as one atomic unit: either all their changes are stored or none of them.
/// </summary>
public interface IUnitOfWork
{
    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}
