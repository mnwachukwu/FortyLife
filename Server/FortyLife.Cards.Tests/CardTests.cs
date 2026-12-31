using Shouldly;

namespace FortyLife.Cards.Tests;

public sealed class CardTests
{
    [Test]
    public void A_printing_with_a_product_links_to_its_bare_product_page()
    {
        Printing(tcgPlayerId: 1042).PurchaseUri.ShouldBe("https://www.tcgplayer.com/product/1042");
    }

    [Test]
    public void A_printing_with_no_product_has_no_link()
    {
        // Black Lotus in Vintage Masters: an online-only set has no TCGplayer product. Scryfall
        // answers with a name search here, which lands on a different printing.
        Printing(tcgPlayerId: null).PurchaseUri.ShouldBeNull();
    }

    [Test]
    public void The_link_carries_no_affiliate_or_tracking_parameters()
    {
        var uri = new Uri(Printing(tcgPlayerId: 1042).PurchaseUri!);

        uri.Host.ShouldBe("www.tcgplayer.com");
        uri.Query.ShouldBeEmpty();
    }

    [Test]
    public void Two_printings_of_one_card_link_to_different_products()
    {
        Printing(tcgPlayerId: 1042).PurchaseUri
            .ShouldNotBe(Printing(tcgPlayerId: 91381).PurchaseUri);
    }

    private static Card Printing(int? tcgPlayerId) => new(
        "fefbf149-f988-4f8b-9f53-56f5878116a6",
        "Black Lotus",
        "lea",
        "Limited Edition Alpha",
        "232",
        "rare",
        "{0}",
        0,
        "Artifact",
        "",
        [],
        [],
        new Dictionary<string, string>(),
        [],
        null,
        tcgPlayerId,
        null,
        "",
        null,
        null,
        null,
        "Christopher Rush",
        // Black Lotus is the reserved list's most famous entry.
        true);
}
