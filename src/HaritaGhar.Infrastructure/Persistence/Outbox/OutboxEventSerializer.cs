using System.Text.Json;
using HaritaGhar.Domain.Common;

namespace HaritaGhar.Infrastructure.Persistence.Outbox;

// Writing and reading outbox rows share this class so the two sides can never drift onto different
// JSON settings, which would only show up as half-empty events after they were already published.
internal static class OutboxEventSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static OutboxMessage ToOutboxMessage(IDomainEvent domainEvent) => new()
    {
        Id = domainEvent.EventId,
        Type = domainEvent.GetType().AssemblyQualifiedName!,
        // Serialize with the runtime type, otherwise only the IDomainEvent members would be written.
        Content = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), SerializerOptions),
        OccurredOnUtc = domainEvent.OccurredOnUtc
    };

    public static IDomainEvent ToDomainEvent(OutboxMessage message)
    {
        // The stored name includes the assembly version. We match on the class name alone so rows written
        // just before a deployment that bumps the version can still be read afterwards. Looking only in the
        // Domain assembly also means a tampered row cannot make us instantiate an arbitrary type.
        var typeName = message.Type.Split(',', 2)[0];
        var eventType = typeof(IDomainEvent).Assembly.GetType(typeName);

        if (eventType is null || !eventType.IsAssignableTo(typeof(IDomainEvent)))
        {
            throw new InvalidOperationException($"'{typeName}' is not a known domain event.");
        }

        return (IDomainEvent?)JsonSerializer.Deserialize(message.Content, eventType, SerializerOptions)
            ?? throw new InvalidOperationException($"The stored content of '{typeName}' is empty.");
    }
}
