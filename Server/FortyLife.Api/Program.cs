using FortyLife.Api;

// The wiring lives in FortyLifeApi, so the Playwright host can compose the same application with
// its own database host. Nothing but the entry point belongs here.
var builder = WebApplication.CreateBuilder(args);

builder.AddFortyLifeApi();

var app = builder.Build();

await app.UseFortyLifeApiAsync();

app.Run();

/// <summary>Named so a test host can boot the real application.</summary>
public partial class Program;
