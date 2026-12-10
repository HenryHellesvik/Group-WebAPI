using Bruktborsen.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(new Uri(builder.HostEnvironment.BaseAddress), "bff/")
});
builder.Services.AddScoped<IBruktborsenApi, BruktborsenApiClient>();

await builder.Build().RunAsync();