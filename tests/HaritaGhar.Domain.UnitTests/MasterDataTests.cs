using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Commissions;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.UnitTests;

public sealed class MasterDataTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Admin = Guid.NewGuid();

    private static MasterItemDetails Details(string? group) => new("Name", new Dictionary<string, string> { ["HI"] = " नाम " }, group, null, 0);

    [Theory]
    [InlineData(MasterList.Units, "Weight", true)]
    [InlineData(MasterList.Units, "Kharif", false)]
    [InlineData(MasterList.Units, null, false)]
    [InlineData(MasterList.LandTypes, null, true)]
    [InlineData(MasterList.LandTypes, "Weight", false)]
    public void Only_groups_the_list_knows_are_accepted(MasterList list, string? group, bool accepted) =>
        MasterItem.Create(list, "Code", Details(group), Now).IsSuccess.ShouldBe(accepted);

    [Fact]
    public void Every_list_creates_its_own_kind_of_entry()
    {
        string?[] groups = [null, "Weight", "Garden", "Garden", null, null, null, "Rabi", "CancelOrder"];

        Enum.GetValues<MasterList>().Zip(groups, (list, group) => MasterItem.Create(list, "Code", Details(group), Now).Value.GetType())
            .Distinct().Count().ShouldBe(groups.Length);
    }

    [Fact]
    public void Translations_are_tidied() =>
        MasterItem.Create(MasterList.SoilTypes, "Black", Details(null), Now).Value.Translations["hi"].ShouldBe("नाम");

    [Fact]
    public void A_hidden_category_stays_on_its_plants_but_cannot_be_chosen_again()
    {
        var category = TestCategories.Create("Indoor");
        var plant = PlantListing.Create(Guid.NewGuid(), Plant(category), 1, Now).Value;
        category.SetActive(false, Now);

        plant.Update(Plant(category), Now).IsSuccess.ShouldBeTrue();
        PlantListing.Create(Guid.NewGuid(), Plant(category), 1, Now).Error.ShouldBe(PlantErrors.CategoryHidden);
    }

    [Fact]
    public void A_partner_with_two_roles_needs_the_documents_of_both()
    {
        var policy = new KycPolicy(
        [
            new KycRequirement(PartnerCapabilities.FarmWorker, DocumentType.Aadhaar),
            new KycRequirement(PartnerCapabilities.PlantSeller, DocumentType.Aadhaar),
            new KycRequirement(PartnerCapabilities.PlantSeller, DocumentType.NurseryLicense)
        ]);

        policy.RequiredFor(PartnerCapabilities.FarmWorker).ShouldBe([DocumentType.Aadhaar]);
        policy.RequiredFor(PartnerCapabilities.FarmWorker | PartnerCapabilities.PlantSeller)
            .ShouldBe([DocumentType.Aadhaar, DocumentType.NurseryLicense]);
    }

    [Fact]
    public void A_partner_type_without_rules_falls_back_to_the_standard_documents() =>
        KycPolicy.Standard.RequiredFor(PartnerCapabilities.LandOwner).ShouldBe(KycPolicy.StandardDocuments);

    [Fact]
    public void Activation_follows_the_rules_of_the_partner_type()
    {
        var policy = new KycPolicy([new KycRequirement(PartnerCapabilities.FarmWorker, DocumentType.Aadhaar)]);
        var worker = Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi", PartnerCapabilities.FarmWorker, Now).Value;
        worker.Activate(Admin, policy, Now).Error.ShouldBe(PartnerErrors.KycIncomplete);

        worker.ApproveDocument(worker.SubmitDocument(DocumentType.Aadhaar, "https://files.example.com/a.jpg", Now).Value.Id, Admin, Now);
        worker.Activate(Admin, policy, Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Commission_cannot_be_backdated() =>
        CommissionRate.Create(PartnerCapabilities.PlantSeller, 500, Now.AddMinutes(-1), Admin, Now).Error.ShouldBe(CommissionErrors.StartsInPast);

    [Fact]
    public void Commission_is_set_for_one_partner_type_at_a_time() =>
        CommissionRate.Create(PartnerCapabilities.PlantSeller | PartnerCapabilities.Gardener, 500, null, Admin, Now).Error
            .ShouldBe(CommissionErrors.InvalidPartnerType);

    [Fact]
    public void Only_a_future_commission_rate_can_be_withdrawn()
    {
        var current = CommissionRate.Create(PartnerCapabilities.PlantSeller, 500, null, Admin, Now).Value;
        var future = CommissionRate.Create(PartnerCapabilities.PlantSeller, 700, Now.AddDays(1), Admin, Now).Value;

        current.EnsureCanWithdraw(Now).Error.ShouldBe(CommissionErrors.AlreadyStarted);
        future.EnsureCanWithdraw(Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Owner_decisions_are_not_given_to_ordinary_admins()
    {
        var admin = Permissions.DefaultFor(UserRole.Admin).ToArray();

        admin.ShouldNotContain(Permissions.CommissionManage);
        admin.ShouldNotContain(Permissions.KycManage);
        admin.ShouldContain(Permissions.MasterDataManage);
    }

    private static PlantDetails Plant(PlantCategory category) => new(
        "Tulsi", null, "Holy basil.", category, SunlightNeed.FullSun, WateringNeed.Daily, Money.Create(10_000).Value, null, []);
}
