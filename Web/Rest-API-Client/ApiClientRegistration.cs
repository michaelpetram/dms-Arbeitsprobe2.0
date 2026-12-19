// One call in the Blazor project's Program.cs registers everything the frontend needs to talk to the API:
//
//   builder.Services.AddRazorComponents().AddInteractiveServerComponents();
//   builder.Services.AddDmsApi(builder.Configuration, builder.Environment);   // AFTER AddRazorComponents,
//                                                                             // so our AuthenticationStateProvider wins
//
// appsettings.json (Blazor project):   "Api": { "BaseUrl": "https://localhost:7267" }
//
// This file replaces the earlier AddFilesApiClient(...) / AddHttpClient<FilesApiClient>(...) registration.

using System.Net.Security;
using Microsoft.AspNetCore.Components.Authorization;
using Rest_API_Client;

public static class ApiClientRegistration
{
    public static IServiceCollection AddDmsApi(
        this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        string baseUrl = config["Api:BaseUrl"]
            ?? throw new InvalidOperationException("Missing configuration 'Api:BaseUrl' in the Blazor project's appsettings.json.");

        var baseUri = new Uri(baseUrl);

        if (baseUri.Scheme != Uri.UriSchemeHttps && !env.IsDevelopment())
            throw new InvalidOperationException("Api:BaseUrl must use https outside of development.");

        // Typed clients: pooled connections, base address set.
        UseHandler(services.AddHttpClient<FileApiClient>(c =>
        {
            c.BaseAddress = baseUri;
            c.Timeout = TimeSpan.FromMinutes(10);   // large uploads
        }), baseUri, env);

        UseHandler(services.AddHttpClient<AuthApiClient>(c =>
        {
            c.BaseAddress = baseUri;
            c.Timeout = TimeSpan.FromSeconds(30);
        }), baseUri, env);

        // Authentication state: one AuthSession per Blazor circuit (= per browser tab).
        services.AddScoped<AuthSession>();
        services.AddScoped<AuthenticationStateProvider, ApiAuthStateProvider>();
        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();

        return services;
    }

    private static void UseHandler(IHttpClientBuilder builder, Uri baseUri, IHostEnvironment env)
    {
        builder.ConfigurePrimaryHttpMessageHandler(() =>
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)   // reuse connections, refresh DNS
            };

            // Development only, and only for localhost: tolerate an UNTRUSTED dev certificate.
            // A hostname mismatch or an expired certificate is still rejected, and production
            // always uses normal validation with a real certificate.
            if (env.IsDevelopment() && baseUri.IsLoopback)
            {
                handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, errors) =>
                    errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors;
            }

            return handler;
        });
    }
}
