using Worktime.Testing.Contract;

namespace Worktime.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresRepositoryContractTests(PostgresFixture postgres) : RepositoryContract
{
    protected override async Task<Repos> NewRepos()
    {
        var db = await postgres.NewMigratedDatabase();
        return new Repos(db.Employees, db.Realizations, db.Imports, db.Users, db, db);
    }
}
