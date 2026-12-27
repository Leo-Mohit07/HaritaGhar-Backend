using HaritaGhar.Domain.Partners;
using HaritaGhar.Infrastructure.Persistence.Outbox;

namespace HaritaGhar.Infrastructure.Tests;

public class OutboxEventSerializerTests
{
    private static readonly PartnerDocumentReviewedDomainEvent Event =
        new(Guid.NewGuid(), Guid.NewGuid(), DocumentStatus.Rejected, "Photo is blurred");

    [Fact]
    public void An_event_survives_the_round_trip_with_its_identity_and_timestamp()
    {
        var restored = OutboxEventSerializer.ToDomainEvent(OutboxEventSerializer.ToOutboxMessage(Event));

        restored.ShouldBe(Event);
    }

    [Fact]
    public void A_row_written_by_another_assembly_version_is_still_readable()
    {
        var stored = OutboxEventSerializer.ToOutboxMessage(Event);
        var fromNewerVersion = new OutboxMessage
        {
            Id = stored.Id,
            Type = stored.Type.Replace("Version=1.0.0.0", "Version=9.0.0.0"),
            Content = stored.Content
        };
        fromNewerVersion.Type.ShouldNotBe(stored.Type);

        OutboxEventSerializer.ToDomainEvent(fromNewerVersion).ShouldBe(Event);
    }

    [Theory]
    [InlineData("HaritaGhar.Domain.Removed.GoneDomainEvent, HaritaGhar.Domain")]
    [InlineData("HaritaGhar.Domain.Partners.Partner, HaritaGhar.Domain")]
    [InlineData("System.Uri, System.Private.Uri")]
    public void Anything_that_is_not_a_domain_event_is_refused(string type)
    {
        var message = new OutboxMessage { Id = Guid.NewGuid(), Type = type, Content = "{}" };

        Should.Throw<InvalidOperationException>(() => OutboxEventSerializer.ToDomainEvent(message));
    }

    [Fact]
    public void Retry_delay_grows_and_then_stays_at_the_ceiling()
    {
        var ceiling = TimeSpan.FromSeconds(60);

        RetryDelay.ForAttempt(1, ceiling).ShouldBe(TimeSpan.FromSeconds(2));
        RetryDelay.ForAttempt(3, ceiling).ShouldBe(TimeSpan.FromSeconds(8));
        RetryDelay.ForAttempt(int.MaxValue, ceiling).ShouldBe(ceiling);
    }
}
