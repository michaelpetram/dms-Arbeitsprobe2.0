using Components;
using Components.Account;
using Helper;
using Ocr;
using Rest_API_Client;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Web.Components;
using Contracts.Entities;


var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext());

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

//builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();



builder.Services.AddHttpClient<FileApiClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Api:RestBaseUrl"]!);
    c.Timeout = TimeSpan.FromMinutes(10);
    //c.DefaultRequestVersion=System.Net.HttpVersion.Version11;
    //c.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
});

builder.Services.AddHttpClient<FolderApiClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Api:RestBaseUrl"]!);
    c.Timeout = TimeSpan.FromMinutes(10);
    //c.DefaultRequestVersion=System.Net.HttpVersion.Version11;
    //c.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
});

builder.Services.AddHttpClient<AuthApiClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Api:RestBaseUrl"]!);
    c.Timeout = TimeSpan.FromMinutes(10);
    //c.DefaultRequestVersion=System.Net.HttpVersion.Version11;
    //c.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
});


builder.Services.AddScoped<GlobalEventHandler>();

builder.Services.Configure<OcrOptions>(builder.Configuration.GetSection("Ocr"));
builder.Services.AddSingleton<PdfOcrService>();
builder.Services.AddSingleton<OcrQueue>();
builder.Services.AddHostedService<OcrWorker>();
builder.Services.AddSingleton<SearchablePdfService>();
builder.Services.AddSingleton<DocumentOcrService>();

builder.Services.AddScoped<AuthSession>();
builder.Services.AddScoped<AuthenticationStateProvider, ApiAuthStateProvider>();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();


builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", "AdminOnly");
});



builder.Services.AddAuthorization(o =>
    o.AddPolicy("AdminOnly", p => p.RequireRole("Admin")));


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
.AllowAnonymous();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

app.MapGet("/admin/ocr-status", (OcrQueue q) => Results.Ok(q.Snapshot()))
   .RequireAuthorization(policy => policy.RequireRole("Admin"));

app.Run();
