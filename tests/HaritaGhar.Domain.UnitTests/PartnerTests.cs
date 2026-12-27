using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Domain.UnitTests;

public sealed class PartnerTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Admin = Guid.NewGuid();

    private static Partner NewPartner() =>
        Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi More", PartnerCapabilities.PlantSeller | PartnerCapabilities.Gardener, Now).Value;

    private static void ApproveAllRequired(Partner partner)
    {
        foreach (var type in KycPolicy.StandardDocuments)
        {
            var document = partner.SubmitDocument(type, $"https://files.example.com/{type}.jpg", Now).Value;
            partner.ApproveDocument(document.Id, Admin, Now);
        }
    }

    [Fact]
    public void Partner_must_offer_something() =>
        Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi", PartnerCapabilities.None, Now).Error
            .ShouldBe(PartnerErrors.NoCapabilities);

    [Fact]
    public void Cannot_activate_before_required_kyc_is_approved()
    {
        var partner = NewPartner();

        partner.Activate(Admin, KycPolicy.Standard, Now).Error.ShouldBe(PartnerErrors.KycIncomplete);
        partner.Status.ShouldBe(PartnerStatus.PendingVerification);
    }

    [Fact]
    public void Activates_once_all_required_documents_are_approved()
    {
        var partner = NewPartner();
        ApproveAllRequired(partner);

        partner.Activate(Admin, KycPolicy.Standard, Now).IsSuccess.ShouldBeTrue();
        partner.Status.ShouldBe(PartnerStatus.Active);
        partner.DomainEvents.OfType<PartnerActivatedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void A_rejected_reupload_makes_kyc_incomplete_again()
    {
        var partner = NewPartner();
        ApproveAllRequired(partner);

        var reupload = partner.SubmitDocument(DocumentType.Pan, "https://files.example.com/pan-2.jpg", Now.AddDays(1)).Value;
        partner.RejectDocument(reupload.Id, "Blurry photo", Admin, Now.AddDays(1));

        partner.IsKycComplete(KycPolicy.Standard).ShouldBeFalse();
    }

    [Fact]
    public void Document_cannot_be_reviewed_twice()
    {
        var partner = NewPartner();
        var document = partner.SubmitDocument(DocumentType.Aadhaar, "https://files.example.com/a.jpg", Now).Value;
        partner.ApproveDocument(document.Id, Admin, Now);

        partner.RejectDocument(document.Id, "Changed my mind", Admin, Now).Error.ShouldBe(PartnerErrors.DocumentAlreadyReviewed);
    }

    [Fact]
    public void Reinstating_without_complete_kyc_returns_to_verification()
    {
        var partner = NewPartner();
        partner.Suspend("Complaint", Now);

        partner.Reinstate(KycPolicy.Standard, Now).IsSuccess.ShouldBeTrue();
        partner.Status.ShouldBe(PartnerStatus.PendingVerification);
    }
}
