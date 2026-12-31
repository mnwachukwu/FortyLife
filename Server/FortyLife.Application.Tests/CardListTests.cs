using System.Globalization;
using FortyLife.Application;
using Shouldly;

namespace FortyLife.Application.Tests;

public sealed class CardListTests
{
    [Test]
    public void Reads_every_part_of_a_line()
    {
        var result = CardList.Parse("4x Lightning Bolt (LEA) *F* *CMDR*");

        result.Errors.ShouldBeEmpty();
        var entry = result.Entries.ShouldHaveSingleItem();
        entry.Count.ShouldBe(4);
        entry.Name.ShouldBe("Lightning Bolt");
        entry.SetCode.ShouldBe("LEA");
        entry.Foil.ShouldBeTrue();
        entry.IsCommander.ShouldBeTrue();
    }

    [Test]
    public void Defaults_a_missing_count_to_one_and_a_missing_set_to_null()
    {
        var entry = CardList.Parse("Island").Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(1);
        entry.SetCode.ShouldBeNull();
        entry.Foil.ShouldBeFalse();
        entry.IsCommander.ShouldBeFalse();
    }

    [TestCase("4x")]
    [TestCase("4X")]
    [TestCase("4*")]
    public void Accepts_every_spelling_of_a_count(string prefix)
    {
        CardList.Parse($"{prefix} Island").Entries.ShouldHaveSingleItem().Count.ShouldBe(4);
    }

    [TestCase("4")]
    [TestCase("12")]
    public void Accepts_a_bare_count(string prefix)
    {
        // What MTG Arena and MTGO deck exports write, so it is the most likely thing to be pasted.
        var entry = CardList.Parse($"{prefix} Lightning Bolt").Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(int.Parse(prefix, CultureInfo.InvariantCulture));
        entry.Name.ShouldBe("Lightning Bolt");
    }

    [Test]
    public void A_bare_count_carries_the_other_reading_of_the_line()
    {
        // ⚠ The parser cannot settle this: eleven real cards begin with a digit. It offers both
        // readings and the caller, which has a card source, asks which one is a card.
        var entry = CardList.Parse("1996 World Champion").Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(1996);
        entry.Name.ShouldBe("World Champion");
        entry.NameIfCountIsPartOfIt.ShouldBe("1996 World Champion");
    }

    [Test]
    public void An_unambiguous_line_offers_no_second_reading()
    {
        CardList.Parse("4x Island").Entries.ShouldHaveSingleItem()
            .NameIfCountIsPartOfIt.ShouldBeNull();
        CardList.Parse("Island").Entries.ShouldHaveSingleItem()
            .NameIfCountIsPartOfIt.ShouldBeNull();
    }

    [TestCase("17-Year Cicadas")]
    [TestCase("70,000 Light-Years from Home")]
    public void A_name_whose_first_token_is_not_a_plain_integer_is_never_a_count(string name)
    {
        // Both are real cards, and NumberStyles.None is what keeps them whole: a hyphen and a
        // thousands separator each fail an integer parse.
        var entry = CardList.Parse(name).Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(1);
        entry.Name.ShouldBe(name);
        entry.NameIfCountIsPartOfIt.ShouldBeNull();
    }

    [Test]
    public void A_bare_number_alone_is_a_name_rather_than_a_count()
    {
        // Nothing follows it, so reading it as a count would leave no name at all.
        var entry = CardList.Parse("1996").Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(1);
        entry.Name.ShouldBe("1996");
    }

    [TestCase("0 Island")]
    [TestCase("0x Island")]
    public void A_count_of_zero_is_refused_in_either_spelling(string line)
    {
        var result = CardList.Parse(line);

        result.Entries.ShouldBeEmpty();
        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("A count has to be one or more.");
    }

    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\r")]
    public void Splits_on_any_line_ending(string newline)
    {
        // The reason this is a test: splitting on Environment.NewLine alone made a list posted from
        // a browser, which sends \n, parse as one line.
        var raw = string.Join(newline, "4x Island", "2x Mountain", "Black Lotus");

        var result = CardList.Parse(raw);

        result.Errors.ShouldBeEmpty();
        result.Entries.Select(e => e.Name).ShouldBe(["Island", "Mountain", "Black Lotus"]);
    }

    [Test]
    public void Keeps_a_count_that_reappears_in_the_name()
    {
        // Replacing the count token by text rather than by position stripped every occurrence.
        var entry = CardList.Parse("2x Fire // Ice 2x").Entries.ShouldHaveSingleItem();

        entry.Count.ShouldBe(2);
        entry.Name.ShouldBe("Fire // Ice 2x");
    }

    [Test]
    public void Reads_a_double_faced_name()
    {
        CardList.Parse("Fire // Ice").Entries.ShouldHaveSingleItem().Name.ShouldBe("Fire // Ice");
    }

    [Test]
    public void Ignores_blank_lines_and_surrounding_space()
    {
        var result = CardList.Parse("\n  4x Island  \n\n\n2x Mountain\n");

        result.Entries.Count.ShouldBe(2);
        result.Entries[0].Name.ShouldBe("Island");
    }

    [Test]
    public void Reports_the_line_a_problem_is_on()
    {
        var result = CardList.Parse("4x Island\n0x Mountain\nBlack Lotus");

        result.Entries.Count.ShouldBe(2);
        var error = result.Errors.ShouldHaveSingleItem();
        error.Line.ShouldBe(2);
        error.Text.ShouldBe("0x Mountain");
    }

    [Test]
    public void Treats_a_lone_marker_as_a_missing_name()
    {
        CardList.Parse("*F*").Errors.ShouldHaveSingleItem().Message.ShouldBe("No card name on this line.");
    }

    [Test]
    public void An_empty_list_is_not_an_error()
    {
        var result = CardList.Parse("   \n\n  ");

        result.Entries.ShouldBeEmpty();
        result.Errors.ShouldBeEmpty();
    }

    [Test]
    public void Round_trips_through_format_and_parse()
    {
        const string raw = "4x Lightning Bolt (LEA) *F* *CMDR*\n1x Island\n2x Fire // Ice (APC)\n";

        var once = CardList.Parse(raw);
        var again = CardList.Parse(CardList.Format(once.Entries));

        again.Errors.ShouldBeEmpty();
        again.Entries.ShouldBe(once.Entries);
    }

    [Test]
    public void Formats_with_newlines_that_do_not_depend_on_the_host()
    {
        var text = CardList.Format([new CardListEntry(1, "Island", null, false, false)]);

        text.ShouldBe("1x Island\n");
    }
}
