// Login with your own endpoint, using the existing UserManager / SignInManager, and issue a JWT.
// Replaces AddIdentityApiEndpoints + MapIdentityApi (remove both, they would map the same /api/auth routes).
//
// ---- Package (API project) ------------------------------------------------------------------
// dotnet add Api package Microsoft.AspNetCore.Authentication.JwtBearer     (match your .NET major version)
//
// ---- appsettings.json (API project) ---------------------------------------------------------
// "Jwt": { "Issuer": "dms-api", "Audience": "dms-web", "ExpiresMinutes": 60 }
//
// The signing key must NOT be in git. At least 32 random characters:
//   dotnet user-secrets set "Jwt:Key" "<long random string>" --project Api
//
// ---- Program.cs (API project) ---------------------------------------------------------------
// string jwtKey = builder.Configuration["Jwt:Key"]
//     ?? throw new InvalidOperationException("Missing 'Jwt:Key' (user secrets).");
//
// builder.Services
//     .AddIdentityCore<ApplicationUser>(o =>
//     {
//         o.User.RequireUniqueEmail = true;
//         o.Password.RequiredLength = 10;
//         o.Lockout.MaxFailedAccessAttempts = 5;           // lockout applies to CheckPasswordSignInAsync below
//     })
//     .AddEntityFrameworkStores<AppDbContext>()             // your context: IdentityUserContext<ApplicationUser>
//     .AddSignInManager();                                  // SignInManager without cookies
//
// builder.Services
//     .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
//     .AddJwtBearer(o =>
//     {
//         o.MapInboundClaims = false;                       // keep claim names as they are ("sub", "email", "name")
//         o.TokenValidationParameters = new TokenValidationParameters
//         {
//             ValidIssuer = builder.Configuration["Jwt:Issuer"],
//             ValidAudience = builder.Configuration["Jwt:Audience"],
//             IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
//             ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true,
//             ValidateIssuerSigningKey = true,
//             ClockSkew = TimeSpan.FromSeconds(30),
//             NameClaimType = "name",                       // User.Identity.Name
//             RoleClaimType = "role"
//         };
//     });
//
// builder.Services.AddAuthorization();
// builder.Services.AddScoped<TokenService>();
//
// var app = builder.Build();
// app.UseAuthentication();            // before UseAuthorization
// app.UseAuthorization();
// app.MapAuthEndpoints();             // instead of MapGroup("/api/auth").MapIdentityApi<...>()
// app.MapControllers();
// ----------------------------------------------------------------------------------------------
//
// Get the signed-in user's id inside a controller or service:  User.FindFirstValue("sub")
//
// ---- ROLES (needed for [Authorize(Roles = "Admin")] and <AuthorizeView Roles="Admin">) -------
// 1) Identity registration: add .AddRoles<IdentityRole>() BEFORE .AddEntityFrameworkStores<AppDbContext>().
// 2) Your DbContext must inherit IdentityDbContext<ApplicationUser> (roles tables), not IdentityUserContext.
// 3) New migration: dotnet ef migrations add AddRoles --project Core --startup-project Api, then database update.
// 4) Create the role and assign it: see IdentitySeeder.cs.
// A user's roles are copied into the token at login: role changes apply after the next login.

using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

public record LoginRequest(string Email, string Password);

public class TokenService(IConfiguration config)
{
    /// <summary>Creates a signed JWT for the user. Returns the token and its lifetime in seconds.</summary>
    public (string Token, int ExpiresInSeconds) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var jwt = config.GetSection("Jwt");
        int minutes = int.Parse(jwt["ExpiresMinutes"] ?? "60");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
            jwt["Key"] ?? throw new InvalidOperationException("Missing 'Jwt:Key'.")));

        var claims = new List<Claim>
        {
            new("sub", user.Id),
            new("email", user.Email ?? ""),
            new("name", user.UserName ?? user.Email ?? "")
        };

        // One "role" claim per role. [Authorize(Roles = "Admin")] on the API reads these (RoleClaimType = "role").
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt["Issuer"],
            Audience = jwt["Audience"],
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(minutes),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), minutes * 60);
    }
}

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/register", async (LoginRequest request, UserManager<ApplicationUser> users) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
                return Results.BadRequest(new { error = "Email and password are required." });

            var user = new ApplicationUser { UserName = request.Email, Email = request.Email };
            var result = await users.CreateAsync(user, request.Password);   // hashes the password, checks the rules

            return result.Succeeded
                ? Results.Ok()
                : Results.ValidationProblem(result.Errors
                    .GroupBy(e => e.Code)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        });

        group.MapPost("/login", async (
            LoginRequest request,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signIn,
            TokenService tokens) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
                return Results.BadRequest(new { error = "Email and password are required." });

            var user = await users.FindByEmailAsync(request.Email);

            // Same answer for "unknown user" and "wrong password": do not reveal which emails exist.
            if (user is null)
                return Results.Unauthorized();

            // CheckPasswordSignInAsync verifies the password and counts failures for the lockout,
            // but does NOT create a cookie (PasswordSignInAsync would). That is what a token API needs.
            var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

            if (result.IsLockedOut)
                return Results.StatusCode(StatusCodes.Status423Locked);

            if (!result.Succeeded)
                return Results.Unauthorized();

            var roles = await users.GetRolesAsync(user);
            var (token, expiresIn) = tokens.CreateAccessToken(user, roles);

            // Same JSON shape as before, so the Blazor AuthApiClient / AuthSession keep working.
            // No refresh token yet: when the access token expires, the Blazor app sends the user back to /login.
            return Results.Ok(new { tokenType = "Bearer", accessToken = token, expiresIn, refreshToken = "" });
        });
    }
}
