namespace HaritaGhar.Application.Abstractions.Messaging;

// Shared shape for every list endpoint so the admin panel and mobile app can reuse one pager component.
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
