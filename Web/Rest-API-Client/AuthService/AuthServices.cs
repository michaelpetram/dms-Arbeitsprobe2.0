// Blazor Server side of the login flow against the API's Identity endpoints:
//   POST /api/auth/register   { email, password }
//   POST /api/auth/login      { email, password }   -> { tokenType, accessToken, expiresIn, refreshToken }
//   POST /api/auth/refresh    { refreshToken }      -> same shape
//
// Tokens are kept per browser tab in ProtectedSessionStorage (encrypted, survives a page refresh, gone when the tab closes).
// NOTE: ProtectedSessionStorage uses JS interop, which is NOT available while a page is prerendered.
// Turn prerendering off in App.razor (see AUTH_SETUP.md), otherwise the first render sees "not signed in".

using System.Net.Http.Json;

public record TokenResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);

public record StoredTokens(string Email, string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);
