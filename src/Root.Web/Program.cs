using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Root.Web;
using Root.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<WebRoomTransport>();
builder.Services.AddScoped<GameSession>();
builder.Services.AddScoped<ThreeJsInterop>();
builder.Services.AddScoped<AudioInterop>();

await builder.Build().RunAsync();
