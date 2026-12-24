namespace Library.Contracts.Messaging;

public static class RabbitMqTopology
{
    public const string DefaultWorkQueue = "book-reservations";
    public const string DeadLetterExchange = "dlx.book-reservations";
    public const string DeadLetterQueueSuffix = ".dlq";
    public const string DomainEventsExchange = "library.events";
    public const string AuditQueueName = "library.events.audit";
    public const string RealtimeQueueName = "library.events.realtime";
    public const string ReservationWildcardRoutingKey = "reservation.*";
    public const string RetryCountHeader = "x-retry-count";
    public const string LastErrorHeader = "x-last-error";
    public const byte MaxPriority = 3;

    // SignalR Group names (Bài 3)
    public const string SignalRCatalogGroup = "catalog";
    public const string SignalRLibrariansGroup = "librarians";

    public static string GetSignalRUserGroup(Guid userId)
        => $"user:{userId:D}";

    public static string GetDeadLetterQueue(string workQueueName)
        => $"{workQueueName}{DeadLetterQueueSuffix}";

    public static Dictionary<string, object?> CreateWorkQueueArguments(string workQueueName)
        => new()
        {
            ["x-dead-letter-exchange"] = DeadLetterExchange,
            ["x-dead-letter-routing-key"] = GetDeadLetterQueue(workQueueName),
            ["x-max-priority"] = (int)MaxPriority
        };
}
