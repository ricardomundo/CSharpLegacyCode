using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Config ───────────────────────────────────────────────────────────────────
var config = builder.Configuration
    .GetSection("CodeRAG")
    .Get<CodeRagConfig>()!;

builder.Services.AddSingleton(config);
builder.Services.AddSingleton(config.Ollama);
builder.Services.AddSingleton(config.Qdrant);
builder.Services.AddSingleton(config.Smtp);
builder.Services.AddSingleton(config.Auth);

// ── Services ─────────────────────────────────────────────────────────────────
builder.Services.AddSingleton<IUserStore, UserStore>();
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton<IEmailService, EmailService>();
builder.Services.AddSingleton<IRagService, RagService>();
builder.Services.AddSingleton<IFaqStore, FaqStore>();

// ── Auth (cookie) ─────────────────────────────────────────────────────────────
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath         = "/Account/Login";
        o.LogoutPath        = "/Account/Logout";
        o.ExpireTimeSpan    = TimeSpan.FromHours(config.Auth.CookieExpireHours);
        o.SlidingExpiration = false;
        o.Cookie.HttpOnly   = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization();

// ── Localization ──────────────────────────────────────────────────────────────
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");

// ── MVC ───────────────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews()
    .AddViewLocalization();

var app = builder.Build();

// ── Middleware ────────────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

var supportedCultures = new[] { new CultureInfo("es"), new CultureInfo("en") };

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture    = new RequestCulture("es"),
    SupportedCultures        = supportedCultures,
    SupportedUICultures      = supportedCultures,
    RequestCultureProviders  = new IRequestCultureProvider[]
    {
        new CookieRequestCultureProvider(),
        new AcceptLanguageHeaderRequestCultureProvider()
    }
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
