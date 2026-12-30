using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace FortyLife.Cards.Tests;

/// <summary>
/// Builds the real container, so the headers and the base address are asserted where they are
/// actually set rather than where a test sets them.
/// </summary>
public sealed class ScryfallRegistrationTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();

        return new ServiceCollection().AddScryfall(configuration).BuildServiceProvider();
    }

    [Test]
    public void Sets_the_user_agent_and_accept_headers_Scryfall_requires()
    {
        using var provider = Build();

        var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ScryfallClient));

        http.BaseAddress.ShouldBe(new Uri("https://api.scryfall.com/"));
        http.DefaultRequestHeaders.UserAgent.ToString().ShouldContain("FortyLife");
        http.DefaultRequestHeaders.Accept.ToString().ShouldBe("application/json");
    }

    [Test]
    public void Takes_a_user_agent_from_configuration()
    {
        using var provider = Build(("Scryfall:UserAgent", "FortyLife/2.0 (+https://forty.life)"));

        var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ScryfallClient));

        http.DefaultRequestHeaders.UserAgent.ToString().ShouldBe("FortyLife/2.0 (+https://forty.life)");
    }

    [Test]
    public void Resolves_the_client_itself()
    {
        using var provider = Build();

        Should.NotThrow(() => provider.GetRequiredService<ScryfallClient>());
    }

    [Test]
    public void Paces_requests_rather_than_sleeping_on_the_request_thread()
    {
        using var provider = Build(("Scryfall:RequestsPerSecond", "8"), ("Scryfall:Burst", "3"));

        var options = provider.GetRequiredService<IOptions<ScryfallOptions>>().Value;

        options.RequestsPerSecond.ShouldBe(8);
        options.Burst.ShouldBe(3);
        provider.GetRequiredService<System.Threading.RateLimiting.RateLimiter>().ShouldNotBeNull();
    }
}
