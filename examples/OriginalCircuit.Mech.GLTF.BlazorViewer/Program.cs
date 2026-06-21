using Microsoft.AspNetCore.SignalR;
using OriginalCircuit.Mech.GLTF.BlazorViewer.Components;
using OriginalCircuit.Mech.GLTF.BlazorViewer.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<StepConversionService>();

// Allow larger interactive messages so sizeable STEP files can stream up over the circuit.
builder.Services.Configure<HubOptions>(options => options.MaximumReceiveMessageSize = 64 * 1024 * 1024);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

// Serves a converted model so three.js can load it with a plain HTTP GET (no SignalR size limits).
app.MapGet("/models/{id}.glb", (string id, StepConversionService conversion) =>
{
    byte[]? glb = conversion.GetGlb(id);
    return glb is null ? Results.NotFound() : Results.Bytes(glb, "model/gltf-binary");
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
