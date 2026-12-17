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

    public static string GetDeadLetterQueue(string workQueueName)
        => $"{workQueueName}{DeadLetterQueueSuffix}";
}
