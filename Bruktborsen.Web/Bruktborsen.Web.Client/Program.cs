using Bruktborsen.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Innloggingsstatus: serveren sender med hvem brukeren er (navn, id, roller) når siden lastes.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthenticationStateDeserialization();

// I nettleseren går alle API-kall via /bff/ på vår egen server, som legger på brukerens token og videresender til API-et.
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(new Uri(builder.HostEnvironment.BaseAddress), "bff/")
});
builder.Services.AddScoped<IApiTokenSource, BrowserApiTokenSource>();
builder.Services.AddScoped<IBruktborsenApi, BruktborsenApiClient>();

await builder.Build().RunAsync();