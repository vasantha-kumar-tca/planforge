using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Persistence.Seeding;
using PlanForge.Infrastructure.Tests.TestData;
using PlanForge.Testing.Database;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>
/// AC 1, D5 and D14. Each test gets its own empty database: exactly what compose leaves behind
/// (the database exists, no migration has run).
/// </summary>
public sealed class DatabaseInitializerTests
{
    private const int SampleTeamSize = 10;

    [Fact]
    public async Task An_empty_database_gets_migrated_and_receives_the_sample_team()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        (await CountMembers(services, ct)).ShouldBe(SampleTeamSize);
    }

    [Fact]
    public async Task A_second_start_adds_nothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);
        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        (await CountMembers(services, ct)).ShouldBe(SampleTeamSize);
    }

    [Fact]
    public async Task Deleting_every_member_does_not_bring_the_samples_back_on_the_next_start()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);
        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);
        await DeleteAllMembers(services, ct);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        (await CountMembers(services, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task A_new_database_gets_no_samples_when_seeding_is_off()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: false, ct);

        (await CountMembers(services, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task An_existing_database_is_not_seeded_when_seeding_is_switched_on_later()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);
        await StartAsync(services, database.ConnectionString, seedSampleTeam: false, ct);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        (await CountMembers(services, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Seeded_members_belong_to_the_current_owner()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(ct);
        await using ServiceProvider services = BuildServices(database.ConnectionString);

        await StartAsync(services, database.ConnectionString, seedSampleTeam: true, ct);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IReadOnlyList<TeamMember> members = await scope.ServiceProvider.GetRequiredService<ITeamMemberRepository>().ListAsync(ct);
        members.ShouldAllBe(member => member.OwnerId == scope.ServiceProvider.GetRequiredService<ICurrentUser>().Id);
    }

    [Fact]
    public async Task A_server_that_refuses_the_connection_fails_startup_with_the_message_that_says_how_to_start_it()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        const string ClosedPortConnectionString =
            "Host=127.0.0.1;Port=1;Database=planforge;Username=planforge;Password=s3cret-pass-word;Timeout=5";
        await using ServiceProvider services = BuildServices(ClosedPortConnectionString);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => StartAsync(services, ClosedPortConnectionString, seedSampleTeam: true, ct));

        error.Message.ShouldContain("127.0.0.1:1");
        error.Message.ShouldContain("'planforge'");
        error.Message.ShouldContain("docker compose up -d --wait");
        error.Message.ShouldNotContain("s3cret-pass-word");
    }

    [Fact]
    public async Task A_wrong_password_fails_startup_with_the_rejected_login_message()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await TestPostgresServer.EnsureReachableAsync(ct);
        string wrongPassword = new NpgsqlConnectionStringBuilder(TestPostgresServer.AdminConnectionString) { Password = "wrong-password-value" }.ConnectionString;
        await using ServiceProvider services = BuildServices(wrongPassword);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => StartAsync(services, wrongPassword, seedSampleTeam: true, ct));

        error.Message.ShouldContain("rejected the login");
        error.Message.ShouldNotContain("wrong-password-value");
    }

    private static ServiceProvider BuildServices(string connectionString) =>
        new ServiceCollection()
            .AddDbContext<PlanForgeDbContext>(options => options.UseNpgsql(connectionString))
            .AddSingleton(TestOwners.CurrentUser(TestOwners.Alice))
            .AddSingleton(TestPolicy.Standard)
            .AddSingleton(TestPolicy.Experience)
            .AddScoped<ITeamMemberRepository, TeamMemberRepository>()
            .AddScoped<SampleTeamSeeder>()
            .BuildServiceProvider();

    private static Task StartAsync(ServiceProvider services, string connectionString, bool seedSampleTeam, CancellationToken ct)
    {
        var initializer = new DatabaseInitializer(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new PersistenceOptions { ConnectionString = connectionString, SeedSampleTeam = seedSampleTeam }),
            NullLogger<DatabaseInitializer>.Instance);

        return initializer.StartAsync(ct);
    }

    private static async Task<int> CountMembers(ServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ITeamMemberRepository>().ListAsync(ct)).Count;
    }

    private static async Task DeleteAllMembers(ServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITeamMemberRepository>();

        foreach (TeamMember listed in await repository.ListAsync(ct))
        {
            TeamMember tracked = await repository.FindAsync(listed.Id, ct) ?? throw new InvalidOperationException("The member was listed.");
            repository.Remove(tracked);
        }

        await repository.SaveChangesAsync(ct);
    }
}
