using System.Text.Json;
using System.Text.Json.Serialization;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Auditing;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using MediatR;

namespace HaritaGhar.Application.Auditing;

// Put on a query that shows personal data, so that looking is recorded as well as changing.
public interface IAuditedQuery;

// Records every command a staff member runs. It works on all commands rather than on a list of them, so a
// new admin feature cannot be forgotten.
internal sealed class AuditBehavior<TRequest, TResponse>(IAuditLog auditLog, ICurrentUser currentUser, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var isAudited = request is IBaseCommand or IAuditedQuery
            && currentUser.IsAuthenticated
            && currentUser.Role is UserRole.Admin or UserRole.SuperAdmin;

        if (!isAudited)
        {
            return await next(cancellationToken);
        }

        // Added before the handler runs, so the handler's own save commits the change and its record together.
        var entry = AuditEntry.Create(
            currentUser.UserId,
            AuditDetails.ActionName(typeof(TRequest)),
            AuditDetails.FindSubject(request),
            AuditDetails.Serialize(request),
            currentUser.IpAddress,
            timeProvider.GetUtcNow().UtcDateTime);
        auditLog.Add(entry);

        var response = await next(cancellationToken);
        if (response.IsFailure)
        {
            auditLog.Discard(entry);
            return response;
        }

        // Queries do not save anything themselves. If this fails, the data is not shown either.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}

internal static class AuditDetails
{
    private static readonly string[] SecretSuffixes = ["Password", "Token", "Secret"];

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ActionName(Type request) => request.Name.Replace("Command", string.Empty).Replace("Query", string.Empty);

    // By convention the first id of a request is the record it is about, for example PartnerId in a
    // request that reviews one of that partner's documents.
    public static Guid? FindSubject(object request) =>
        request.GetType().GetProperties().Select(property => property.GetValue(request)).OfType<Guid>().Cast<Guid?>().FirstOrDefault();

    public static string Serialize(object request)
    {
        var details = JsonSerializer.SerializeToNode(request, request.GetType(), Options)!.AsObject();
        foreach (var name in details.Select(property => property.Key).ToArray())
        {
            if (SecretSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            {
                details[name] = "[hidden]";
            }
        }

        return details.ToJsonString(Options);
    }
}

// For staff actions that happen before anyone is signed in, which the behaviour above cannot attribute.
internal sealed class StaffActivity(IAuditLog auditLog, TimeProvider timeProvider)
{
    public void Record(User staff, string action, string ipAddress) =>
        auditLog.Add(AuditEntry.Create(staff.Id, action, staff.Id, details: null, ipAddress, timeProvider.GetUtcNow().UtcDateTime));
}
