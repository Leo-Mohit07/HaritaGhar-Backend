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
            var document = partner.SubmitDocument(type, "image/jpeg", 1_000, Now).Value;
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

        var reupload = partner.SubmitDocument(DocumentType.Pan, "image/jpeg", 1_000, Now.AddDays(1)).Value;
        partner.RejectDocument(reupload.Id, "Blurry photo", Admin, KycPolicy.Standard, Now.AddDays(1));

        partner.IsKycComplete(KycPolicy.Standard).ShouldBeFalse();
    }

    [Fact]
    public void Document_cannot_be_reviewed_twice()
    {
        var partner = NewPartner();
        var document = partner.SubmitDocument(DocumentType.Aadhaar, "image/jpeg", 1_000, Now).Value;
        partner.ApproveDocument(document.Id, Admin, Now);

        partner.RejectDocument(document.Id, "Changed my mind", Admin, KycPolicy.Standard, Now).Error.ShouldBe(PartnerErrors.DocumentAlreadyReviewed);
    }

    [Fact]
    public void Reinstating_without_complete_kyc_returns_to_verification()
    {
        var partner = NewPartner();
        partner.Suspend("Complaint", Now);

        partner.Reinstate(KycPolicy.Standard, Now).IsSuccess.ShouldBeTrue();
        partner.Status.ShouldBe(PartnerStatus.PendingVerification);
    }

    private static Partner ActivePartner()
    {
        var partner = NewPartner();
        ApproveAllRequired(partner);
        partner.Activate(Admin, KycPolicy.Standard, Now);
        partner.SetAcceptingWork(true, Now);
        return partner;
    }

    private static Result Update(Partner partner, string name, string? businessName, PartnerCapabilities capabilities) =>
        partner.UpdateProfile(name, businessName, "New description", null, null, capabilities, null, 10m, null, Now);

    [Theory]
    [InlineData("Someone Else", null, PartnerCapabilities.PlantSeller | PartnerCapabilities.Gardener)]
    [InlineData("Ravi More", "Famous Nursery", PartnerCapabilities.PlantSeller | PartnerCapabilities.Gardener)]
    [InlineData("Ravi More", null, PartnerCapabilities.PlantSeller | PartnerCapabilities.LandOwner)]
    public void Changing_what_was_approved_closes_the_shop_until_an_admin_looks_again(string name, string? businessName, PartnerCapabilities capabilities)
    {
        var partner = ActivePartner();

        Update(partner, name, businessName, capabilities).IsSuccess.ShouldBeTrue();

        partner.Status.ShouldBe(PartnerStatus.PendingVerification);
        partner.IsAcceptingWork.ShouldBeFalse();
        partner.ReviewReason.ShouldNotBeNull();
        partner.DomainEvents.OfType<PartnerSentBackToReviewDomainEvent>().ShouldHaveSingleItem();

        partner.Activate(Admin, KycPolicy.Standard, Now).IsSuccess.ShouldBeTrue();
        partner.ReviewReason.ShouldBeNull();
    }

    [Fact]
    public void Dropping_a_type_of_work_or_changing_the_description_needs_no_review()
    {
        var partner = ActivePartner();

        Update(partner, "Ravi More", " ", PartnerCapabilities.PlantSeller);

        partner.Status.ShouldBe(PartnerStatus.Active);
        partner.IsAcceptingWork.ShouldBeTrue();
    }

    [Fact]
    public void Rejecting_a_required_document_closes_an_active_shop()
    {
        var partner = ActivePartner();
        var reupload = partner.SubmitDocument(DocumentType.Pan, "image/jpeg", 1_000, Now.AddDays(1)).Value;
        partner.Status.ShouldBe(PartnerStatus.Active);

        partner.RejectDocument(reupload.Id, "Not a PAN card", Admin, KycPolicy.Standard, Now.AddDays(1));

        partner.Status.ShouldBe(PartnerStatus.PendingVerification);
        partner.Activate(Admin, KycPolicy.Standard, Now.AddDays(1)).Error.ShouldBe(PartnerErrors.KycIncomplete);
    }

    [Fact]
    public void Rejecting_an_optional_document_leaves_the_shop_open()
    {
        var partner = ActivePartner();
        var licence = partner.SubmitDocument(DocumentType.NurseryLicense, "image/jpeg", 1_000, Now).Value;

        partner.RejectDocument(licence.Id, "Expired", Admin, KycPolicy.Standard, Now);

        partner.Status.ShouldBe(PartnerStatus.Active);
    }

    [Fact]
    public void A_new_upload_replaces_one_nobody_reviewed_yet()
    {
        var partner = NewPartner();
        var first = partner.SubmitDocument(DocumentType.Pan, "image/jpeg", 1_000, Now).Value;
        var second = partner.SubmitDocument(DocumentType.Pan, "image/png", 2_000, Now).Value;

        partner.Documents.ShouldHaveSingleItem().Id.ShouldBe(second.Id);
        partner.ApproveDocument(first.Id, Admin, Now).Error.ShouldBe(PartnerErrors.DocumentNotFound);
    }

    [Fact]
    public void Activating_does_not_lift_a_suspension()
    {
        var partner = ActivePartner();
        partner.Suspend("Complaint", Now);

        partner.Activate(Admin, KycPolicy.Standard, Now).Error.ShouldBe(PartnerErrors.Suspended);
    }

    [Fact]
    public void File_type_comes_from_the_content()
    {
        PartnerDocument.DetectContentType([0xFF, 0xD8, 0xFF, 0xE0]).ShouldBe("image/jpeg");
        PartnerDocument.DetectContentType("%PDF-1.7"u8).ShouldBe("application/pdf");
        PartnerDocument.DetectContentType("<html>"u8).ShouldBeNull();
        PartnerDocument.DetectContentType([]).ShouldBeNull();
    }
}
