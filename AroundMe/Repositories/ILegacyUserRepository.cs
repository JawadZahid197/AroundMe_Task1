namespace AroundMe.Repositories;

public interface ILegacyUserRepository
{
    Task<int?> FindByEmailAsync(string email);
    Task CreateAsync(string fullName, string username, string email, Func<int,Task> link);
}

