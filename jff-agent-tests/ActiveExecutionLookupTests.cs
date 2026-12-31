using Domain.Entities;
using Domain.Enums;
using Infra.Context;
using Infra.GitHub;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace jff_agent_tests;

public sealed class ActiveExecutionLookupTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private JffAgentDbContext db = null!;
    private ActiveExecutionLookup lookup = null!;
    private int agentId;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<JffAgentDbContext>().UseSqlite(connection).Options;
        db = new JffAgentDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var agent = new Agent { Name = "Test agent", Command = "test", Arguments = "" };
        db.Agents.Add(agent);
        await db.SaveChangesAsync();
        agentId = agent.Id;
        lookup = new ActiveExecutionLookup(new TestDbContextFactory(options));
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Theory]
    [InlineData(ExecutionStatusEnum.Pending, true)]
    [InlineData(ExecutionStatusEnum.Running, true)]
    [InlineData(ExecutionStatusEnum.Completed, false)]
    [InlineData(ExecutionStatusEnum.Cancelled, false)]
    [InlineData(ExecutionStatusEnum.Failed, false)]
    public async Task ActiveIssueNumbers_include_only_pending_and_running(ExecutionStatusEnum status, bool expectedBlocked)
    {
        var project = await AddProjectAsync("https://github.com/example/repo.git");
        await AddExecutionAsync(project.Id, 10, status);

        var active = await lookup.GetActiveIssueNumbersAsync(project.Id == 0 ? "" : project.RepositoryUrl);

        Assert.Equal(expectedBlocked, active.Contains(10));
    }

    [Fact]
    public async Task RepositoryIdentity_matches_duplicate_registrations_but_not_other_repositories()
    {
        var first = await AddProjectAsync("https://github.com/example/repo.git");
        var duplicate = await AddProjectAsync("https://github.com/example/repo");
        var other = await AddProjectAsync("https://github.com/another/repo");
        await AddExecutionAsync(first.Id, 10, ExecutionStatusEnum.Running);

        Assert.True(await lookup.HasActiveExecutionAsync(duplicate.RepositoryUrl, 10));
        Assert.False(await lookup.HasActiveExecutionAsync(other.RepositoryUrl, 10));
    }

    [Fact]
    public async Task Terminal_record_does_not_override_an_active_record()
    {
        var project = await AddProjectAsync("https://github.com/example/repo");
        await AddExecutionAsync(project.Id, 10, ExecutionStatusEnum.Completed);
        await AddExecutionAsync(project.Id, 10, ExecutionStatusEnum.Running);

        Assert.True(await lookup.HasActiveExecutionAsync(project.RepositoryUrl, 10));
    }

    private async Task<Project> AddProjectAsync(string repositoryUrl)
    {
        var project = new Project { Name = "Project", RepositoryUrl = repositoryUrl, LocalPath = "/tmp/project" };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return project;
    }

    private async Task AddExecutionAsync(int projectId, int issueNumber, ExecutionStatusEnum status)
    {
        db.Executions.Add(new Execution
        {
            ProjectId = projectId,
            AgentId = agentId,
            IssueNumber = issueNumber,
            Status = status,
            SessionName = "test",
            SesionAgentCommand = "test",
            SessionProjectPath = "/tmp/execution",
            SessionDetails = "test"
        });
        await db.SaveChangesAsync();
    }

    private sealed class TestDbContextFactory(DbContextOptions<JffAgentDbContext> options) : IDbContextFactory<JffAgentDbContext>
    {
        public JffAgentDbContext CreateDbContext() => new(options);

        public Task<JffAgentDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
