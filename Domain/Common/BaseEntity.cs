namespace WildTracker.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; protected set; }

    protected BaseEntity()
    {
        // version 7 ids are time-ordered, so inserts append to the primary key index instead of scattering across it
        Id = Guid.CreateVersion7();
    }
}
