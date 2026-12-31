using Domain.Entities;
using JffCsharpTools.Application.Common;
using JffCsharpTools.Application.Interfaces;

namespace domain.interfaces.services;

public interface IExecutionService : IDefaultService
{
    Task<IReadOnlySet<int>> GetActiveIssueNumbersAsync(int projectId);

    Task<Result> CreateAsync(Execution execution);
}
