using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Payments;
using ECommerce.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ECommerce.Tests;

/// <summary>
/// The payment lifecycle on the sandbox gateway: intents, attempts, refunds, webhooks and
/// idempotency. Every rule here is one a payment system has to get right, so each is a test.
/// </summary>
public class PaymentServiceTests : IDisposable
{
    private readonly TestDb _db;
    private readonly SandboxPaymentGateway _gateway;
    private readonly PaymentService _payments;

    public PaymentServiceTests()
    {
        _db = new TestDb();
        _gateway = TestPayments.Gateway();
        _payments = TestPayments.Service(_db.Context);
    }

    public void Dispose() => _db.Dispose();

    private async Task<(int UserId, Order Order)> PendingOrderAsync(decimal total = 120.50m)
    {
        var user = new User { Email = $"buyer{Guid.NewGuid():N}@test.local", PasswordHash = "x", Role = Roles.Customer };
        _db.Context.Users.Add(user);
        await _db.Context.SaveChangesAsync();

        var order = new Order
        {
            UserId = user.Id,
            CreatedAtUtc = DateTime.UtcNow,
            Status = OrderStatus.Pending,
            Total = total,
            ShippingAddress = "1 Test Street, Cairo, EG",
        };

        _db.Context.Orders.Add(order);
        await _db.Context.SaveChangesAsync();
        return (user.Id, order);
    }

    [Fact]
    public async Task An_intent_is_created_for_the_order_total_and_reused_while_it_is_open()
    {
        var (userId, order) = await PendingOrderAsync(120.50m);

        var first = await _payments.CreateIntentAsync(userId, order.Id);
        var again = await _payments.CreateIntentAsync(userId, order.Id);

        Assert.Equal(120.50m, first.Amount);
        Assert.Equal("USD", first.Currency);
        Assert.Equal("RequiresPayment", first.Status);
        Assert.Equal("Sandbox", first.Provider);
        Assert.StartsWith("pi_", first.Id);
        Assert.Equal(first.Id, again.Id);
        Assert.Single(_db.Context.PaymentIntents);
    }

    [Fact]
    public async Task An_order_that_is_not_pending_cannot_get_an_intent()
    {
        var (userId, order) = await PendingOrderAsync();
        order.Status = OrderStatus.Paid;
        await _db.Context.SaveChangesAsync();

        var failure = await Assert.ThrowsAsync<ServiceException>(() => _payments.CreateIntentAsync(userId, order.Id));
        Assert.Equal(409, failure.StatusCode);
    }

    [Fact]
    public async Task Another_customers_order_is_not_found()
    {
        var (_, order) = await PendingOrderAsync();

        var failure = await Assert.ThrowsAsync<ServiceException>(() => _payments.CreateIntentAsync(9_999, order.Id));
        Assert.Equal(404, failure.StatusCode);
    }

    [Fact]
    public async Task A_captured_card_marks_the_order_paid_and_records_the_attempt()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        var paid = await _payments.ConfirmAsync(userId, intent.Id, "tok_visa");

        Assert.Equal("Succeeded", paid.Status);
        Assert.Single(paid.Attempts);
        Assert.Equal("visa", paid.Attempts[0].CardBrand);
        Assert.Equal("4242", paid.Attempts[0].CardLast4);

        var stored = await _db.Context.Orders.FindAsync(order.Id);
        Assert.Equal(OrderStatus.Paid, stored!.Status);
        Assert.StartsWith("pi_sandbox_", stored.PaymentReference);
    }

    [Fact]
    public async Task A_declined_card_answers_402_and_leaves_the_order_unpaid()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.ConfirmAsync(userId, intent.Id, SandboxPaymentGateway.DeclinedToken));

        Assert.Equal(402, failure.StatusCode);
        Assert.Contains("declined", failure.Message, StringComparison.OrdinalIgnoreCase);

        var stored = await _db.Context.Orders.FindAsync(order.Id);
        Assert.Equal(OrderStatus.Pending, stored!.Status);
        Assert.Null(stored.PaymentReference);

        var attempt = Assert.Single(_db.Context.PaymentAttempts);
        Assert.Equal(PaymentIntentStatus.Failed, attempt.Status);
        Assert.Equal("card_declined", attempt.ErrorCode);
    }

    [Fact]
    public async Task A_failed_card_can_be_tried_again_on_the_same_intent()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        await Assert.ThrowsAsync<ServiceException>(
            () => _payments.ConfirmAsync(userId, intent.Id, SandboxPaymentGateway.InsufficientFundsToken));

        var retried = await _payments.ConfirmAsync(userId, intent.Id, "tok_visa");

        Assert.Equal("Succeeded", retried.Status);
        Assert.Equal(2, retried.Attempts.Count);
    }

    [Fact]
    public async Task Confirming_a_captured_payment_again_does_not_charge_twice()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        await _payments.ConfirmAsync(userId, intent.Id, "tok_visa");
        var second = await _payments.ConfirmAsync(userId, intent.Id, "tok_visa");

        Assert.Equal("Succeeded", second.Status);
        Assert.Single(_db.Context.PaymentAttempts);
    }

    [Fact]
    public async Task A_retry_with_the_same_idempotency_key_gets_the_same_answer_without_a_second_attempt()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        var first = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.ConfirmAsync(userId, intent.Id, SandboxPaymentGateway.DeclinedToken, "key-decline"));
        var replay = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.ConfirmAsync(userId, intent.Id, SandboxPaymentGateway.DeclinedToken, "key-decline"));

        Assert.Equal(402, first.StatusCode);
        Assert.Equal(402, replay.StatusCode);
        Assert.Single(_db.Context.PaymentAttempts);
    }

    [Fact]
    public async Task An_idempotency_key_reused_for_a_different_request_is_refused()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        await _payments.ConfirmAsync(userId, intent.Id, "tok_visa", "key-one");

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.ConfirmAsync(userId, intent.Id, "tok_other", "key-one"));

        Assert.Equal(409, failure.StatusCode);
    }

    [Fact]
    public async Task A_payment_can_be_refunded_in_parts_but_never_beyond_what_was_captured()
    {
        var (userId, order) = await PendingOrderAsync(100m);
        var intent = await _payments.CreateIntentAsync(userId, order.Id);
        await _payments.ConfirmAsync(userId, intent.Id, "tok_visa");

        var partial = await _payments.RefundAsync(userId, intent.Id, 40m, "damaged_item", isAdmin: false);
        Assert.Equal(40m, partial.RefundedAmount);

        var rest = await _payments.RefundAsync(userId, intent.Id, null, "requested_by_customer", isAdmin: false);
        Assert.Equal(100m, rest.RefundedAmount);
        Assert.Equal(2, rest.Refunds.Count);

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.RefundAsync(userId, intent.Id, 1m, "again", isAdmin: false));
        Assert.Equal(400, failure.StatusCode);
    }

    [Fact]
    public async Task An_uncaptured_payment_cannot_be_refunded()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.RefundAsync(userId, intent.Id, 10m, "test", isAdmin: false));

        Assert.Equal(409, failure.StatusCode);
    }

    [Fact]
    public async Task A_verified_webhook_completes_the_payment_and_a_replay_is_ignored()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        // Move the intent to the state a provider would report on: a reference and no capture yet.
        var stored = _db.Context.PaymentIntents.Single();
        stored.ProviderReference = "pi_sandbox_webhook";
        await _db.Context.SaveChangesAsync();

        var payload = SandboxPaymentGateway.EventPayload("evt_1", "payment_intent.succeeded", "pi_sandbox_webhook");
        var signature = _gateway.SignForTesting(payload, DateTimeOffset.UtcNow);

        await _payments.HandleWebhookAsync("Sandbox", payload, signature);
        await _payments.HandleWebhookAsync("Sandbox", payload, signature);

        var after = await _db.Context.Orders.FindAsync(order.Id);
        Assert.Equal(OrderStatus.Paid, after!.Status);
        Assert.Single(_db.Context.ProcessedWebhookEvents);
        Assert.Equal(PaymentIntentStatus.Succeeded, _db.Context.PaymentIntents.Single().Status);
    }

    [Fact]
    public async Task A_webhook_with_a_wrong_signature_changes_nothing()
    {
        var (userId, order) = await PendingOrderAsync();
        await _payments.CreateIntentAsync(userId, order.Id);

        var payload = SandboxPaymentGateway.EventPayload("evt_2", "payment_intent.succeeded", "pi_sandbox_webhook");

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.HandleWebhookAsync("Sandbox", payload, "t=1,v1=deadbeef"));

        Assert.Equal(400, failure.StatusCode);
        Assert.Equal(OrderStatus.Pending, (await _db.Context.Orders.FindAsync(order.Id))!.Status);
    }

    [Fact]
    public async Task A_webhook_older_than_the_tolerance_is_refused()
    {
        var payload = SandboxPaymentGateway.EventPayload("evt_3", "payment_intent.succeeded", "pi_sandbox_webhook");
        var signature = _gateway.SignForTesting(payload, DateTimeOffset.UtcNow.AddMinutes(-30));

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.HandleWebhookAsync("Sandbox", payload, signature));

        Assert.Equal(400, failure.StatusCode);
    }

    [Fact]
    public async Task An_unknown_provider_is_not_accepted()
    {
        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => _payments.HandleWebhookAsync("PayPal", "{}", null));

        Assert.Equal(404, failure.StatusCode);
    }

    [Fact]
    public async Task A_customer_cannot_read_or_refund_someone_elses_payment()
    {
        var (userId, order) = await PendingOrderAsync();
        var intent = await _payments.CreateIntentAsync(userId, order.Id);

        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(() => _payments.GetAsync(4242, intent.Id, false))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(
            () => _payments.RefundAsync(4242, intent.Id, 1m, "test", isAdmin: false))).StatusCode);

        // An admin may look at it.
        Assert.Equal(intent.Id, (await _payments.GetAsync(4242, intent.Id, isAdmin: true)).Id);
    }
}

/// <summary>The Stripe adapter against a stubbed HTTP handler: the request shapes, not a live account.</summary>
public class StripeGatewayTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public HttpRequestMessage? Request { get; private set; }

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        }
    }

    private static StripePaymentGateway Gateway(StubHandler handler, bool withKeys = true)
    {
        var options = new StripeOptions
        {
            SecretKey = withKeys ? "sk_test_example" : null,
            WebhookSecret = withKeys ? "whsec_example" : null,
        };

        return new StripePaymentGateway(new HttpClient(handler), Options.Create(options));
    }

    private const string SucceededIntent = """
    {"id":"pi_3Oexample","status":"succeeded","charges":{"data":[{"payment_method_details":{"card":{"brand":"visa","last4":"4242"}}}]}}
    """;

    private const string DeclinedIntent = """
    {"id":"pi_3Odeclined","status":"requires_payment_method","last_payment_error":{"code":"card_declined","message":"Your card was declined."}}
    """;

    [Fact]
    public async Task A_charge_posts_the_documented_form_with_the_idempotency_key()
    {
        var handler = new StubHandler(HttpStatusCode.OK, SucceededIntent);
        var gateway = Gateway(handler);

        var outcome = await gateway.ChargeAsync(new PaymentCharge(12.34m, "USD", "order-7", "pm_card_visa", "key-abc"));

        Assert.True(outcome.Succeeded);
        Assert.Equal("pi_3Oexample", outcome.ProviderReference);
        Assert.Equal("visa", outcome.CardBrand);
        Assert.Equal("4242", outcome.CardLast4);

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("https://api.stripe.com/v1/payment_intents", handler.Request.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.Request.Headers.Authorization!.Scheme);
        Assert.Equal("sk_test_example", handler.Request.Headers.Authorization.Parameter);
        Assert.Equal("key-abc", handler.Request.Headers.GetValues("Idempotency-Key").Single());

        var form = handler.RequestBody!;
        Assert.Contains("amount=1234", form);
        Assert.Contains("currency=usd", form);
        Assert.Contains("payment_method=pm_card_visa", form);
        Assert.Contains("confirm=true", form);
        Assert.Contains("metadata%5Border_id%5D=order-7", form);
    }

    [Fact]
    public async Task A_declined_card_is_reported_with_its_code_and_message()
    {
        var handler = new StubHandler(HttpStatusCode.PaymentRequired, DeclinedIntent);
        var gateway = Gateway(handler);

        var outcome = await gateway.ChargeAsync(new PaymentCharge(10m, "USD", "order-8", "pm_card_declined", "key-1"));

        Assert.False(outcome.Succeeded);
        Assert.Equal("card_declined", outcome.ErrorCode);
        Assert.Equal("Your card was declined.", outcome.ErrorMessage);
    }

    [Fact]
    public async Task A_card_that_needs_authentication_says_so()
    {
        var handler = new StubHandler(HttpStatusCode.PaymentRequired, """
        {"id":"pi_3Oauth","status":"requires_action"}
        """);
        var gateway = Gateway(handler);

        var outcome = await gateway.ChargeAsync(new PaymentCharge(10m, "USD", "order-9", "pm_card_3ds", "key-2"));

        Assert.False(outcome.Succeeded);
        Assert.True(outcome.RequiresAction);
        Assert.Equal("authentication_required", outcome.ErrorCode);
    }

    [Fact]
    public async Task A_refund_posts_the_payment_intent_and_the_amount_in_minor_units()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"id":"re_3Oexample","status":"succeeded"}""");
        var gateway = Gateway(handler);

        var outcome = await gateway.RefundAsync(new PaymentRefundRequest("pi_3Oexample", 5.50m, "USD", "key-refund"));

        Assert.True(outcome.Succeeded);
        Assert.Equal("re_3Oexample", outcome.ProviderReference);
        Assert.Equal("https://api.stripe.com/v1/refunds", handler.Request!.RequestUri!.ToString());
        Assert.Contains("payment_intent=pi_3Oexample", handler.RequestBody!);
        Assert.Contains("amount=550", handler.RequestBody!);
    }

    [Fact]
    public void A_stripe_webhook_is_accepted_only_with_a_fresh_matching_signature()
    {
        var gateway = Gateway(new StubHandler(HttpStatusCode.OK, "{}"));
        const string payload = """{"id":"evt_1","type":"payment_intent.succeeded","data":{"object":{"id":"pi_3Oexample"}}}""";

        var now = DateTimeOffset.UtcNow;
        var good = WebhookSignature.Sign(payload, "whsec_example", now);

        var parsed = gateway.ReadWebhook(payload, good, now);
        Assert.Equal("evt_1", parsed.EventId);
        Assert.Equal("pi_3Oexample", parsed.ProviderReference);

        Assert.Equal(400, Assert.Throws<ServiceException>(() => gateway.ReadWebhook(payload, "t=1,v1=nope", now)).StatusCode);

        var stale = WebhookSignature.Sign(payload, "whsec_example", now.AddHours(-2));
        Assert.Equal(400, Assert.Throws<ServiceException>(() => gateway.ReadWebhook(payload, stale, now)).StatusCode);
    }

    [Fact]
    public async Task Without_keys_the_stripe_gateway_refuses_to_charge()
    {
        var gateway = Gateway(new StubHandler(HttpStatusCode.OK, SucceededIntent), withKeys: false);

        var failure = await Assert.ThrowsAsync<ServiceException>(
            () => gateway.ChargeAsync(new PaymentCharge(10m, "USD", "order-1", "pm_card_visa", "key")));

        Assert.Equal(503, failure.StatusCode);
    }

    [Fact]
    public void Minor_units_are_rounded_the_way_a_card_network_expects()
    {
        Assert.Equal(1234, StripePaymentGateway.ToMinorUnits(12.34m));
        Assert.Equal(1000, StripePaymentGateway.ToMinorUnits(10m));
        Assert.Equal(1, StripePaymentGateway.ToMinorUnits(0.005m));
    }
}

/// <summary>The payment routes over real HTTP, including the anonymous webhook endpoint.</summary>
public class PaymentApiTests : IClassFixture<ApiFactory>
{
    private const string SandboxSecret = "sandbox_webhook_secret";

    private readonly ApiFactory _factory;

    public PaymentApiTests(ApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, OrderDto Order)> OrderAsync(string email)
    {
        var registered = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Passw0rd!", "Tester"));
        var auth = (await registered.Content.ReadFromJsonAsync<AuthResponse>())!;

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.Token);

        var page = await client.GetFromJsonAsync<PagedResult<Product>>("/api/products?search=keyboard");
        var product = Assert.Single(page!.Items);
        await client.PostAsJsonAsync("/api/cart/items", new CartItemRequest(product.Id, 1));

        var order = await (await client.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St")))
            .Content.ReadFromJsonAsync<OrderDto>();

        return (client, order!);
    }

    [Fact]
    public async Task The_payment_routes_run_the_whole_lifecycle_over_http()
    {
        var (client, order) = await OrderAsync("payapi1@test.local");

        var created = await client.PostAsJsonAsync("/api/payments/intents", new CreateIntentRequest(order.Id));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var intent = (await created.Content.ReadFromJsonAsync<PaymentIntentDto>())!;
        Assert.Equal(order.Total, intent.Amount);
        Assert.Equal("RequiresPayment", intent.Status);

        var declined = await client.PostAsJsonAsync(
            $"/api/payments/intents/{intent.Id}/confirm", new ConfirmIntentRequest(SandboxPaymentGateway.DeclinedToken));
        Assert.Equal(HttpStatusCode.PaymentRequired, declined.StatusCode);

        var confirm = new HttpRequestMessage(HttpMethod.Post, $"/api/payments/intents/{intent.Id}/confirm")
        {
            Content = JsonContent.Create(new ConfirmIntentRequest("tok_visa")),
        };
        confirm.Headers.Add("Idempotency-Key", "http-key-1");

        var paid = await client.SendAsync(confirm);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var paidIntent = (await paid.Content.ReadFromJsonAsync<PaymentIntentDto>())!;
        Assert.Equal("Succeeded", paidIntent.Status);

        var reread = await client.GetFromJsonAsync<PaymentIntentDto>($"/api/payments/intents/{intent.Id}");
        Assert.Equal("Succeeded", reread!.Status);

        var refunded = await (await client.PostAsJsonAsync(
                $"/api/payments/intents/{intent.Id}/refunds", new RefundRequest()))
            .Content.ReadFromJsonAsync<PaymentIntentDto>();
        Assert.Equal(order.Total, refunded!.RefundedAmount);
    }

    [Fact]
    public async Task The_webhook_is_refused_without_a_good_signature_and_accepted_with_one()
    {
        var anonymous = _factory.CreateClient();
        var payload = SandboxPaymentGateway.EventPayload("evt_http_1", "payment_intent.succeeded", "pi_unknown_reference");

        var unsigned = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/payments/Sandbox")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.SendAsync(unsigned)).StatusCode);

        var signed = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/payments/Sandbox")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        signed.Headers.Add("Stripe-Signature", WebhookSignature.Sign(payload, SandboxSecret, DateTimeOffset.UtcNow));
        Assert.Equal(HttpStatusCode.OK, (await anonymous.SendAsync(signed)).StatusCode);
    }

    [Fact]
    public async Task The_payment_routes_need_a_signed_in_customer()
    {
        var anonymous = _factory.CreateClient();

        var created = await anonymous.PostAsJsonAsync("/api/payments/intents", new CreateIntentRequest(1));
        Assert.Equal(HttpStatusCode.Unauthorized, created.StatusCode);

        var fetched = await anonymous.GetAsync("/api/payments/intents/pi_whatever");
        Assert.Equal(HttpStatusCode.Unauthorized, fetched.StatusCode);
    }
}
