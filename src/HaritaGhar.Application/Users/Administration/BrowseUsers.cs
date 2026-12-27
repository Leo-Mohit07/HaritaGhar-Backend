using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.Administration;

// The list masks phone numbers, because nobody needs hundreds of them at once. Opening one account shows
// the full number and is recorded in the audit log.
public sealed record UserSummaryResponse(Guid Id, string? Name, string? PhoneNumber, IReadOnlyList<string> Roles, string Status, DateTime CreatedAtUtc, DateTime? LastSignInAtUtc);

public sealed record UserDetailResponse(
    Guid Id,
    string? Name,
    string? PhoneNumber,
    IReadOnlyList<string> Roles,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? LastSignInAtUtc,
    Guid? CustomerId,
    Guid? PartnerId,
    int ActiveSessions);

public sealed record ListUsersQuery(UserRole? Role, UserStatus? Status, string? PhoneNumber, int Page = 1, int PageSize = 20)
    : IQuery<PagedResponse<UserSummaryResponse>>;

public sealed record GetUserQuery(Guid UserId) : IQuery<UserDetailResponse>, IAuditedQuery;

internal sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator()
    {
        // Staff have their own list, which takes a different permission.
        RuleFor(query => query.Role).Must(role => role is null or UserRole.Customer or UserRole.Partner)
            .WithMessage("Role must be Customer or Partner.");
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.PhoneNumber).Must(phone => PhoneNumber.Create(phone!).IsSuccess)
            .When(query => query.PhoneNumber is not null).WithMessage("Search with a complete phone number.");
        RuleFor(query => query.Page).InclusiveBetween(1, 10_000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public interface IUserQueries
{
    Task<PagedResponse<UserSummaryResponse>> ListAsync(ListUsersQuery filter, CancellationToken cancellationToken = default);

    Task<UserDetailResponse?> GetAsync(Guid userId, CancellationToken cancellationToken = default);
}

internal sealed class BrowseUsersHandlers(IUserQueries userQueries)
    : IQueryHandler<ListUsersQuery, PagedResponse<UserSummaryResponse>>,
      IQueryHandler<GetUserQuery, UserDetailResponse>
{
    public async Task<Result<PagedResponse<UserSummaryResponse>>> Handle(ListUsersQuery query, CancellationToken cancellationToken) =>
        await userQueries.ListAsync(query, cancellationToken);

    public async Task<Result<UserDetailResponse>> Handle(GetUserQuery query, CancellationToken cancellationToken) =>
        await userQueries.GetAsync(query.UserId, cancellationToken) is { } user ? user : UserErrors.NotFound;
}
