using HaritaGhar.Application.Abstractions.Security;
using HaritaGhar.Application.Abstractions.Storage;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence;

// The encrypted bytes, in a table of their own so listing partners never drags files along.
internal sealed class StoredKycFile
{
    public Guid DocumentId { get; init; }

    public byte[] ProtectedContent { get; init; } = [];
}

// PostgreSQL rather than a folder on the server: the file and its record are saved together, every API
// instance sees it, and one database backup covers both.
internal sealed class KycFileStore(ApplicationDbContext dbContext, IDataProtector dataProtector) : IKycFileStore
{
    public void Add(Guid documentId, byte[] content) => dbContext.Set<StoredKycFile>().Add(new StoredKycFile
    {
        DocumentId = documentId,
        ProtectedContent = dataProtector.Protect(content, Purpose(documentId))
    });

    public async Task<byte[]?> ReadAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var file = await dbContext.Set<StoredKycFile>().AsNoTracking()
            .FirstOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);
        return file is null ? null : dataProtector.Unprotect(file.ProtectedContent, Purpose(documentId));
    }

    private static string Purpose(Guid documentId) => $"kyc:{documentId}";
}
