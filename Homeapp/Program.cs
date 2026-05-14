using Homeapp.Auth;
using Homeapp.Components;
using Homeapp.Endpoints;
using Homeapp.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Scalar.AspNetCore;
using Microsoft.Extensions.Azure;

var builder = WebApplication.CreateBuilder(args);

// Razor / Blazor
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Auth
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".Homeapp.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.LogoutPath = "/auth/logout";
        options.ExpireTimeSpan = TimeSpan.FromDays(365);
        options.SlidingExpiration = true;

        // For API callers: return real 401/403 instead of redirecting to the HTML login page.
        // This is what makes Scalar / curl / fetch behave correctly.
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

// OpenAPI + Scalar (interactive API docs at /scalar)
builder.Services.AddOpenApi();

// Storage: prefer Azure Table Storage if a connection string is configured,
// else fall back to a local JSON file (dev-friendly, zero setup).
if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Storage")))
{
    builder.Services.AddSingleton<IExpenseStore, TableStorageExpenseStore>();
    builder.Services.AddSingleton<IEventStore,   TableStorageEventStore>();
}
else
{
    builder.Services.AddSingleton<IExpenseStore, JsonFileExpenseStore>();
    builder.Services.AddSingleton<IEventStore,   JsonFileEventStore>();
}
builder.Services.AddAzureClients(clientBuilder =>
{
    clientBuilder.AddBlobServiceClient(builder.Configuration["StorageConnection:blobServiceUri"]!).WithName("StorageConnection");
    clientBuilder.AddQueueServiceClient(builder.Configuration["StorageConnection:queueServiceUri"]!).WithName("StorageConnection");
    clientBuilder.AddTableServiceClient(builder.Configuration["StorageConnection:tableServiceUri"]!).WithName("StorageConnection");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// API documentation
app.MapOpenApi();                       // raw spec at /openapi/v1.json
app.MapScalarApiReference("/scalar");   // pretty UI at /scalar

app.MapStaticAssets();
app.MapAuthEndpoints();
app.MapApiEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();


