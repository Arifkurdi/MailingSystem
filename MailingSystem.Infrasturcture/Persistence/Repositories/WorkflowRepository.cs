using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence.Repositories;

public class WorkflowRepository(AppDbContext context, WorkflowTaskAccess taskAccess)
    : IWorkflowRepository
{
    public Task<bool> IsActiveUserAsync(Guid userId) =>
        context.Users.AnyAsync(u => u.Id == userId && u.IsActive);

    public void Add(WorkflowDefinition definition) => context.WorkflowDefinitions.Add(definition);

    public void AddVersion(WorkflowVersion version) => context.WorkflowVersions.Add(version);

    public async Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync() =>
        await Definitions().ToListAsync();

    public Task<WorkflowDefinitionDto?> GetByIdAsync(Guid id) =>
        DefinitionQuery(context.WorkflowDefinitions.AsNoTracking().Where(w => w.Id == id))
            .FirstOrDefaultAsync();

    private IQueryable<WorkflowDefinitionDto> Definitions() =>
        DefinitionQuery(context.WorkflowDefinitions.AsNoTracking().OrderByDescending(w => w.CreatedAt));

    private static IQueryable<WorkflowDefinitionDto> DefinitionQuery(IQueryable<WorkflowDefinition> query) =>
        query.Select(w => new WorkflowDefinitionDto(
                w.Id,
                w.Name,
                w.Description,
                w.IsActive,
                w.CreatedBy.FullName,
                w.CreatedAt,
                w.Versions.OrderByDescending(v => v.VersionNumber)
                    .Select(v => new WorkflowVersionSummaryDto(
                        v.Id,
                        v.VersionNumber,
                        v.Status,
                        v.CreatedAt,
                        v.UpdatedAt,
                        v.PublishedAt
                    ))
                    .ToList()
            ));

    public async Task<
        IReadOnlyList<(PublishedWorkflowDto Template, string BpmnXml)>
    > GetPublishedAsync()
    {
        var rows = await context
            .WorkflowVersions.AsNoTracking()
            .Where(v =>
                v.Status == WorkflowVersionStatus.Published && v.WorkflowDefinition.IsActive
            )
            .OrderBy(v => v.WorkflowDefinition.Name)
            .ThenBy(v => v.WorkflowDefinitionId)
            .Select(v => new
            {
                v.WorkflowDefinitionId,
                v.Id,
                v.WorkflowDefinition.Name,
                v.WorkflowDefinition.Description,
                v.VersionNumber,
                v.BpmnXml,
            })
            .ToListAsync();
        return rows.Select(v =>
                (
                    new PublishedWorkflowDto(
                        v.WorkflowDefinitionId,
                        v.Id,
                        v.Name,
                        v.Description,
                        v.VersionNumber
                    ),
                    v.BpmnXml
                )
            )
            .ToList();
    }

    public Task<WorkflowVersionDto?> GetVersionAsync(Guid id) =>
        context
            .WorkflowVersions.AsNoTracking()
            .Where(v => v.Id == id)
            .Select(v => new WorkflowVersionDto(
                v.Id,
                v.WorkflowDefinitionId,
                v.VersionNumber,
                v.BpmnXml,
                v.Status,
                v.Version
            ))
            .FirstOrDefaultAsync();

    public Task<WorkflowVersion?> GetDraftAsync(Guid id) =>
        context.WorkflowVersions.FirstOrDefaultAsync(v => v.Id == id);

    public Task<WorkflowVersion?> GetVersionForValidationAsync(Guid id) =>
        context.WorkflowVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);

    public Task<WorkflowDefinition?> GetDefinitionWithVersionsAsync(Guid id) =>
        context.WorkflowDefinitions.Include(w => w.Versions).FirstOrDefaultAsync(w => w.Id == id);

    public Task<WorkflowDefinition?> GetDefinitionAsync(Guid id) =>
        context.WorkflowDefinitions.FirstOrDefaultAsync(w => w.Id == id);

    public Task<WorkflowVersion?> GetPublishedVersionAsync(Guid definitionId) =>
        context.WorkflowVersions.FirstOrDefaultAsync(v =>
            v.WorkflowDefinitionId == definitionId && v.Status == WorkflowVersionStatus.Published
        );

    public Task<bool> HasEligibleAssigneeAsync(
        AssignmentType type,
        Guid? userId,
        Guid? departmentId,
        Guid? roleId
    ) =>
        taskAccess.EligibleUsers(new TaskAssignment(type, userId, departmentId, roleId)).AnyAsync();

    public Task<bool> DepartmentExistsAsync(Guid id) =>
        context.OrganizationalUnits.AnyAsync(u => u.Id == id);

    public Task<bool> ActiveRoleExistsAsync(Guid id) =>
        context.Roles.AnyAsync(r => r.Id == id && r.IsActive);

    public Task SaveChangesAsync() => context.SaveChangesAsync();

    public async Task<IDisposable> BeginTransactionAsync() =>
        await context.Database.BeginTransactionAsync();

    public Task CommitAsync(IDisposable transaction) =>
        ((Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)transaction).CommitAsync();
}
