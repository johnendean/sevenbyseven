using Anthropic;
using Anthropic.Core;
using Anthropic.Services;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SevenBySeven.Modules.Catalogue;
using SevenBySeven.Modules.Identification.Barcodes;
using SevenBySeven.Modules.Identification.Contracts;
using SevenBySeven.Modules.Identification.Discogs;
using SevenBySeven.Modules.Identification.Vision;
using SevenBySeven.Shared.Modularity;

namespace SevenBySeven.Modules.Identification;

/// <summary>
/// Turns a photograph into Match Candidates: barcode decode first, then vision
/// extraction, then a Discogs search on whatever was read. See docs/adr/0002.
/// Owns no tables and no pages. It holds the connection to Discogs, so it also
/// supplies the Catalogue's <see cref="ICatalogueSource"/>.
/// </summary>
public sealed class IdentificationModule : IModule
{
    public string Name => "Identification";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<IdentificationOptions>(configuration.GetSection(IdentificationOptions.SectionName));
        services.Configure<DiscogsOptions>(configuration.GetSection(DiscogsOptions.SectionName));

        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<IdentificationOptions>>().Value;

            // A bare client resolves credentials itself, from the environment or the
            // sign-in `ant auth login` stores, so only override when a key was configured.
            // The key goes in through ClientOptions so the constructor sees it and skips
            // that resolution: a stale ANTHROPIC_PROFILE would otherwise throw first.
            return options.HasApiKey
                ? new AnthropicClient(new ClientOptions { ApiKey = options.AnthropicApiKey })
                : new AnthropicClient();
        });

        // The sleeve reader wants only the message service, so hand it that rather than
        // the whole client — see ClaudeSleeveReader.
        services.AddSingleton<IMessageService>(
            provider => provider.GetRequiredService<AnthropicClient>().Messages);

        services.AddTransient<DiscogsRateLimitHandler>();

        // One configured client behind both contracts: searching for candidates, and
        // fetching a confirmed pressing in full. Two typed clients would mean two rate
        // limiters, and so twice the ceiling Discogs actually allows.
        services.AddHttpClient<DiscogsCatalogue>((provider, http) =>
            {
                var options = provider.GetRequiredService<IOptions<DiscogsOptions>>().Value;

                http.BaseAddress = options.BaseAddress;

                // Discogs rejects a generic user agent, but a misconfigured one must not
                // take the page down: ParseAdd throws on anything not a valid product token.
                if (!http.DefaultRequestHeaders.UserAgent.TryParseAdd(options.UserAgent))
                {
                    provider.GetRequiredService<ILogger<IdentificationModule>>()
                        .LogWarning(
                            "Discogs user agent '{UserAgent}' is not a valid HTTP product token; using the default.",
                            options.UserAgent);

                    http.DefaultRequestHeaders.UserAgent.ParseAdd(new DiscogsOptions().UserAgent);
                }

                if (options.IsConfigured)
                {
                    http.DefaultRequestHeaders.Add(
                        "Authorization", $"Discogs token={options.PersonalAccessToken}");
                }
            })
            .AddHttpMessageHandler<DiscogsRateLimitHandler>();

        services.AddScoped<IDiscogsCatalogue>(provider => provider.GetRequiredService<DiscogsCatalogue>());
        services.AddScoped<ICatalogueSource>(provider => provider.GetRequiredService<DiscogsCatalogue>());

        services.AddSingleton<IBarcodeScanner, ZXingBarcodeScanner>();
        services.AddScoped<ISleeveReader, ClaudeSleeveReader>();
        services.AddScoped<ISleeveIdentifier, SleeveIdentifier>();
        services.AddSingleton<IValidator<SearchAgainRequest>, SearchAgainRequestValidator>();
    }

    public void ConfigureModel(ModelBuilder modelBuilder)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        IdentificationEndpoints.Map(endpoints);
}
