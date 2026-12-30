using System.Net;
using System.Text;
using Shouldly;

namespace FortyLife.Cards.Tests;

/// <summary>Card names and Scryfall's messages carry non-ASCII, so a wrong decode corrupts both.</summary>
public sealed class EncodingTests
{
    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [Test]
    public async Task Reads_a_refusal_containing_curly_quotes()
    {
        var fake = new FakeScryfall().Returns(
            HttpStatusCode.NotFound,
            "{ \"status\": 404, \"code\": \"not_found\", \"details\": \"No cards found matching \u201cBlak Lotuss\u201d\" }");

        var ex = await Should.ThrowAsync<ScryfallException>(
            () => fake.Client().GetByNameAsync("Blak Lotuss", null, Ct));

        ex.Message.ShouldContain("\u201cBlak Lotuss\u201d");
        ex.Message.ShouldNotContain("\u00e2");
    }

    [Test]
    public async Task Reads_a_card_name_with_an_accent()
    {
        var fake = new FakeScryfall().ReturnsOk(
            "{ \"id\": \"a\", \"name\": \"Lim-D\u00fbl's Vault\", \"set\": \"ice\", \"set_name\": \"Ice Age\", " +
            "\"collector_number\": \"1\", \"rarity\": \"rare\", \"type_line\": \"Instant\", \"cmc\": 2.0 }");

        var card = await fake.Client().GetByNameAsync("Lim-D\u00fbl's Vault", null, Ct);

        card.Name.ShouldBe("Lim-D\u00fbl's Vault");
    }

    [Test]
    public async Task Reads_a_body_whose_content_type_declares_no_charset()
    {
        // System.Text.Json assumes UTF-8 when the response does not say; a CP1252 fallback would
        // turn every multi-byte sequence into mojibake.
        var fake = new NoCharsetScryfall();

        var card = await fake.Client().GetByNameAsync("\u00c6therling", null, Ct);

        card.Name.ShouldBe("\u00c6therling");
    }

    private sealed class NoCharsetScryfall : FakeScryfall
    {
        public NoCharsetScryfall() => ReturnsOk("");

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var json = "{ \"id\": \"a\", \"name\": \"\u00c6therling\", \"set\": \"dgm\", \"set_name\": \"Dragon's Maze\", " +
                "\"collector_number\": \"1\", \"rarity\": \"mythic\", \"type_line\": \"Creature\", \"cmc\": 5.0 }";

            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(json));
            content.Headers.ContentType = new("application/json");

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
