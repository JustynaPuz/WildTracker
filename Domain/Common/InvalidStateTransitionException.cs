namespace WildTracker.Domain.Common;

/// <summary>An operation is not allowed in the entity's current state (e.g. approving a report that was already rejected).</summary>
public class InvalidStateTransitionException : InvalidOperationException
{
    public InvalidStateTransitionException(string message) : base(message) { }
}
