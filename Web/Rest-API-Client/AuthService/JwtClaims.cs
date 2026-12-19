using System.Security.Claims;
using System.Text.Json;
/// <summary>
/// Reads the claims out of a JWT payload. For the UI only (show/hide menus, page access):
/// the client cannot verify the signature, and it does not need to, because the API verifies the token
/// on EVERY request. Hiding a button is convenience, [Authorize(Roles = "Admin")] on the API is the security.
/// </summary>
public static class JwtClaims
{
    public static IEnumerable<Claim> Parse(string jwt)
    {
        string[] parts = jwt.Split('.');
        if (parts.Length != 3) yield break;

        // base64url -> base64
        string payload = parts[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');

        using var doc = JsonDocument.Parse(Convert.FromBase64String(payload));

        foreach (var property in doc.RootElement.EnumerateObject())
        {
            string type = property.Name switch
            {
                "role" => ClaimTypes.Role,
                "name" => ClaimTypes.Name,
                "email" => ClaimTypes.Email,
                "sub" => ClaimTypes.NameIdentifier,
                _ => property.Name
            };

            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                // several roles arrive as a JSON array
                foreach (var item in property.Value.EnumerateArray())
                    yield return new Claim(type, item.ToString());
            }
            else
            {
                yield return new Claim(type, property.Value.ToString());
            }
        }
    }
}