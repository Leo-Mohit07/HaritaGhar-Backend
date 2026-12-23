namespace HaritaGhar.Domain.Partners;

// What a partner offers on the marketplace. A flags enum because real businesses overlap: a nursery
// often sells plants and also sends gardeners for maintenance contracts.
[Flags]
public enum PartnerCapabilities
{
    None = 0,
    PlantSeller = 1,
    Gardener = 2,
    EquipmentOwner = 4,
    FarmWorker = 8,
    LandOwner = 16
}

// PendingVerification partners can fill in their profile and upload KYC, but nothing they list is
// shown to customers until an admin activates them.
public enum PartnerStatus
{
    PendingVerification = 1,
    Active = 2,
    Suspended = 3
}

public enum DocumentType
{
    Aadhaar = 1,
    Pan = 2,
    BankAccount = 3,
    Selfie = 4,
    AddressProof = 5,
    GstCertificate = 6,
    NurseryLicense = 7
}

public enum DocumentStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}
