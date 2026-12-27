using System.Net;
using System.Text;
using System.Text.Json;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Payments;
using HaritaGhar.Domain.Auditing;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Payments;
using HaritaGhar.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HaritaGhar.Application.UnitTests;

public sealed class PaymentFlowTests : IAsyncDisposable
{
    private const long Total = 21_000;
    private const string Captured = "captured";
    private static readonly DateTime Start = new(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc);

    private readonly RazorpayStub _razorpay = new();
    private readonly FixedClock _clock = new() { UtcNow = Start };
    private readonly Order _order;
    private readonly InMemoryStore _store;
    private readonly ServiceProvider _services;

    public PaymentFlowTests()
    {
        (var customer, _order) = PlacedOrder();
        _store = new InMemoryStore(customer, _order);

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Razorpay:KeyId"] = RazorpayStub.KeyId,
            ["Razorpay:KeySecret"] = RazorpayStub.KeySecret,
            ["Razorpay:WebhookSecret"] = RazorpayStub.WebhookSecret
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => _razorpay));

        // Everything above is what the API runs with. Only the database, the signed in user and the clock are swapped.
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IOrderRepository>(_store);
        services.AddSingleton<IPaymentRepository>(_store);
        services.AddSingleton<IRefundRepository>(_store);
        services.AddSingleton<ICustomerRepository>(_store);
        services.AddSingleton<IPaymentQueries>(_store);
        services.AddSingleton<IUnitOfWork>(_store);
        services.AddSingleton<ICurrentUser>(_store);
        services.AddSingleton<IAuditLog>(_store);
        _services = services.BuildServiceProvider();

        _razorpay.Respond = request => request switch
        {
            { Method: "POST", Path: "/v1/orders" } => (HttpStatusCode.OK, """{"id":"order_1","status":"created"}"""),
            { Method: "GET", Path: "/v1/orders/order_1/payments" } => (HttpStatusCode.OK, """{"items":[]}"""),
            _ => (HttpStatusCode.NotFound, "{}")
        };
    }

    private static (Customer Customer, Order Order) PlacedOrder()
    {
        var pune = GeoCoordinate.Create(18.520430m, 73.856744m).Value;
        const PartnerCapabilities capabilities = PartnerCapabilities.PlantSeller;
        var seller = Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi More", capabilities, Start).Value;
        foreach (var type in KycPolicy.StandardDocuments)
        {
            seller.ApproveDocument(seller.SubmitDocument(type, "image/jpeg", 1_000, Start).Value.Id, Guid.NewGuid(), Start);
        }

        seller.UpdateProfile("Ravi More", "More Nursery", null, null, null, capabilities, pune, 20m, Guid.NewGuid(), Start);
        seller.Activate(Guid.NewGuid(), KycPolicy.Standard, Start);
        seller.SetAcceptingWork(true, Start);

        var customer = Customer.Create(Guid.NewGuid(), PhoneNumber.Create("+919876543210").Value, "Asha Patil", Start);
        var address = customer.AddAddress(
            new AddressDetails("Home", AddressType.Home, "12 MG Road", null, null, "Pune", Guid.NewGuid(), "411001", pune), false, Start).Value;
        var plant = PlantListing.Create(
            seller.Id,
            new PlantDetails("Tulsi", null, "Holy basil.", TestCategories.Create("Medicinal"), SunlightNeed.FullSun, WateringNeed.Daily,
                Money.Create(Total).Value, null, ["https://files.example.com/tulsi.jpg"]),
            5,
            Start).Value;
        plant.Publish(Start);

        return (customer, Order.Place(Guid.NewGuid(), customer, seller, address, false, [new OrderLine(plant, null, 1)], Start).Value);
    }

    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);
    }

    private Task<Result<PaymentCheckoutResponse>> StartPaymentAsync() => SendAsync(new StartPaymentCommand(_order.Id));

    private Task<Result> WebhookAsync(string body, string? signature = null) =>
        SendAsync(new HandlePaymentWebhookCommand(Encoding.UTF8.GetBytes(body), signature ?? RazorpayStub.Sign(body, RazorpayStub.WebhookSecret)));

    private static string PaymentJson(string id = "pay_1", string status = Captured, long amount = Total, long refunded = 0) =>
        $$"""{"id":"{{id}}","order_id":"order_1","amount":{{amount}},"currency":"INR","status":"{{status}}","amount_refunded":{{refunded}},"method":"upi"}""";

    private static string PaymentWebhook(string payment, string name = "payment.captured") =>
        $$"""{"entity":"event","event":"{{name}}","contains":["payment"],"payload":{"payment":{"entity": {{payment}} } } }""";

    private static string RefundJson(string status, string id = "rfnd_1", long amount = Total) =>
        $$"""{"id":"{{id}}","payment_id":"pay_1","amount":{{amount}},"status":"{{status}}"}""";

    private static string RefundWebhook(string refund, string name) =>
        $$"""{"event":"{{name}}","payload":{"refund":{"entity": {{refund}} } } }""";

    private void RazorpayAnswers(string path, HttpStatusCode status, string body)
    {
        var otherwise = _razorpay.Respond;
        _razorpay.Respond = request => request.Path == path ? (status, body) : otherwise(request);
    }

    private async Task<Refund> LateRefundAsync()
    {
        await StartPaymentAsync();
        _order.Cancel(_clock.UtcNow);
        (await WebhookAsync(PaymentWebhook(PaymentJson()))).IsSuccess.ShouldBeTrue();
        return _store.Refunds.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Starting_payment_asks_razorpay_for_the_order_total_once()
    {
        var first = (await StartPaymentAsync()).Value;
        var second = (await StartPaymentAsync()).Value;

        second.ShouldBe(first);
        first.RazorpayOrderId.ShouldBe("order_1");
        first.RazorpayKeyId.ShouldBe(RazorpayStub.KeyId);

        var request = _razorpay.Requests.ShouldHaveSingleItem();
        request.Authorization.ShouldBe("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{RazorpayStub.KeyId}:{RazorpayStub.KeySecret}")));
        var body = JsonDocument.Parse(request.Body!).RootElement;
        body.GetProperty("amount").GetInt64().ShouldBe(Total);
        body.GetProperty("currency").GetString().ShouldBe("INR");
        body.GetProperty("receipt").GetString().ShouldBe(_order.OrderNumber);
        body.GetProperty("payment").GetProperty("capture").GetString().ShouldBe("automatic");
    }

    [Fact]
    public async Task Someone_elses_order_cannot_be_paid_or_seen()
    {
        await StartPaymentAsync();
        _store.UserId = Guid.NewGuid();

        (await StartPaymentAsync()).IsFailure.ShouldBeTrue();
        (await SendAsync(new GetOrderPaymentQuery(_order.Id))).IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData("payment.captured")]
    [InlineData("order.paid")]
    public async Task Webhook_confirms_the_order_however_often_it_arrives(string name)
    {
        await StartPaymentAsync();

        (await WebhookAsync(PaymentWebhook(PaymentJson(), name))).IsSuccess.ShouldBeTrue();
        (await WebhookAsync(PaymentWebhook(PaymentJson(), name))).IsSuccess.ShouldBeTrue();

        _order.Status.ShouldBe(OrderStatus.Confirmed);
        _store.Refunds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Webhook_with_a_changed_body_is_refused()
    {
        await StartPaymentAsync();
        var signature = RazorpayStub.Sign(PaymentWebhook(PaymentJson(amount: 1)), RazorpayStub.WebhookSecret);

        (await WebhookAsync(PaymentWebhook(PaymentJson()), signature)).Error.ShouldBe(PaymentErrors.InvalidWebhook);

        _order.Status.ShouldBe(OrderStatus.AwaitingPayment);
    }

    [Theory]
    [InlineData("""{"event":"payment.failed","payload":{}}""")]
    [InlineData("""{"event":"payment.captured","payload":{"payment":{"entity":{"id":"pay_1"}}}}""")]
    [InlineData("not json")]
    public async Task Signed_webhook_we_cannot_use_is_accepted_so_razorpay_keeps_sending(string body)
    {
        await StartPaymentAsync();

        (await WebhookAsync(body)).IsSuccess.ShouldBeTrue();

        _order.Status.ShouldBe(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task Confirming_from_the_app_works_without_any_webhook()
    {
        await StartPaymentAsync();
        RazorpayAnswers("/v1/orders/order_1/payments", HttpStatusCode.OK, $$"""{"items":[{{PaymentJson("pay_0", "failed")}},{{PaymentJson()}}]}""");

        var result = await SendAsync(new ConfirmPaymentCommand(_order.Id, "pay_1", RazorpayStub.Sign("order_1|pay_1", RazorpayStub.KeySecret)));

        result.Value.PaymentStatus.ShouldBe(nameof(PaymentStatus.Paid));
        _order.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task Forged_confirmation_is_refused_without_asking_razorpay()
    {
        await StartPaymentAsync();
        _razorpay.Requests.Clear();

        var result = await SendAsync(new ConfirmPaymentCommand(_order.Id, "pay_1", RazorpayStub.Sign("order_1|pay_1", "guess")));

        result.Error.ShouldBe(PaymentErrors.InvalidSignature);
        _razorpay.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("authorized", 0)]
    [InlineData("refunded", Total)]
    public async Task Money_that_is_not_collected_does_not_confirm_the_order(string status, long refunded)
    {
        await StartPaymentAsync();
        RazorpayAnswers("/v1/orders/order_1/payments", HttpStatusCode.OK, $$"""{"items":[{{PaymentJson(status: status, refunded: refunded)}}]}""");

        var result = await SendAsync(new ConfirmPaymentCommand(_order.Id, "pay_1", RazorpayStub.Sign("order_1|pay_1", RazorpayStub.KeySecret)));

        result.Value.PaymentStatus.ShouldBe(nameof(PaymentStatus.Pending));
        _order.Status.ShouldBe(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task Outage_while_confirming_shows_pending_and_tells_the_background_check()
    {
        await StartPaymentAsync();
        RazorpayAnswers("/v1/orders/order_1/payments", HttpStatusCode.BadGateway, "<html>");

        var result = await SendAsync(new ConfirmPaymentCommand(_order.Id, "pay_1", RazorpayStub.Sign("order_1|pay_1", RazorpayStub.KeySecret)));

        result.Value.PaymentStatus.ShouldBe(nameof(PaymentStatus.Pending));
        (await SendAsync(new CheckOrderPaymentCommand(_order.Id))).Error.ShouldBe(PaymentErrors.ProviderUnavailable);
    }

    [Fact]
    public async Task Late_payment_is_refunded_once_even_when_reported_again()
    {
        var refund = await LateRefundAsync();
        await WebhookAsync(PaymentWebhook(PaymentJson()));
        RazorpayAnswers("/v1/payments/pay_1/refund", HttpStatusCode.OK, RefundJson("processed"));

        (await SendAsync(new ProcessRefundCommand(refund.Id))).IsSuccess.ShouldBeTrue();
        (await SendAsync(new ProcessRefundCommand(refund.Id))).IsSuccess.ShouldBeTrue();

        _store.Refunds.ShouldHaveSingleItem().Status.ShouldBe(RefundStatus.Completed);
        var request = _razorpay.Requests.Where(item => item.Path == "/v1/payments/pay_1/refund").ShouldHaveSingleItem();
        request.RefundKey.ShouldNotBeNullOrEmpty();
        JsonDocument.Parse(request.Body!).RootElement.GetProperty("amount").GetInt64().ShouldBe(Total);
    }

    [Fact]
    public async Task Refund_waits_for_the_webhook_when_the_bank_needs_time()
    {
        var refund = await LateRefundAsync();
        RazorpayAnswers("/v1/payments/pay_1/refund", HttpStatusCode.OK, RefundJson("pending"));

        await SendAsync(new ProcessRefundCommand(refund.Id));
        refund.Status.ShouldBe(RefundStatus.Processing);

        await WebhookAsync(RefundWebhook(RefundJson("processed"), "refund.processed"));
        refund.Status.ShouldBe(RefundStatus.Completed);
    }

    [Fact]
    public async Task Refund_the_bank_rejects_is_sent_again_with_a_new_key()
    {
        var refund = await LateRefundAsync();
        RazorpayAnswers("/v1/payments/pay_1/refund", HttpStatusCode.OK, RefundJson("pending"));
        await SendAsync(new ProcessRefundCommand(refund.Id));

        await WebhookAsync(RefundWebhook(RefundJson("failed"), "refund.failed"));
        refund.Status.ShouldBe(RefundStatus.Pending);

        _clock.UtcNow = refund.NextAttemptAtUtc!.Value;
        await SendAsync(new ProcessRefundCommand(refund.Id));
        _razorpay.Requests.Where(item => item.RefundKey is not null).Select(item => item.RefundKey).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public async Task Refund_already_made_by_hand_is_marked_completed()
    {
        var refund = await LateRefundAsync();
        RazorpayAnswers("/v1/payments/pay_1/refund", HttpStatusCode.BadRequest,
            """{"error":{"code":"BAD_REQUEST_ERROR","description":"The payment has been fully refunded already"}}""");
        RazorpayAnswers("/v1/payments/pay_1", HttpStatusCode.OK, PaymentJson(status: "refunded", refunded: Total));

        await SendAsync(new ProcessRefundCommand(refund.Id));

        refund.Status.ShouldBe(RefundStatus.Completed);
    }

    [Fact]
    public async Task Partial_refund_made_by_hand_does_not_close_the_full_one()
    {
        var refund = await LateRefundAsync();

        await WebhookAsync(RefundWebhook(RefundJson("processed", "rfnd_manual", 100), "refund.processed"));

        refund.Status.ShouldBe(RefundStatus.Pending);
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        _razorpay.Dispose();
    }

    private sealed class FixedClock : TimeProvider
    {
        public DateTime UtcNow { get; set; }

        public override DateTimeOffset GetUtcNow() => new(UtcNow);
    }
}
