using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Partners;
using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class PartnerQueries(ApplicationDbContext dbContext, IKycRequirementRepository kycRequirementRepository) : IPartnerQueries
{
    public async Task<PagedResponse<PartnerSummaryResponse>> ListAsync(PartnerStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<Partner>().AsNoTracking();

        if (status is not null)
        {
            query = query.Where(partner => partner.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // KYC completeness is computed in memory from a light projection because the rule ("latest
        // submission per required type is approved") lives in the domain and should not be duplicated in SQL.
        var rows = await query
            .OrderByDescending(partner => partner.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(partner => partner.Documents)
            .ToListAsync(cancellationToken);

        var policy = await kycRequirementRepository.GetPolicyAsync(cancellationToken);
        List<PartnerSummaryResponse> items = [.. rows.Select(partner => new PartnerSummaryResponse(
            partner.Id,
            partner.FullName,
            partner.BusinessName,
            partner.PhoneNumber.Masked(),
            partner.Status.ToString(),
            partner.ReviewReason,
            partner.IsKycComplete(policy),
            partner.CreatedAtUtc))];

        return new PagedResponse<PartnerSummaryResponse>(items, page, pageSize, totalCount);
    }
}
