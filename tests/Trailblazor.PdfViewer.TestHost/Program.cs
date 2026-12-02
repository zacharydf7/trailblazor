using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Trailblazor.Docs.Examples;
using Trailblazor.PdfViewer.Server;
using Trailblazor.PdfViewer.TestHost.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
builder.Services.AddPdfViewerStreams();
builder.Services.AddTrailblazor();

var app = builder.Build();

// TRAILBLAZOR_CSP=strict sends the strict Content Security Policy of the library's own browser tests, with a new nonce
// for each response, plus worker-src 'self', the only directive the viewer needs added.
if (Environment.GetEnvironmentVariable("TRAILBLAZOR_CSP") == "strict")
{
    app.Use((context, next) =>
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        context.Response.Headers.ContentSecurityPolicy = $"{ContentSecurityPolicy.For(nonce)}; worker-src 'self'";
        return next();
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();

var documentsDirectory = Path.Combine(AppContext.BaseDirectory, "documents");

IResult ServeDocument(string name)
{
    var path = Path.Combine(documentsDirectory, Path.GetFileName(name));
    return File.Exists(path) ? Results.File(path, "application/pdf", enableRangeProcessing: true) : Results.NotFound();
}

app.MapGet("/documents/{name}", ServeDocument);
app.MapPdfViewerStreams();

// Shows that the browser's own requests carry the user's cookie, so authorization works as it does on any endpoint.
app.MapGet("/secure-documents/{name}", ServeDocument).RequireAuthorization();
app.MapGet("/demo-sign-in", async (HttpContext context) =>
{
    var claims = new[] { new Claim(ClaimTypes.Name, "demo") };
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    await context.SignInAsync(new ClaimsPrincipal(identity));
    return Results.Redirect("/");
});

app.MapRazorComponents<App>().AddInteractiveServerRenderMode().AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly);

app.Run();
