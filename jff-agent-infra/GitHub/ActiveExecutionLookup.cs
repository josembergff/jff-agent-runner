using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces.Infrastructure;
using Infra.Context;
using Microsoft.EntityFrameworkCore;

namespace Infra.GitHub;

public sealed class ActiveExecutionLookup(IDbContextFactory<JffAgentDbContext> dbFactory) : IActiveExecutionLookup
{
    public async Task<IReadOnlySet<int>> GetActiveIssueNumbersAsync(string repositoryUrl)
    {
        var identity = RepositoryIdentity(repositoryUrl);
        await using var db = await dbFactory.CreateDbContextAsync();
        var projectIds = (await db.Projects.ToListAsync())
            .Where(project => string.Equals(RepositoryIdentity(project.RepositoryUrl), identity, StringComparison.OrdinalIgnoreCase))
            .Select(project => project.Id)
            .ToList();
        return await db.Executions
            .Where(execution => (execution.Status == ExecutionStatusEnum.Pending || execution.Status == ExecutionStatusEnum.Running)
                && projectIds.Contains(execution.ProjectId))
            .Select(execution => execution.IssueNumber)
            .ToHashSetAsync();
    }

    public async Task<bool> HasActiveExecutionAsync(string repositoryUrl, int issueNumber)
    {
        var identity = RepositoryIdentity(repositoryUrl);
        await using var db = await dbFactory.CreateDbContextAsync();
        var projectIds = (await db.Projects.ToListAsync())
            .Where(project => string.Equals(RepositoryIdentity(project.RepositoryUrl), identity, StringComparison.OrdinalIgnoreCase))
            .Select(project => project.Id)
            .ToList();
        return await db.Executions.AnyAsync(execution => execution.IssueNumber == issueNumber
            && (execution.Status == ExecutionStatusEnum.Pending || execution.Status == ExecutionStatusEnum.Running)
            && projectIds.Contains(execution.ProjectId));
    }

    private static string RepositoryIdentity(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        var segments = url.Trim().TrimEnd('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length < 2 ? url.Trim().TrimEnd('/') : string.Join('/', segments.TakeLast(2)).Replace(".git", string.Empty, StringComparison.OrdinalIgnoreCase);
    }
}
