using System.Text.Json;
using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Common;

namespace HaritaGhar.Application.Auditing;

public sealed record AuditEntryResponse(
    Guid Id, DateTime OccurredAtUtc, Guid ActorId, string? ActorEmail, string Action, Guid? SubjectId, JsonElement? Details, string? IpAddress);

public sealed record ListAuditLogQuery(
    Guid? ActorId, Guid? SubjectId, string? Action, DateTime? FromUtc, DateTime? ToUtc, int Page = 1, int PageSize = 50)
    : IQuery<PagedResponse<AuditEntryResponse>>;

internal sealed class ListAuditLogQueryValidator : AbstractValidator<ListAuditLogQuery>
{
    public ListAuditLogQueryValidator()
    {
        RuleFor(query => query.Page).InclusiveBetween(1, 10_000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 200);
        RuleFor(query => query.ToUtc).GreaterThan(query => query.FromUtc).When(query => query.FromUtc.HasValue && query.ToUtc.HasValue);
    }
}

public interface IAuditQueries
{
    Task<PagedResponse<AuditEntryResponse>> ListAsync(ListAuditLogQuery filter, CancellationToken cancellationToken = default);
}

internal sealed class ListAuditLogQueryHandler(IAuditQueries auditQueries) : IQueryHandler<ListAuditLogQuery, PagedResponse<AuditEntryResponse>>
{
    public async Task<Result<PagedResponse<AuditEntryResponse>>> Handle(ListAuditLogQuery query, CancellationToken cancellationToken) =>
        await auditQueries.ListAsync(query, cancellationToken);
}
