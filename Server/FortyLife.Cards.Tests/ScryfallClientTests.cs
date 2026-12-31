using System.Net;
using Shouldly;

namespace FortyLife.Cards.Tests;

public sealed class ScryfallClientTests
{
    private const string IslandJson = """
        {
          "id": "e9d5aee0-5963-41db-a22b-cfea40a967a3",
          "name": "Island",
          "set": "lea",
          "set_name": "Limited Edition Alpha",
          "collector_number": "294",
          "rarity": "common",
          "mana_cost": "",
          "cmc": 0.0,
          "type_line": "Basic Land — Island",
          "oracle_text": "({T}: Add {U}.)",
          "colors": [],
          "color_identity": ["U"],
          "legalities": { "commander": "legal", "standard": "not_legal" },
          "image_uris": { "small": "https://img/small.jpg", "art_crop": "https://img/art_crop.jpg" },
          "tcgplayer_id": 1234,
          "released_at": "1993-08-05"
        }
        """;

    /// <summary>One page holding the card above, which is the shape a search answers with.</summary>
    private const string SearchJson = """
        {
          "object": "list",
          "total_cards": 1,
          "has_more": false,
          "data": [
            {
              "id": "e9d5aee0-5963-41db-a22b-cfea40a967a3",
              "name": "Island",
              "set": "lea",
              "set_name": "Limited Edition Alpha",
              "collector_number": "294",
              "rarity": "common",
              "mana_cost": "",
              "cmc": 0.0,
              "type_line": "Basic Land — Island",
              "oracle_text": "({T}: Add {U}.)",
              "colors": [],
              "color_identity": ["U"],
              "legalities": { "commander": "legal" },
              "image_uris": { "small": "https://img/small.jpg" },
              "released_at": "1993-08-05"
            }
          ]
        }
        """;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [Test]
    public async Task Binds_snake_case_without_stripping_underscores()
    {
        var fake = new FakeScryfall().ReturnsOk(IslandJson);

        var card = await fake.Client().GetByNameAsync("Island", "lea", Ct);

        card.SetName.ShouldBe("Limited Edition Alpha");
        card.CollectorNumber.ShouldBe("294");
        card.TcgPlayerId.ShouldBe(1234);
        card.Images!.ArtCrop.ShouldBe("https://img/art_crop.jpg");

        // An underscore inside a value, which a payload-wide underscore strip would corrupt.
        card.Legalities["standard"].ShouldBe("not_legal");
    }

    [Test]
    public async Task Sends_the_headers_Scryfall_requires()
    {
        var fake = new FakeScryfall().ReturnsOk(IslandJson);

        await fake.Client().GetByNameAsync("Island", "lea", Ct);

        var request = fake.Requests.ShouldHaveSingleItem();
        request.Headers.UserAgent.ToString().ShouldContain("FortyLife");
        request.Headers.Accept.ToString().ShouldContain("application/json");
    }

    [Test]
    public async Task A_sort_reaches_Scryfalls_order_parameter()
    {
        var fake = new FakeScryfall().ReturnsOk(SearchJson);

        await fake.Client().SearchAsync("set:dsk", 1, "rarity", Ct);

        var url = fake.Requests.ShouldHaveSingleItem().RequestUri!.ToString();

        url.ShouldContain("order=rarity");
        // ⚠ No dir: Scryfall's own direction per sort is what the old site wanted, rarity included.
        url.ShouldNotContain("dir=");
    }

    [Test]
    public async Task No_sort_sends_no_order_parameter()
    {
        var fake = new FakeScryfall().ReturnsOk(SearchJson);

        await fake.Client().SearchAsync("set:dsk", 1, null, Ct);

        fake.Requests.ShouldHaveSingleItem().RequestUri!.ToString().ShouldNotContain("order=");
    }

    [Test]
    public async Task A_client_with_no_user_agent_sends_none()
    {
        // HttpClient adds no User-Agent of its own, so the header comes from the registration and
        // ScryfallRegistrationTests is what proves it is set.
        var fake = new FakeScryfall().ReturnsOk(IslandJson);

        await fake.BareClient().GetByNameAsync("Island", "lea", Ct);

        fake.Requests.ShouldHaveSingleItem().Headers.UserAgent.ShouldBeEmpty();
    }

    [Test]
    public async Task A_refusal_is_raised_with_the_reason_Scryfall_gave()
    {
        // Scryfall's own body, measured 30 Dec 2026 by sending no User-Agent.
        var fake = new FakeScryfall().Returns(
            HttpStatusCode.BadRequest,
            """
            {
              "object": "error",
              "code": "bad_request",
              "status": 400,
              "details": "You submitted an invalid request. HTTP requests to api.scryfall.com must contain a User-Agent and Accept header. More info: https://scryfall.com/docs/api"
            }
            """);

        var ex = await Should.ThrowAsync<ScryfallException>(
            () => fake.Client().GetByNameAsync("Island", null, Ct));

        ex.Status.ShouldBe(HttpStatusCode.BadRequest);
        ex.Message.ShouldContain("must contain a User-Agent and Accept header");
        ex.NotFound.ShouldBeFalse();
    }

    [Test]
    public async Task A_refusal_with_an_unreadable_body_still_raises()
    {
        var fake = new FakeScryfall().Returns(HttpStatusCode.BadGateway, "<html>nginx</html>");

        var ex = await Should.ThrowAsync<ScryfallException>(
            () => fake.Client().GetByNameAsync("Island", null, Ct));

        ex.Status.ShouldBe(HttpStatusCode.BadGateway);
    }

    [Test]
    public async Task A_missing_card_is_marked_not_found_rather_than_refused()
    {
        var fake = new FakeScryfall().Returns(
            HttpStatusCode.NotFound,
            """{ "status": 404, "code": "not_found", "details": "No card found." }""");

        var ex = await Should.ThrowAsync<ScryfallException>(
            () => fake.Client().GetByNameAsync("Blak Lotus", null, Ct));

        ex.NotFound.ShouldBeTrue();
    }

    [Test]
    public async Task A_search_matching_nothing_is_an_empty_page_rather_than_an_error()
    {
        var fake = new FakeScryfall().Returns(
            HttpStatusCode.NotFound,
            """{ "status": 404, "code": "not_found", "details": "No cards found." }""");

        var page = await fake.Client().SearchAsync("name:zzzz", 1, null, Ct);

        page.Cards.ShouldBeEmpty();
        page.TotalCards.ShouldBe(0);
        page.HasMore.ShouldBeFalse();
    }

    [TestCase("Fire // Ice")]
    [TestCase("Lim-Dûl's Vault")]
    [TestCase("Jötun Grunt")]
    [TestCase("Ætherling")]
    public async Task Encodes_a_name_that_would_break_a_query_string(string name)
    {
        var fake = new FakeScryfall().ReturnsOk(IslandJson);

        await fake.Client().GetByNameAsync(name, null, Ct);

        var uri = fake.Requests.ShouldHaveSingleItem().RequestUri!;
        uri.Query.ShouldNotContain(" ");
        Uri.UnescapeDataString(uri.Query).ShouldContain(name);
    }

    [Test]
    public async Task Looks_many_cards_up_in_one_request_and_reports_what_was_missing()
    {
        var fake = new FakeScryfall().ReturnsOk($$"""
            { "data": [{{IslandJson}}], "not_found": [{ "name": "Blak Lotus" }] }
            """);

        var (found, missing) = await fake.Client().GetManyAsync(
            [new CardIdentifier("Island", "lea"), new CardIdentifier("Blak Lotus", null)],
            Ct);

        fake.Requests.ShouldHaveSingleItem().Method.ShouldBe(HttpMethod.Post);
        found.ShouldHaveSingleItem().Name.ShouldBe("Island");
        missing.ShouldHaveSingleItem().Name.ShouldBe("Blak Lotus");
    }

    [Test]
    public void Refuses_more_identifiers_than_Scryfall_accepts()
    {
        var fake = new FakeScryfall();
        var tooMany = Enumerable.Range(0, ScryfallClient.MaxIdentifiersPerRequest + 1)
            .Select(i => new CardIdentifier($"Card {i}", null))
            .ToList();

        Should.Throw<ArgumentException>(() => fake.Client().GetManyAsync(tooMany, Ct));
    }

    [Test]
    public async Task Omits_the_set_from_an_identifier_that_has_none()
    {
        var fake = new FakeScryfall().ReturnsOk("""{ "data": [], "not_found": [] }""");

        await fake.Client().GetManyAsync([new CardIdentifier("Island", null)], Ct);

        var body = fake.Bodies.ShouldHaveSingleItem();
        body.ShouldContain("Island");
        body.ShouldNotContain("\"set\"");
    }

    [Test]
    public async Task Reads_a_double_faced_card_as_faces()
    {
        var fake = new FakeScryfall().ReturnsOk("""
            {
              "id": "a", "name": "Fire // Ice", "set": "apc", "set_name": "Apocalypse",
              "collector_number": "128", "rarity": "uncommon", "cmc": 2.0,
              "type_line": "Instant // Instant", "colors": ["R", "U"], "color_identity": ["R", "U"],
              "card_faces": [
                { "name": "Fire", "mana_cost": "{1}{R}", "type_line": "Instant", "oracle_text": "deals 2 damage", "colors": ["R"] },
                { "name": "Ice", "mana_cost": "{1}{U}", "type_line": "Instant", "oracle_text": "Tap target permanent.", "colors": ["U"] }
              ]
            }
            """);

        var card = await fake.Client().GetByNameAsync("Fire // Ice", "apc", Ct);

        card.IsDoubleFaced.ShouldBeTrue();
        card.Faces.Select(f => f.Name).ShouldBe(["Fire", "Ice"]);
        card.Faces[1].ManaCost.ShouldBe("{1}{U}");
    }

    [Test]
    public async Task Fills_absent_fields_rather_than_returning_null()
    {
        var fake = new FakeScryfall().ReturnsOk("""
            { "id": "a", "name": "Nothing", "set": "x", "set_name": "X", "collector_number": "1",
              "rarity": "common", "type_line": "Land", "cmc": 0.0 }
            """);

        var card = await fake.Client().GetByNameAsync("Nothing", null, Ct);

        card.ManaCost.ShouldBe("");
        card.OracleText.ShouldBe("");
        card.Colors.ShouldBeEmpty();
        card.Legalities.ShouldBeEmpty();
        card.Faces.ShouldBeEmpty();
        card.Images.ShouldBeNull();
        card.TcgPlayerId.ShouldBeNull();
    }
}
