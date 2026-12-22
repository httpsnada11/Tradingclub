namespace MyBackend.Modules.Events.Domain;

public class EventStoreException : Exception
{
    public EventStoreException(string message) : base(message) { }

    public EventStoreException(string message, Exception? innerException)
        : base(message, innerException) { }
}

public sealed class EventConflictException : EventStoreException
{
    public EventConflictException(string message) : base(message) { }
}

public sealed class EventNotFoundException : EventStoreException
{
    public EventNotFoundException(string message) : base(message) { }
}

public sealed class EventZoomConflictException : EventStoreException
{
    public EventZoomConflictException(string message) : base(message) { }
}

public sealed class EventZoomPersistenceException : EventStoreException
{
    public EventZoomPersistenceException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class EventZoomRemoteException : EventStoreException
{
    public EventZoomRemoteException(
        string message,
        System.Net.HttpStatusCode? zoomStatusCode = null,
        string? zoomErrorCode = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ZoomStatusCode = zoomStatusCode;
        ZoomErrorCode = zoomErrorCode;
    }

    public System.Net.HttpStatusCode? ZoomStatusCode { get; }

    public string? ZoomErrorCode { get; }
}
