using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using CodeRAG.Web.Models;
using CodeRAG.Web.Services;

namespace CodeRAG.Web.Pages
{
    [Authorize]
    public class ChatModel : PageModel
    {
        private readonly IRagService _rag;
        private readonly IStringLocalizer<ChatModel> _loc;

        public IStringLocalizer<ChatModel> L => _loc;

        [BindProperty]
        public string Question { get; set; } = "";

        public RagResponse? Response { get; set; }
        public string? ErrorMessage  { get; set; }

        public ChatModel(IRagService rag, IStringLocalizer<ChatModel> loc)
        {
            _rag = rag;
            _loc = loc;
        }

        public void OnGet() { }

        public async Task OnPostAsync()
        {
            if (string.IsNullOrWhiteSpace(Question))
                return;

            try
            {
                Response = await _rag.QueryAsync(Question);
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
            }
        }
    }
}
