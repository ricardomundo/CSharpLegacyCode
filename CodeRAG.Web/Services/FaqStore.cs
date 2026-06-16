using System.Collections.Concurrent;
using System.Text.Json;
using CodeRAG.Web.Models;

namespace CodeRAG.Web.Services
{
    public interface IFaqStore
    {
        IReadOnlyList<FaqItem> GetAll();
        IReadOnlyList<FaqItem> GetPublished();
        FaqItem? GetById(Guid id);
        FaqItem  Create(FaqItem item);
        bool     Update(FaqItem item);
        bool     Delete(Guid id);
    }

    /// <summary>
    /// JSON-file-backed FAQ store.
    /// Swap for an EF Core DbContext when a database is introduced.
    /// </summary>
    public class FaqStore : IFaqStore
    {
        private readonly ConcurrentDictionary<Guid, FaqItem> _items = new();
        private readonly string _filePath;

        public FaqStore(IWebHostEnvironment env)
        {
            _filePath = Path.Combine(env.ContentRootPath, "Data", "faq.json");
            Load();
        }

        public IReadOnlyList<FaqItem> GetAll() =>
            [.. _items.Values.OrderByDescending(x => x.CreatedAt)];

        public IReadOnlyList<FaqItem> GetPublished() =>
            [.. _items.Values
                .Where(x => x.IsPublished)
                .OrderBy(x => x.Category)
                .ThenBy(x => x.Question)];

        public FaqItem? GetById(Guid id) =>
            _items.TryGetValue(id, out var item) ? item : null;

        public FaqItem Create(FaqItem item)
        {
            item.Id        = Guid.NewGuid();
            item.CreatedAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;
            _items[item.Id] = item;
            Save();
            return item;
        }

        public bool Update(FaqItem item)
        {
            if (!_items.ContainsKey(item.Id)) return false;
            item.UpdatedAt  = DateTime.UtcNow;
            _items[item.Id] = item;
            Save();
            return true;
        }

        public bool Delete(Guid id)
        {
            if (!_items.TryRemove(id, out _)) return false;
            Save();
            return true;
        }

        private void Load()
        {
            if (!File.Exists(_filePath)) return;
            try
            {
                var json  = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<FaqItem>>(json) ?? [];
                foreach (var i in items) _items[i.Id] = i;
            }
            catch { }
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var json = JsonSerializer.Serialize(
                _items.Values.ToList(),
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_filePath, json);
        }
    }
}
