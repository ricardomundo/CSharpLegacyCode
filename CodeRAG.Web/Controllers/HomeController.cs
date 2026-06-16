using Microsoft.AspNetCore.Mvc;

namespace CodeRAG.Web.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Chat");

            return RedirectToAction("Login", "Account");
        }

        public IActionResult Error() => View();
    }
}
