using Bruktborsen.Web.Auth;
using Bruktborsen.Web.Client.Services;
using Bruktborsen.Web.Components;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents()
    // Sender innloggingsstatus (uten tokens) til WebAssembly-komponenter
    .AddAuthenticationStateSerialization(options =>
        options.SerializationCallback = AuthClaims.SerializeForClient);

// ---------- Autentisering: cookie som holder på API-tokenet ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Bruktborsen.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ReturnUrlParameter = "returnUrl";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);   // samme som refresh-tokenet i API-et
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = context =>
            context.HttpContext.RequestServices.GetRequiredService<AuthService>().ValidatePrincipalAsync(context);
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

// ---------- API ----------
var apiBaseUrl = builder.Configuration["Api:BaseUrl"]
                 ?? throw new InvalidOperationException("Api:BaseUrl mangler i appsettings.json.");

// Navngitt klient for innlogging og BFF-proxy
builder.Services.AddHttpClient(AuthService.ApiClientName, client =>
    client.BaseAddress = new Uri(apiBaseUrl));

// API-klienten komponentene bruker når de kjører på serveren
builder.Services.AddHttpClient<IBruktborsenApi, BruktborsenApiClient>(client =>
    client.BaseAddress = new Uri(apiBaseUrl));

builder.Services.AddScoped<IApiTokenSource, ServerApiTokenSource>();
builder.Services.AddScoped<AuthService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapAuthEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Bruktborsen.Web.Client._Imports).Assembly);

app.Run();