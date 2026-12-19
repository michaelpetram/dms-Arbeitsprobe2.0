using Core;
using Core.Service;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Service;
using System.Text;



var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<IFileStorage, DiskFileStorage>();


string jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Missing 'Jwt:Key' (user secrets).");

builder.Services
    .AddIdentityCore<ApplicationUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 10;
        o.Lockout.MaxFailedAccessAttempts = 5;           // lockout applies to CheckPasswordSignInAsync below
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbUserContext>()             // your context: IdentityUserContext<ApplicationUser>
    .AddSignInManager();                                  // SignInManager without cookies



builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;                       // keep claim names as they are ("sub", "email", "name")
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",                       // User.Identity.Name
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddScoped<TokenService>();


// 1. Configure the Database Connection
builder.Services.AddDbContext<AppDbUserContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Register Identity Services (The core of authentication)
// This tells ASP.NET Core to use the built-in Identity system
builder.Services.AddIdentityApiEndpoints<ApplicationUser>()
    .AddEntityFrameworkStores<AppDbUserContext>()
    .AddSignInManager<SignInManager<ApplicationUser>>();
    

// 3. Add Authorization Middleware
// This enables the [Authorize] attribute to work in controllers/endpoints
//builder.Services.AddAuthorization();

// Add other necessary services (Controllers, Swagger, etc.)

//builder.Services.AddEndpointsApiExplorer();





//builder.Services.AddAuthorization();
//builder.Services.AddIdentityApiEndpoints<ApplicationUser>()
//    .AddEntityFrameworkStores<AppDbUserContext>();

//builder.Services.AddDbContext<AppDbUserContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();


app.UseAuthentication();            // before UseAuthorization

app.MapAuthEndpoints();             // instead of MapGroup("/api/auth").MapIdentityApi<...>()


app.UseAuthorization();

// 5. Map Identity Endpoints (Login, Register, etc.)
app.MapIdentityApi<ApplicationUser>();

//app.MapGroup("/api/auth").MapIdentityApi<ApplicationUser>();

app.MapControllers();

app.Run();
public partial class Program1 { }