using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;
using System.Text.Json;

public class ApiAuthStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly AuthSession _session;

    public ApiAuthStateProvider(AuthSession session)
    {
        _session = session;
        _session.Changed += OnSessionChanged;
    }

    private void OnSessionChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var anonymous = new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        string? token = null;

        try
        {
            token = await _session.GetAccessTokenAsync();   // null when signed out or expired
        }
        catch (InvalidOperationException)
        {
            // JS interop is not available yet (prerendering): treat as signed out.
        }

        if (token is null)
            return anonymous;

        List<Claim> claims;

        try
        {
            claims = JwtClaims.Parse(token).ToList();
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return anonymous;
        }

        // nameType/roleType tell Blazor which claims mean "user name" and "role":
        // that is what <AuthorizeView Roles="Admin"> and [Authorize(Roles = "Admin")] on pages check.
        var identity = new ClaimsIdentity(claims, authenticationType: "jwt",
            nameType: ClaimTypes.Name, roleType: ClaimTypes.Role);

        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    public void Dispose() => _session.Changed -= OnSessionChanged;
}
