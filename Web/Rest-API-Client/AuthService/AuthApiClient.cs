// Blazor Server side of the login flow against the API's Identity endpoints:
//   POST /api/auth/register   { email, password }
//   POST /api/auth/login      { email, password }   -> { tokenType, accessToken, expiresIn, refreshToken }
//   POST /api/auth/refresh    { refreshToken }      -> same shape
//
// Tokens are kept per browser tab in ProtectedSessionStorage (encrypted, survives a page refresh, gone when the tab closes).
// NOTE: ProtectedSessionStorage uses JS interop, which is NOT available while a page is prerendered.
// Turn prerendering off in App.razor (see AUTH_SETUP.md), otherwise the first render sees "not signed in".

/// <summary>Stateless typed client for the /api/auth endpoints (no Authorization header needed).</summary>
public class AuthApiClient(HttpClient http)
{
    public async Task<TokenResponse?> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/api/auth/login", new { email, password }, ct);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<TokenResponse>(ct) : null;
    }

    public async Task<TokenResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken }, ct);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<TokenResponse>(ct) : null;
    }

    /// <summary>Returns null on success, otherwise the (shortened) error text from the API.</summary>
    public async Task<string?> RegisterAsync(string email, string password, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/api/auth/register", new { email, password }, ct);
        if (response.IsSuccessStatusCode) return null;

        string body = await response.Content.ReadAsStringAsync(ct);
        return body.Length > 300 ? body[..300] : body;
    }
}
