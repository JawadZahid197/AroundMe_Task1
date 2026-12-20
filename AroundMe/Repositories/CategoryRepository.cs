using AroundMe.Models;
using Microsoft.Extensions.Caching.Memory;

namespace AroundMe.Repositories;

public class CategoryRepository : ICategoryRepository
{
    private readonly IRepository<CategoryItem> _repository;
    private readonly IMemoryCache _cache;

    public CategoryRepository(IRepository<CategoryItem> repository, IMemoryCache cache)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<List<CategoryItem>> GetAllAsync()
    {
        return await _cache.GetOrCreateAsync("categories", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return (await _repository.GetAllAsync()).OrderBy(c => c.CategoryName).ToList();
        }) ?? new List<CategoryItem>();
    }
}
