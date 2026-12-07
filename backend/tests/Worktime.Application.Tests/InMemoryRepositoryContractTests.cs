using Worktime.Testing.Contract;
using Worktime.Testing.Fakes;

namespace Worktime.Application.Tests;

public class InMemoryRepositoryContractTests : RepositoryContract
{
    protected override Task<Repos> NewRepos()
    {
        var s = new InMemoryStore();
        return Task.FromResult(new Repos(s.Employees, s.Realizations, s.Imports, s.Users, s, s));
    }
}
