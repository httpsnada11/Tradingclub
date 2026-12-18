namespace MyBackend.Modules.Events.Domain;

public class EventStoreException : Exception
{
    public EventStoreException(string message) : base(message) { }
}

public sealed class EventConflictException : EventStoreException
{
    public EventConflictException(string message) : base(message) { }
}

public sealed class EventNotFoundException : EventStoreException
{
    public EventNotFoundException(string message) : base(message) { }
}
