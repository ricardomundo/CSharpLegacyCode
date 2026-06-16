using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using System.ComponentModel.DataAnnotations;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Pages
{
    public class RegisterModel : PageModel
    {
        private readonly IAuthService  _auth;
        private readonly IEmailService _email;
        private readonly IStringLocalizer<RegisterModel> _loc;

        public IStringLocalizer<RegisterModel> L => _loc;

        [BindProperty]
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        public string? ErrorMessage { get; set; }

        public RegisterModel(
            IAuthService auth,
            IEmailService email,
            IStringLocalizer<RegisterModel> loc)
        {
            _auth  = auth;
            _email = email;
            _loc   = loc;
        }

        public IActionResult OnGet()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToPage("/Chat");

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
                return Page();

            try
            {
                var code = _auth.GenerateCode(Email);
                var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                await _email.SendVerificationCodeAsync(Email, code, lang);

                TempData["PendingEmail"] = Email;
                return RedirectToPage("/Verify");
            }
            catch (Exception ex)
            {
                ErrorMessage = _loc["EmailError"] + ": " + ex.Message;
                return Page();
            }
        }
    }
}
