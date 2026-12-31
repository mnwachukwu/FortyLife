using System.Net;
using Shouldly;

namespace FortyLife.Cards.Tests;

public sealed class TcgPlayerClientTests
{
    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    private const string TwoPrices = """
    {
      "success": true,
      "errors": [],
      "results": [
        {"productId":1042,"lowPrice":1200.0,"midPrice":1800.0,"highPrice":4000.0,"marketPrice":1950.5,"directLowPrice":null,"subTypeName":"Normal"},
        {"productId":1042,"lowPrice":null,"midPrice":null,"highPrice":null,"marketPrice":null,"directLowPrice":null,"subTypeName":"Foil"}
      ]
    }
    """;

    private const string NoPrices = """{"success":true,"results":[]}""";

    [Test]
    public async Task Reads_every_price_line_for_a_product()
    {
        var fake = new FakeTcgPlayer().ReturnsOk(TwoPrices);

        var lookup = await fake.BareClient().GetPricesAsync([1042], Ct);

        lookup.Prices.Count.ShouldBe(2);
        lookup.Unpriced.ShouldBeEmpty();

        var normal = lookup.Prices.Single(p => p.SubType == "Normal");
        normal.Market.ShouldBe(1950.5m);
        normal.Low.ShouldBe(1200.0m);
        normal.DirectLow.ShouldBeNull();
    }

    [Test]
    public async Task Asks_for_every_id_in_one_request()
    {
        var fake = new FakeTcgPlayer().ReturnsOk(NoPrices);

        await fake.BareClient().GetPricesAsync([3, 1, 2], Ct);

        fake.PriceRequests.Count.ShouldBe(1);
        fake.PriceRequests[0].RequestUri!.ToString().ShouldContain("pricing/product/3,1,2");
    }

    [Test]
    public async Task Splits_a_long_list_into_batches()
    {
        var fake = new FakeTcgPlayer();
        fake.Options = new TcgPlayerOptions
        {
            PublicKey = "public",
            PrivateKey = "private",
            MaxProductsPerRequest = 2,
        };
        fake.ReturnsOk(NoPrices).ReturnsOk(NoPrices).ReturnsOk(NoPrices);

        await fake.BareClient().GetPricesAsync([1, 2, 3, 4, 5], Ct);

        fake.PriceRequests.Count.ShouldBe(3);
    }

    [Test]
    public async Task Reports_an_id_that_came_back_without_a_price()
    {
        var fake = new FakeTcgPlayer().ReturnsOk(TwoPrices);

        var lookup = await fake.BareClient().GetPricesAsync([1042, 99999], Ct);

        lookup.Unpriced.ShouldBe([99999]);
    }

    [Test]
    public async Task Treats_an_unknown_product_as_an_answer_not_a_failure()
    {
        var fake = new FakeTcgPlayer()
            .Returns(HttpStatusCode.NotFound, """{"success":false,"errors":["No products found."]}""");

        var lookup = await fake.BareClient().GetPricesAsync([404404], Ct);

        lookup.Prices.ShouldBeEmpty();
        lookup.Unpriced.ShouldBe([404404]);
    }

    [Test]
    public async Task Keeps_the_priced_half_of_a_partial_success()
    {
        var fake = new FakeTcgPlayer().Returns(HttpStatusCode.MultiStatus, """
        {
          "success": true,
          "errors": ["Product 7 not found"],
          "results": [{"productId":1042,"marketPrice":10.0,"subTypeName":"Normal"}]
        }
        """);

        var lookup = await fake.BareClient().GetPricesAsync([1042, 7], Ct);

        lookup.Prices.Single().TcgPlayerId.ShouldBe(1042);
        lookup.Unpriced.ShouldBe([7]);
    }

    [Test]
    public async Task Raises_a_refusal()
    {
        var fake = new FakeTcgPlayer().Returns(HttpStatusCode.ServiceUnavailable, "down for maintenance");

        var error = await Should.ThrowAsync<TcgPlayerException>(
            () => fake.BareClient().GetPricesAsync([1], Ct));

        error.Status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        error.NotConfigured.ShouldBeFalse();
    }

    [Test]
    public async Task Asks_nothing_for_an_id_list_with_nothing_usable_in_it()
    {
        var fake = new FakeTcgPlayer();

        var lookup = await fake.BareClient().GetPricesAsync([0, -1], Ct);

        lookup.Prices.ShouldBeEmpty();
        fake.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Sends_the_bearer_token_it_was_given()
    {
        var fake = new FakeTcgPlayer().ReturnsToken().ReturnsOk(NoPrices);

        await fake.Client().GetPricesAsync([1], Ct);

        var priced = fake.PriceRequests.Single();
        priced.Headers.Authorization!.Scheme.ShouldBe("bearer");
        priced.Headers.Authorization.Parameter.ShouldBe("tok");
    }

    [Test]
    public async Task Asks_for_a_token_once_and_reuses_it()
    {
        var fake = new FakeTcgPlayer().ReturnsToken().ReturnsOk(NoPrices).ReturnsOk(NoPrices);

        var client = fake.Client();
        await client.GetPricesAsync([1], Ct);
        await client.GetPricesAsync([2], Ct);

        fake.TokenRequests.ShouldBe(1);
    }

    [Test]
    public async Task Renews_a_token_that_is_about_to_expire()
    {
        var fake = new FakeTcgPlayer()
            .ReturnsToken(expiresIn: 600)
            .ReturnsOk(NoPrices)
            .ReturnsToken(expiresIn: 600)
            .ReturnsOk(NoPrices);

        var client = fake.Client();
        await client.GetPricesAsync([1], Ct);

        // Nine minutes into a ten-minute token: inside the five-minute refresh window.
        fake.Time.Advance(TimeSpan.FromMinutes(9));

        await client.GetPricesAsync([2], Ct);

        fake.TokenRequests.ShouldBe(2);
    }

    [Test]
    public async Task Reports_refused_credentials_without_echoing_them()
    {
        var fake = new FakeTcgPlayer()
            .Returns(HttpStatusCode.BadRequest, """{"error":"invalid_client","client_secret":"private"}""");

        var error = await Should.ThrowAsync<TcgPlayerException>(() => fake.Tokens().GetAsync(Ct));

        error.Message.ShouldNotContain("private");
        error.Status.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Sends_the_client_credentials_grant()
    {
        var fake = new FakeTcgPlayer().ReturnsToken();

        await fake.Tokens().GetAsync(Ct);

        fake.Bodies[0].ShouldContain("grant_type=client_credentials");
        fake.Bodies[0].ShouldContain("client_id=public");
    }

    [Test]
    public async Task Says_so_when_no_keys_are_configured()
    {
        var error = await Should.ThrowAsync<TcgPlayerException>(
            () => new UnconfiguredPriceSource().GetPricesAsync([1], Ct));

        error.NotConfigured.ShouldBeTrue();
    }

    [Test]
    public void Knows_whether_it_is_configured()
    {
        new TcgPlayerOptions().IsConfigured.ShouldBeFalse();
        new TcgPlayerOptions { PublicKey = "a" }.IsConfigured.ShouldBeFalse();
        new TcgPlayerOptions { PublicKey = " ", PrivateKey = "b" }.IsConfigured.ShouldBeFalse();
        new TcgPlayerOptions { PublicKey = "a", PrivateKey = "b" }.IsConfigured.ShouldBeTrue();
    }
}
