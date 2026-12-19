// Blazor Server side of the login flow against the API's Identity endpoints:
//   POST /api/auth/register   { email, password }
//   POST /api/auth/login      { email, password }   -> { tokenType, accessToken, expiresIn, refreshToken }
//   POST /api/auth/refresh    { refreshToken }      -> same shape
//
// Tokens are kept per browser tab in ProtectedSessionStorage (encrypted, survives a page refresh, gone when the tab closes).
// NOTE: ProtectedSessionStorage uses JS interop, which is NOT available while a page is prerendered.
// Turn prerendering off in App.razor (see AUTH_SETUP.md), otherwise the first render sees "not signed in".

using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Identity;
/// <summary>
/// Holds the signed-in user's tokens for ONE circuit (scoped). Refreshes the access token shortly before it expires.
/// Why not a DelegatingHandler? Handlers created by IHttpClientFactory live in their own DI scope,
/// so they cannot see this circuit's scoped state. The typed API client asks this class for the token instead.
/// </summary>
public class AuthSession(AuthApiClient api, ProtectedSessionStorage storage)
{
    private const string StorageKey = "dms-auth";

    private readonly SemaphoreSlim _lock = new(1, 1);   // one refresh at a time
    private StoredTokens? _current;
    private bool _loaded;

    /// <summary>Raised after login, logout or a failed refresh, so the UI can update.</summary>
    public event Action? Changed;

    public async Task<string?> GetEmailAsync()
    {
        await LoadAsync();
        return _current?.Email;
    }

    public Task<string?> RegisterAsync(string email, string password) => api.RegisterAsync(email, password);

    public async Task<SignInResult> LoginAsync(string email, string password)
    {
        var tokens = await api.LoginAsync(email, password);
        if (tokens is null) return SignInResult.Failed;

        await SaveAsync(email, tokens);
        return SignInResult.Success;
    }

    public async Task LogoutAsync()
    {
        await _lock.WaitAsync();
        try { await ClearAsync(); }
        finally { _lock.Release(); }
    }

    /// <summary>A valid access token, or null if nobody is signed in (or the session could not be refreshed).</summary>
    public async Task<string?> GetAccessTokenAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await LoadAsync();
            if (_current is null) return null;

            if (_current.ExpiresAt - DateTimeOffset.UtcNow < TimeSpan.FromSeconds(30))
            {
                var tokens = await api.RefreshAsync(_current.RefreshToken);
                if (tokens is null)
                {
                    await ClearAsync();   // refresh token expired or revoked: sign the user out
                    return null;
                }

                await SaveAsync(_current.Email, tokens);
            }

            return _current.AccessToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task LoadAsync()
    {
        if (_loaded) return;

        var result = await storage.GetAsync<StoredTokens>(StorageKey);
        _current = result.Success ? result.Value : null;
        _loaded = true;
    }

    private async Task SaveAsync(string email, TokenResponse tokens)
    {
        _current = new StoredTokens(email, tokens.AccessToken, tokens.RefreshToken,
            DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn));
        _loaded = true;

        await storage.SetAsync(StorageKey, _current);
        Changed?.Invoke();
    }

    private async Task ClearAsync()
    {
        _current = null;
        _loaded = true;

        await storage.DeleteAsync(StorageKey);
        Changed?.Invoke();
    }
}
