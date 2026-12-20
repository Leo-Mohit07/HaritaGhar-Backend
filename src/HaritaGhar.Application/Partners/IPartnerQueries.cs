using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

// Read side for admin lists. Projecting straight to the response shape in SQL avoids loading every
// partner with all of its documents just to show a table of names and statuses.
public interface IPartnerQueries
{
    Task<PagedResponse<PartnerSummaryResponse>> ListAsync(PartnerStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
}
