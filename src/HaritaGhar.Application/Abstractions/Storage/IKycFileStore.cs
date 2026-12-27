namespace HaritaGhar.Application.Abstractions.Storage;

// Where KYC files live. Nothing here ever has a public address; staff read files through the API, which
// checks their permission and writes the audit log. Kept behind an interface so the files can move to
// object storage when hosting is chosen.
public interface IKycFileStore
{
    // Saved by the unit of work together with the document it belongs to.
    void Add(Guid documentId, byte[] content);

    Task<byte[]?> ReadAsync(Guid documentId, CancellationToken cancellationToken = default);
}
