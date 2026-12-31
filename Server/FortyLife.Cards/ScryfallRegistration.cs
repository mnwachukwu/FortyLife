using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace FortyLife.Cards;

public sealed class ScryfallOptions
{
    public const string Section = "Scryfall";

    public string BaseAddress { get; init; } = "https://api.scryfall.com/";

    /// <summary>⚠ Scryfall answers 403 without this, which reads as the API being down.</summary>
    public string UserAgent { get; init; } = "FortyLife/1.0 (+https://forty.life)";

    /// <summary>Scryfall asks for 50-100ms between requests and no more than 10 a second.</summary>
    public int RequestsPerSecond { get; init; } = 8;

    public int Burst { get; init; } = 3;

    public int QueueLimit { get; init; } = 256;
}

/// <summary>Paces requests without blocking a thread, which <c>Thread.Sleep(200)</c> did.</summary>
internal sealed class RateLimitingHandler(RateLimiter limiter) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using var lease = await limiter.AcquireAsync(1, cancellationToken);

        if (!lease.IsAcquired)
        {
            throw new ScryfallException("Too many Scryfall requests are already queued.");
        }

        return await base.SendAsync(request, cancellationToken);
    }
}

public static class ScryfallRegistration
{
    public static IServiceCollection AddScryfall(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ScryfallOptions>()
            .Bind(configuration.GetSection(ScryfallOptions.Section))
            .ValidateOnStart();

        services.AddSingleton<RateLimiter>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<ScryfallOptions>>().Value;

            return new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                TokenLimit = options.Burst,
                TokensPerPeriod = options.RequestsPerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = options.QueueLimit,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true,
            });
        });

        services.AddTransient<RateLimitingHandler>();

        services.AddHttpClient<ScryfallClient>((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<ScryfallOptions>>().Value;

                client.BaseAddress = new Uri(options.BaseAddress);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            // Retry and circuit breaker first, so the limiter below sits closer to the network and
            // every retry is paced as well as the first attempt.
            .AddStandardResilienceHandler()
            .Services
            .AddHttpClient<ScryfallClient>()
            .AddHttpMessageHandler<RateLimitingHandler>();

        services.AddScoped<ScryfallCardSource>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICardSource>(provider => provider.GetRequiredService<ScryfallCardSource>());

        return services;
    }

    /// <summary>
    /// Puts memory and <see cref="ICardStore"/> in front of Scryfall. Register the store separately;
    /// without one, <see cref="NullCardStore"/> leaves only the memory layer.
    /// </summary>
    public static IServiceCollection AddCardCache(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<CardCacheOptions>()
            .Bind(configuration.GetSection(CardCacheOptions.Section))
            .ValidateOnStart();

        // Its own cache, not the application's: a size limit throws for any entry that omits a size,
        // so it must not be imposed on other callers.
        services.AddKeyedSingleton<IMemoryCache>(CardCacheKey, (provider, _) =>
            new MemoryCache(new MemoryCacheOptions
            {
                SizeLimit = provider.GetRequiredService<IOptions<CardCacheOptions>>().Value.MemoryCardLimit,
            }));

        services.TryAddScoped<ICardStore, NullCardStore>();

        services.AddScoped<ICardSource>(provider => new CachingCardSource(
            provider.GetRequiredService<ScryfallCardSource>(),
            provider.GetRequiredService<ICardStore>(),
            provider.GetRequiredKeyedService<IMemoryCache>(CardCacheKey),
            provider.GetRequiredService<IOptions<CardCacheOptions>>(),
            provider.GetRequiredService<TimeProvider>()));

        return services;
    }

    public const string CardCacheKey = "fortylife.cards";

    public const string PriceCacheKey = "fortylife.prices";

    /// <summary>
    /// Prices by product id, cached in memory. Without keys the API still starts and pricing answers
    /// 503, because TCGplayer is no longer issuing new API access and a key may never arrive.
    /// </summary>
    public static IServiceCollection AddTcgPlayer(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<TcgPlayerOptions>()
            .Bind(configuration.GetSection(TcgPlayerOptions.Section))
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        var options = configuration.GetSection(TcgPlayerOptions.Section).Get<TcgPlayerOptions>()
            ?? new TcgPlayerOptions();

        if (!options.IsConfigured)
        {
            services.AddSingleton<IPriceSource, UnconfiguredPriceSource>();

            return services;
        }

        services.AddKeyedSingleton<IMemoryCache>(PriceCacheKey, (_, _) =>
            new MemoryCache(new MemoryCacheOptions { SizeLimit = 20000 }));

        services.AddHttpClient(TcgPlayerTokenProvider.HttpClientName, (provider, client) =>
            client.BaseAddress = new Uri(
                provider.GetRequiredService<IOptions<TcgPlayerOptions>>().Value.BaseAddress));

        // ⚠ Singleton: the token is instance state, and a typed client would be transient.
        services.AddSingleton<TcgPlayerTokenProvider>();
        services.AddTransient<TcgPlayerAuthHandler>();

        services.AddSingleton(new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = options.Burst,
            TokensPerPeriod = options.RequestsPerSecond,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 256,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        }));

        services.AddHttpClient<TcgPlayerClient>((provider, client) =>
            {
                var current = provider.GetRequiredService<IOptions<TcgPlayerOptions>>().Value;

                client.BaseAddress = new Uri(current.BaseAddress);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            // Outermost first: retries happen above the token, and every attempt is paced.
            .AddStandardResilienceHandler()
            .Services
            .AddHttpClient<TcgPlayerClient>()
            .AddHttpMessageHandler<TcgPlayerAuthHandler>()
            .AddHttpMessageHandler(provider => new RateLimitingHandler(
                provider.GetRequiredService<TokenBucketRateLimiter>()));

        services.AddScoped<IPriceSource>(provider => new CachingPriceSource(
            provider.GetRequiredService<TcgPlayerClient>(),
            provider.GetRequiredKeyedService<IMemoryCache>(PriceCacheKey),
            provider.GetRequiredService<IOptions<TcgPlayerOptions>>(),
            provider.GetRequiredService<TimeProvider>()));

        return services;
    }
}
