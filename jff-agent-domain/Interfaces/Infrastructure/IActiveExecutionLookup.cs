namespace Domain.Interfaces.Infrastructure;

public interface IActiveExecutionLookup
{
    Task<IReadOnlySet<int>> GetActiveIssueNumbersAsync(string repositoryUrl);

    Task<bool> HasActiveExecutionAsync(string repositoryUrl, int issueNumber);
}
