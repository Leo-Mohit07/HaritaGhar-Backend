using System.Net;
using Npgsql;

namespace HaritaGhar.API.Tests;

public sealed class MarketplaceSecurityTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static readonly byte[] Photo = [0xFF, 0xD8, 0xFF, 0xE0, .. "a photo of an identity card"u8];

    private void RequireDocker() => Assert.SkipWhen(fixture.SkipReason is not null, fixture.SkipReason ?? string.Empty);

    private async Task<Guid> CityIdAsync(string name) => (Guid)(await fixture.SqlAsync($"SELECT id FROM locations.cities WHERE name = '{name}'"))!;

    private static object Profile(string fullName, Guid cityId, string[]? capabilities = null) => new
    {
        fullName,
        capabilities = capabilities ?? ["PlantSeller"],
        baseLatitude = 16.70m,
        baseLongitude = 74.23m,
        serviceRadiusKm = 100,
        cityId
    };

    private async Task<(ApiSession Session, Guid PartnerId)> ActiveSellerAsync(string phone)
    {
        var session = fixture.NewSession();
        await session.SignInByPhoneAsync(phone, "Partner");
        var partnerId = (await session.PostAsync("partners/me", new { fullName = "Ravi More", capabilities = new[] { "PlantSeller" } })).ShouldSucceed().Get<Guid>("id");
        (await session.PutAsync("partners/me", Profile("Ravi More", await CityIdAsync("Kolhapur")))).ShouldSucceed();

        foreach (var type in new[] { "Aadhaar", "Pan", "BankAccount", "Selfie" })
        {
            var documentId = (await session.UploadDocumentAsync(type, Photo)).ShouldSucceed().Get<Guid>("id");
            (await fixture.Owner.PostAsync($"admin/partners/{partnerId}/documents/{documentId}/review", new { approve = true })).ShouldSucceed();
        }

        (await fixture.Owner.PostAsync($"admin/partners/{partnerId}/activate")).ShouldSucceed();
        (await session.PutAsync("partners/me/availability", new { acceptingWork = true })).ShouldSucceed();
        return (session, partnerId);
    }

    [Fact]
    public async Task Kyc_file_is_encrypted_and_every_look_at_it_is_logged()
    {
        RequireDocker();
        var partner = fixture.NewSession();
        await partner.SignInByPhoneAsync("+919000000001", "Partner");
        var partnerId = (await partner.PostAsync("partners/me", new { fullName = "Ravi More", capabilities = new[] { "Gardener" } })).ShouldSucceed().Get<Guid>("id");

        (await partner.UploadDocumentAsync("Aadhaar", "<script>alert(1)</script>"u8.ToArray())).ShouldFail(HttpStatusCode.BadRequest, "Partner.UnsupportedFile");
        (await partner.UploadDocumentAsync("Aadhaar", [.. Photo, .. new byte[5 * 1024 * 1024]])).Status.ShouldBe(HttpStatusCode.BadRequest);
        (await partner.PostAsync("partners/me/documents", new MultipartFormDataContent { { new StringContent("Aadhaar"), "documentType" } }))
            .Status.ShouldBe(HttpStatusCode.BadRequest);
        var documentId = (await partner.UploadDocumentAsync("Aadhaar", Photo)).ShouldSucceed().Get<Guid>("id");

        var stored = (byte[])(await fixture.SqlAsync($"SELECT protected_content FROM partners.partner_document_files WHERE document_id = '{documentId}'"))!;
        stored.AsSpan().IndexOf("identity card"u8).ShouldBe(-1);

        var path = $"/api/v1/admin/partners/{partnerId}/documents/{documentId}/file";
        using var file = await fixture.Owner.Client.GetAsync(path, TestContext.Current.CancellationToken);
        (await file.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).ShouldBe(Photo);
        file.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        file.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        file.Headers.CacheControl!.NoStore.ShouldBeTrue();

        using var asPartner = await partner.Client.GetAsync(path, TestContext.Current.CancellationToken);
        asPartner.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await fixture.Owner.GetAsync($"admin/partners/{partnerId}/documents/{Guid.NewGuid()}/file")).ShouldFail(HttpStatusCode.NotFound, "Partner.DocumentNotFound");

        var log = (await fixture.Owner.GetAsync($"admin/audit-log?subjectId={partnerId}&action=GetPartnerDocumentFile")).ShouldSucceed();
        log.Body!["items"]!.AsArray().ShouldHaveSingleItem()!["details"]!["documentId"]!.GetValue<Guid>().ShouldBe(documentId);
    }

    [Fact]
    public async Task Approved_seller_who_changes_name_is_closed_until_reviewed()
    {
        RequireDocker();
        var (seller, partnerId) = await ActiveSellerAsync("+919000000002");
        var kolhapur = await CityIdAsync("Kolhapur");

        (await seller.PutAsync("partners/me", Profile("Ravi More", Guid.NewGuid()))).ShouldFail(HttpStatusCode.NotFound, "Location.CityNotFound");
        (await seller.PutAsync("partners/me", Profile("Ravi More", await CityIdAsync("Bengaluru")))).ShouldFail(HttpStatusCode.BadRequest, "Partner.CityMismatch");
        (await seller.PutAsync("partners/me", Profile("Ravi More", kolhapur))).ShouldSucceed().Get<string>("status").ShouldBe("Active");

        var changed = (await seller.PutAsync("partners/me", Profile("Somebody Else", kolhapur))).ShouldSucceed();
        changed.Get<string>("status").ShouldBe("PendingVerification");
        changed.Get<bool>("isAcceptingWork").ShouldBeFalse();
        (await seller.PutAsync("partners/me/availability", new { acceptingWork = true })).ShouldFail(HttpStatusCode.Conflict, "Partner.NotActiveForWork");

        (await fixture.Owner.GetAsync($"admin/partners/{partnerId}")).ShouldSucceed().Get<string>("reviewReason").ShouldContain("name");
    }

    [Fact]
    public async Task Postal_code_decides_the_state_for_gst()
    {
        RequireDocker();
        var (seller, _) = await ActiveSellerAsync("+919000000003");
        var plant = (await seller.PostAsync("partners/me/plants", new
        {
            plant = new
            {
                name = "Tulsi", description = "Holy basil.", category = "Medicinal", sunlight = "FullSun", watering = "Daily",
                priceInPaise = 9900, photoUrls = new[] { "https://files.example.com/tulsi.jpg" }
            },
            stockQuantity = 5
        })).ShouldSucceed();
        var plantId = plant.Get<Guid>("id");
        (await seller.PostAsync($"partners/me/plants/{plantId}/publish")).ShouldSucceed();

        var customer = fixture.NewSession();
        await customer.SignInByPhoneAsync("+919000000004", "Customer");
        (await customer.PostAsync("customers/me", new { fullName = "Asha Patil" })).ShouldSucceed();

        async Task<ApiResponse> OrderToAsync(string city)
        {
            var added = (await customer.PostAsync("customers/me/addresses", new
            {
                label = city, type = "Home", line1 = "12 Station Road", city, cityId = await CityIdAsync(city),
                postalCode = "416001", latitude = 16.70m, longitude = 74.23m
            })).ShouldSucceed();
            var addressId = await fixture.SqlAsync($"SELECT id FROM customers.customer_addresses WHERE label = '{city}'");
            added.Body.ShouldNotBeNull();
            return await customer.PostAsync("orders", new { requestId = Guid.NewGuid(), addressId, items = new[] { new { plantId, quantity = 1 } } });
        }

        // Belagavi is in Karnataka but close enough to pass the distance check; the PIN code is Maharashtra's.
        (await OrderToAsync("Belagavi")).ShouldFail(HttpStatusCode.Conflict, "Order.AddressCityMismatch");
        (await OrderToAsync("Kolhapur")).ShouldSucceed();
    }

    private static async Task<Guid> PublishPlantAsync(ApiSession seller)
    {
        var plant = (await seller.PostAsync("partners/me/plants", new
        {
            plant = new
            {
                name = "Neem", description = "Neem sapling.", category = "Medicinal", sunlight = "FullSun", watering = "Daily",
                priceInPaise = 9900, photoUrls = new[] { "https://files.example.com/neem.jpg" }
            },
            stockQuantity = 5
        })).ShouldSucceed();
        var plantId = plant.Get<Guid>("id");
        (await seller.PostAsync($"partners/me/plants/{plantId}/publish")).ShouldSucceed();
        return plantId;
    }

    [Fact]
    public async Task Seller_can_buy_from_others_with_the_same_number_but_not_from_themselves()
    {
        RequireDocker();
        var (farmer, _) = await ActiveSellerAsync("+919000000010");
        var (nursery, _) = await ActiveSellerAsync("+919000000011");
        var ownPlant = await PublishPlantAsync(farmer);
        var otherPlant = await PublishPlantAsync(nursery);

        // Choosing the customer app at sign-in is not enough; the profile is what adds the role.
        await farmer.SignInByPhoneAsync("+919000000010", "Customer");
        farmer.Roles.ShouldBe(["Partner"]);
        (await farmer.GetAsync("customers/me")).Status.ShouldBe(HttpStatusCode.Forbidden);

        (await farmer.PostAsync("customers/me", new { fullName = "Ravi More" })).ShouldSucceed();
        await farmer.RefreshAsync();
        farmer.Roles.ShouldBe(["Customer", "Partner"]);

        (await farmer.PostAsync("customers/me/addresses", new
        {
            label = "Farm", type = "Home", line1 = "12 Station Road", city = "Kolhapur", cityId = await CityIdAsync("Kolhapur"),
            postalCode = "416001", latitude = 16.70m, longitude = 74.23m
        })).ShouldSucceed();
        var addressId = await fixture.SqlAsync("SELECT id FROM customers.customer_addresses WHERE label = 'Farm'");
        object OrderFor(Guid plantId) => new { requestId = Guid.NewGuid(), addressId, items = new[] { new { plantId, quantity = 1 } } };

        (await farmer.PostAsync("orders", OrderFor(ownPlant))).ShouldFail(HttpStatusCode.Conflict, "Order.OwnShop");
        (await farmer.PostAsync("orders", OrderFor(otherPlant))).ShouldSucceed();
        (await farmer.GetAsync("partners/me")).ShouldSucceed().Get<string>("status").ShouldBe("Active");

        foreach (var role in new[] { "Customer", "Partner" })
        {
            var found = (await fixture.Owner.GetAsync($"admin/users?role={role}&phoneNumber=%2B919000000010")).ShouldSucceed();
            found.Body!["items"]!.AsArray().ShouldHaveSingleItem()!["roles"]!.AsArray().Count.ShouldBe(2);
        }

        (await fixture.Owner.GetAsync("admin/users?role=Customer&phoneNumber=%2B919000000011")).ShouldSucceed().Body!["items"]!.AsArray().ShouldBeEmpty();
    }

    [Fact]
    public async Task Customer_who_starts_selling_is_signed_out_on_other_devices()
    {
        RequireDocker();
        const string phone = "+919000000012";
        var tablet = fixture.NewSession();
        await tablet.SignInByPhoneAsync(phone, "Customer", device: "tablet");
        var customer = fixture.NewSession();
        await customer.SignInByPhoneAsync(phone, "Customer");

        (await customer.PostAsync("partners/me", new { fullName = "Asha Patil", capabilities = new[] { "PlantSeller" } })).ShouldSucceed();

        (await tablet.TryRefreshAsync()).ShouldFail(HttpStatusCode.Unauthorized, "Auth.RefreshTokenInvalid");
        await customer.RefreshAsync();
        customer.Roles.ShouldBe(["Customer", "Partner"]);
        (await customer.GetAsync("partners/me")).ShouldSucceed().Get<string>("status").ShouldNotBe("Active");
    }

    [Fact]
    public async Task Staff_cannot_buy_or_sell_and_the_database_refuses_a_mix_of_roles()
    {
        RequireDocker();
        (await fixture.Owner.PostAsync("customers/me", new { fullName = "Owner" })).Status.ShouldBe(HttpStatusCode.Forbidden);
        (await fixture.Owner.PostAsync("partners/me", new { fullName = "Owner", capabilities = new[] { "PlantSeller" } })).Status.ShouldBe(HttpStatusCode.Forbidden);

        await Should.ThrowAsync<PostgresException>(() => fixture.SqlAsync(
            $"UPDATE identity.users SET roles = ARRAY['Customer','Admin'] WHERE id = '{fixture.Owner.UserId}'"));
    }

    [Fact]
    public async Task Suspending_a_customer_ends_their_session_and_support_sees_masked_numbers()
    {
        RequireDocker();
        var customer = fixture.NewSession();
        await customer.SignInByPhoneAsync("+919000000005", "Customer");

        var found = (await fixture.Owner.GetAsync("admin/users?phoneNumber=%2B919000000005")).ShouldSucceed();
        found.Body!["items"]!.AsArray().ShouldHaveSingleItem()!["phoneNumber"]!.GetValue<string>().ShouldNotContain("9000000005");
        (await fixture.Owner.GetAsync($"admin/users/{customer.UserId}")).ShouldSucceed().Get<string>("phoneNumber").ShouldBe("+919000000005");
        (await fixture.Owner.GetAsync($"admin/users/{fixture.Owner.UserId}")).Status.ShouldBe(HttpStatusCode.NotFound);

        (await fixture.Owner.PostAsync($"admin/users/{customer.UserId}/suspend", new { reason = "Abuse" })).ShouldSucceed();
        (await fixture.Owner.GetAsync($"admin/users/{customer.UserId}")).ShouldSucceed().Get<int>("activeSessions").ShouldBe(0);
    }
}
