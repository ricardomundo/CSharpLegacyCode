using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Models.ViewModels;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly IRagService   _rag;
        private readonly QdrantOptions _qdrant;

        public ChatController(IRagService rag, QdrantOptions qdrant)
        {
            _rag    = rag;
            _qdrant = qdrant;
        }

        [HttpGet]
        public IActionResult Index()
        {
            ViewBag.Collections = _qdrant.EffectiveCollections;
            return View(new ChatViewModel
            {
                SelectedCollection = _qdrant.EffectiveCollections.FirstOrDefault()?.Name
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(ChatViewModel model)
        {
            ViewBag.Collections = _qdrant.EffectiveCollections;

            if (string.IsNullOrWhiteSpace(model.Question))
                return View(model);

            try
            {
                var lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                model.Response = await _rag.QueryAsync(model.Question, lang, model.SelectedCollection);
            }
            catch (Exception ex)
            {
                model.ErrorMessage = $"Error reaching Ollama or Qdrant: {ex.Message}";
            }

            return View(model);
        }
    }
}
