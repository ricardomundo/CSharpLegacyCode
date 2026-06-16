using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Pages
{
    public class VerifyModel : PageModel
    {
        private readonly IAuthService   _auth;
        private readonly AuthOptions    _options;
        private readonly IStringLocalizer<VerifyModel> _loc;

        public IStringLocalizer<VerifyModel> L => _loc;

        [BindProperty] public string Email { get; set; } = "";
        [BindProperty][Required][StringLength(6, MinimumLength = 6)]
        public string Code  { get; set; } = "";

        public string? ErrorMessage { get; set; }

        public VerifyModel(
            IAuthService auth,
            AuthOptions options,
            IStringLocalizer<VerifyModel> loc)
        {
            _auth    = auth;
            _options = options;
            _loc     = loc;
        }

        public IActionResult OnGet()
        {
            Email = TempData.Peek("PendingEmail")?.ToString() ?? "";

            if (string.IsNullOrEmpty(Email))
                return RedirectToPage("/Register");

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
                return Page();

            if (!_auth.ValidateCode(Email, Code))
            {
                ErrorMessage = _loc["InvalidCode"];
                return Page();
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name,  Email),
                new(ClaimTypes.Email, Email)
            };

            var identity  = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc   = DateTimeOffset.UtcNow.AddHours(_options.CookieExpireHours)
                });

            TempData.Remove("PendingEmail");
            return RedirectToPage("/Chat");
        }
    }
}
