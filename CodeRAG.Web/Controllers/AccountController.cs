using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Models.ViewModels;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAuthService                    _auth;
        private readonly IEmailService                   _email;
        private readonly IUserStore                      _users;
        private readonly AuthOptions                     _authOptions;
        private readonly IStringLocalizer<SharedResource> _loc;

        public AccountController(
            IAuthService                     auth,
            IEmailService                    email,
            IUserStore                       users,
            AuthOptions                      authOptions,
            IStringLocalizer<SharedResource> loc)
        {
            _auth        = auth;
            _email       = email;
            _users       = users;
            _authOptions = authOptions;
            _loc         = loc;
        }

        // ── Register ──────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Chat");

            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (_users.FindByEmail(model.Email) is not null)
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
                return View(model);
            }

            if (!_users.CreateUser(model.Email, model.Password))
            {
                ModelState.AddModelError("", "Registration failed. Please try again.");
                return View(model);
            }

            await SendVerificationCodeAsync(model.Email);

            TempData["PendingEmail"] = model.Email;
            return RedirectToAction(nameof(Verify));
        }

        // ── Verify ────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Verify()
        {
            var email = TempData.Peek("PendingEmail") as string;

            if (string.IsNullOrEmpty(email))
                return RedirectToAction(nameof(Register));

            ViewBag.ExpireMinutes = _authOptions.CodeExpireMinutes;
            return View(new VerifyViewModel { Email = email });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(VerifyViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (!_auth.ValidateCode(model.Email, model.Code))
            {
                ModelState.AddModelError(nameof(model.Code), "Invalid or expired code.");
                return View(model);
            }

            _users.MarkVerified(model.Email);
            TempData.Remove("PendingEmail");

            await SignInAsync(model.Email);
            return RedirectToAction("Index", "Chat");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendCode(string email)
        {
            if (!string.IsNullOrWhiteSpace(email))
                await SendVerificationCodeAsync(email);

            TempData["PendingEmail"] = email;
            TempData["Info"] = _loc["Msg.CodeResent"].Value;
            return RedirectToAction(nameof(Verify));
        }

        // ── Login ─────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Chat");

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = _users.FindByEmail(model.Email);

            if (user is null || !_users.VerifyPassword(model.Email, model.Password))
            {
                ModelState.AddModelError("", "Invalid email or password.");
                return View(model);
            }

            if (!user.IsVerified)
            {
                await SendVerificationCodeAsync(model.Email);
                TempData["PendingEmail"] = model.Email;
                TempData["Info"] = _loc["Msg.VerifyFirst"].Value;
                return RedirectToAction(nameof(Verify));
            }

            await SignInAsync(model.Email);

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return RedirectToAction("Index", "Chat");
        }

        // ── Logout ────────────────────────────────────────────────────────────

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private async Task SendVerificationCodeAsync(string email)
        {
            var code = _auth.GenerateCode(email);
            var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            await _email.SendVerificationCodeAsync(email, code, lang);
        }

        private async Task SignInAsync(string email)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name,  email),
                new(ClaimTypes.Email, email)
            };

            var identity  = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });
        }
    }
}
