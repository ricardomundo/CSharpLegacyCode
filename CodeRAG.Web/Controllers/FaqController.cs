using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using CodeRAG.Web.Models;
using CodeRAG.Web.Models.ViewModels;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Controllers
{
    public class FaqController : Controller
    {
        private readonly IFaqStore                        _store;
        private readonly IStringLocalizer<SharedResource> _loc;

        public FaqController(IFaqStore store, IStringLocalizer<SharedResource> loc)
        {
            _store = store;
            _loc   = loc;
        }

        // ── Public list ───────────────────────────────────────────────────────
        // Authenticated users see all items (including drafts).
        // Anonymous users see published items only.

        [HttpGet, AllowAnonymous]
        public IActionResult Index()
        {
            var items = User.Identity?.IsAuthenticated == true
                ? _store.GetAll()
                : _store.GetPublished();

            return View(items);
        }

        // ── Create ────────────────────────────────────────────────────────────

        [HttpGet, Authorize]
        public IActionResult Create() => View(new FaqCreateViewModel());

        [HttpPost, Authorize, ValidateAntiForgeryToken]
        public IActionResult Create(FaqCreateViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            _store.Create(new FaqItem
            {
                Question    = model.Question.Trim(),
                Answer      = model.Answer.Trim(),
                Category    = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim(),
                IsPublished = model.IsPublished,
                CreatedBy   = User.Identity?.Name ?? ""
            });

            TempData["Success"] = _loc["Msg.FaqCreated"].Value;
            return RedirectToAction(nameof(Index));
        }

        // ── Edit ──────────────────────────────────────────────────────────────

        [HttpGet, Authorize]
        public IActionResult Edit(Guid id)
        {
            var item = _store.GetById(id);
            if (item is null) return NotFound();

            return View(new FaqEditViewModel
            {
                Id          = item.Id,
                Question    = item.Question,
                Answer      = item.Answer,
                Category    = item.Category,
                IsPublished = item.IsPublished
            });
        }

        [HttpPost, Authorize, ValidateAntiForgeryToken]
        public IActionResult Edit(FaqEditViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var item = _store.GetById(model.Id);
            if (item is null) return NotFound();

            item.Question    = model.Question.Trim();
            item.Answer      = model.Answer.Trim();
            item.Category    = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim();
            item.IsPublished = model.IsPublished;

            _store.Update(item);

            TempData["Success"] = _loc["Msg.FaqUpdated"].Value;
            return RedirectToAction(nameof(Index));
        }

        // ── Delete ────────────────────────────────────────────────────────────

        [HttpPost, Authorize, ValidateAntiForgeryToken]
        public IActionResult Delete(Guid id)
        {
            _store.Delete(id);
            TempData["Success"] = _loc["Msg.FaqDeleted"].Value;
            return RedirectToAction(nameof(Index));
        }
    }
}
