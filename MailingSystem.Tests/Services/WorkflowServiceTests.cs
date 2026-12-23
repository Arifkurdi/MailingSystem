using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MailingSystem.Tests.Services;

public class WorkflowServiceTests : IAsyncLifetime
{
    private static readonly string UnfinishedXml = BpmnTestDiagrams.Process(
        """<startEvent id="start" />"""
    );
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"workflow-tests-{Guid.NewGuid():N}"
    );
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _departmentId = Guid.NewGuid();
    private string ValidXml => BpmnTestDiagrams.Sequential(_userId);

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        await using var db = OpenContext();
        await db.Database.MigrateAsync();
        db.Users.Add(
            new User
            {
                Id = _userId,
                FullName = "Test employee",
                Email = "workflow@example.test",
                OrganizationalUnit = new OrganizationalUnit
                {
                    Id = _departmentId,
                    Name = "Workflow testing",
                },
            }
        );
        db.UserRoles.Add(
            new UserRole
            {
                UserId = _userId,
                Role = new Role { Name = "Manager", Code = RoleCodes.Manager },
            }
        );
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Create_CreatesDefinitionAndInitialDraft()
    {
        var draft = await CreateWorkflowAsync(UnfinishedXml);

        await using var db = OpenContext();
        var definition = await Service(db).GetByIdAsync(draft.WorkflowDefinitionId);

        Assert.NotNull(definition);
        Assert.Equal("Test workflow", definition.Name);
        Assert.Equal("Testing version management", definition.Description);
        Assert.Equal("Test employee", definition.CreatedByName);
        Assert.True(definition.IsActive);
        var first = Assert.Single(definition.Versions);
        Assert.Equal(draft.Id, first.Id);
        Assert.Equal(1, first.VersionNumber);
        Assert.Equal(WorkflowVersionStatus.Draft, first.Status);
        Assert.Null(first.PublishedAt);
        Assert.NotEqual(Guid.Empty, draft.Version);
    }

    [Fact]
    public async Task SaveDraft_AcceptsUnfinishedDiagramAndRenewsToken()
    {
        var draft = await CreateWorkflowAsync(ValidXml);
        await using var db = OpenContext();

        var token = await Service(db).SaveDraftAsync(draft.Id, new(UnfinishedXml, draft.Version));

        var stored = await ReadVersionAsync(draft.Id);
        Assert.NotEqual(draft.Version, token);
        Assert.Equal(token, stored.Version);
        Assert.Equal(UnfinishedXml, stored.BpmnXml);
        Assert.Equal(WorkflowVersionStatus.Draft, stored.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RoleAssignmentSurvivesDraftSaveAndCanBePublished(bool specificEmployee)
    {
        var published = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var draft = await CreateNextVersionAsync(published.WorkflowDefinitionId);
        var role = new Role { Name = "Auditor", Code = "AUDITOR" };
        var employee = specificEmployee ? $" assignedUser=\"{_userId}\"" : "";
        var xml = ValidXml.Replace(
            $"assignmentType=\"user\" assignedUser=\"{_userId}\"",
            $"assignmentType=\"role\" assignedDepartment=\"{_departmentId}\" assignedRole=\"{role.Id}\"{employee}"
        );
        Assert.NotEqual(ValidXml, xml);

        await using var db = OpenContext();
        db.UserRoles.Add(new UserRole { UserId = _userId, Role = role });
        await db.SaveChangesAsync();
        var service = Service(db);
        var token = await service.SaveDraftAsync(draft.Id, new(xml, draft.Version));
        var saved = await ReadVersionAsync(draft.Id);
        Assert.Equal(xml, saved.BpmnXml);
        Assert.Contains("assignmentType=\"role\"", saved.BpmnXml);
        Assert.True((await service.ValidateAsync(draft.Id)).IsValid);
        Assert.True((await service.PublishAsync(draft.Id, token)).IsValid);
        Assert.Equal(WorkflowVersionStatus.Published, (await ReadVersionAsync(draft.Id)).Status);
        Assert.Equal(xml, (await ReadVersionAsync(draft.Id)).BpmnXml);
        Assert.Equal(
            WorkflowVersionStatus.Superseded,
            (await ReadVersionAsync(published.Id)).Status
        );
    }

    [Theory]
    [InlineData(WorkflowVersionStatus.Published)]
    [InlineData(WorkflowVersionStatus.Superseded)]
    public async Task SaveDraft_RejectsNonDraftVersions(WorkflowVersionStatus status)
    {
        var version = await CreateWorkflowAsync(ValidXml, status);
        await using var db = OpenContext();

        await Assert.ThrowsAsync<ValidationException>(() =>
            Service(db).SaveDraftAsync(version.Id, new(UnfinishedXml, version.Version))
        );

        Assert.Equal(version, await ReadVersionAsync(version.Id));
    }

    [Fact]
    public async Task SaveDraft_RejectsStaleTokenFromSeparateRequest()
    {
        var draft = await CreateWorkflowAsync(UnfinishedXml);
        await using var firstRequest = OpenContext();
        await using var secondRequest = OpenContext();
        var secondService = Service(secondRequest);
        var stale = await secondService.GetVersionAsync(draft.Id);
        Assert.NotNull(stale);
        var token = await Service(firstRequest)
            .SaveDraftAsync(draft.Id, new(ValidXml, draft.Version));

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            secondService.SaveDraftAsync(draft.Id, new(UnfinishedXml, stale.Version))
        );

        var stored = await ReadVersionAsync(draft.Id);
        Assert.Equal(token, stored.Version);
        Assert.Equal(ValidXml, stored.BpmnXml);
    }

    [Fact]
    public async Task CreateVersion_RejectsSecondDraft()
    {
        var draft = await CreateWorkflowAsync(ValidXml);
        await using var db = OpenContext();

        await Assert.ThrowsAsync<ValidationException>(() =>
            Service(db).CreateVersionAsync(draft.WorkflowDefinitionId, _userId)
        );

        Assert.Equal(
            draft.Id,
            Assert.Single(await ReadVersionsAsync(draft.WorkflowDefinitionId)).Id
        );
    }

    [Fact]
    public async Task Publish_RejectsStructurallyInvalidDraft()
    {
        var draft = await CreateWorkflowAsync(UnfinishedXml);
        await using var db = OpenContext();

        var result = await Service(db).PublishAsync(draft.Id, draft.Version);

        Assert.Contains(
            new WorkflowValidationError("At least one end event is required."),
            result.Errors
        );
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Theory]
    [InlineData("", "requires a valid user ID")]
    [InlineData("role", "requires a valid department ID")]
    public async Task Publish_RejectsStructurallyValidDraftWithInvalidAssignment(
        string assignment,
        string expected
    )
    {
        var xml =
            assignment == ""
                ? ValidXml.Replace(_userId.ToString(), "")
                : ValidXml.Replace("assignmentType=\"user\"", $"assignmentType=\"{assignment}\"");
        var draft = await CreateWorkflowAsync(xml);
        await using var db = OpenContext();

        var result = await Service(db).PublishAsync(draft.Id, draft.Version);

        var error = Assert.Single(result.Errors);
        Assert.Contains(expected, error.Message);
        Assert.Equal("review", error.ElementId);
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task ValidateForPublishing_RejectsUnknownEmployeeAssignment()
    {
        var missingEmployee = Guid.NewGuid();
        var xml = BpmnTestDiagrams.Sequential(missingEmployee);
        Assert.True(new BpmnValidator().Validate(xml).IsValid);
        var draft = await CreateWorkflowAsync(xml);
        await using var db = OpenContext();
        var service = Service(db);

        var validation = await service.ValidateAsync(draft.Id);
        Assert.Equal(
            new("User task review is assigned to a missing or inactive user.", "review"),
            Assert.Single(validation.Errors)
        );
        Assert.Equal(
            validation.Errors,
            (await service.PublishAsync(draft.Id, draft.Version)).Errors
        );
        await service.SaveDraftAsync(draft.Id, new(ValidXml, draft.Version));
        Assert.True((await service.ValidateAsync(draft.Id)).IsValid);
        Assert.Equal(WorkflowVersionStatus.Draft, (await ReadVersionAsync(draft.Id)).Status);
    }

    [Fact]
    public async Task Publish_RechecksEmployeeActivityAfterValidation()
    {
        var draft = await CreateWorkflowAsync(ValidXml);
        await using var db = OpenContext();
        var service = Service(db);
        Assert.True((await service.ValidateAsync(draft.Id)).IsValid);

        await using var directoryRequest = OpenContext();
        var employee = await directoryRequest.Users.SingleAsync(user => user.Id == _userId);
        employee.IsActive = false;
        await directoryRequest.SaveChangesAsync();

        var error = Assert.Single((await service.PublishAsync(draft.Id, draft.Version)).Errors);
        Assert.Contains("missing or inactive user", error.Message);
        Assert.Equal("review", error.ElementId);
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task Publish_PublishesValidDraftAfterSemanticChecks()
    {
        var draft = await CreateWorkflowAsync(ValidXml);
        await using var db = OpenContext();
        var service = Service(db);

        Assert.True((await service.ValidateAsync(draft.Id)).IsValid);
        Assert.True((await service.PublishAsync(draft.Id, draft.Version)).IsValid);

        var stored = await ReadVersionAsync(draft.Id);
        Assert.Equal(WorkflowVersionStatus.Published, stored.Status);
        Assert.NotEqual(draft.Version, stored.Version);
        Assert.NotNull(
            Assert.Single(await ReadVersionsAsync(draft.WorkflowDefinitionId)).PublishedAt
        );
    }

    [Fact]
    public async Task Publish_SupersedesPreviousPublishedVersion()
    {
        var first = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var draft = await CreateNextVersionAsync(first.WorkflowDefinitionId);
        await using var db = OpenContext();

        await Service(db).PublishAsync(draft.Id, draft.Version);

        var versions = await ReadVersionsAsync(first.WorkflowDefinitionId);
        Assert.Collection(
            versions,
            version =>
                Assert.Equal(
                    (draft.Id, WorkflowVersionStatus.Published),
                    (version.Id, version.Status)
                ),
            version =>
                Assert.Equal(
                    (first.Id, WorkflowVersionStatus.Superseded),
                    (version.Id, version.Status)
                )
        );
        Assert.Equal(first.BpmnXml, (await ReadVersionAsync(first.Id)).BpmnXml);
    }

    [Fact]
    public async Task Publish_WhenDraftUpdateFails_RollsBackSupersedingPreviousVersion()
    {
        var first = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var draft = await CreateNextVersionAsync(first.WorkflowDefinitionId);
        await using var db = OpenContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER reject_publish BEFORE UPDATE OF Status ON WorkflowVersions
            WHEN NEW.Status = 1
            BEGIN
                SELECT RAISE(ABORT, 'test publish failure');
            END;
            """
        );

        var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
            Service(db).PublishAsync(draft.Id, draft.Version)
        );

        Assert.Contains("test publish failure", error.InnerException?.Message);
        Assert.Equal(first, await ReadVersionAsync(first.Id));
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task Publish_AcceptsDepartmentAssignmentAndExplicitDecisionBranches()
    {
        var draft = await CreateWorkflowAsync(ConditionalXml());
        await using var db = OpenContext();
        var service = Service(db);

        Assert.Empty((await service.ValidateAsync(draft.Id)).Errors);
        await service.PublishAsync(draft.Id, draft.Version);

        var stored = await ReadVersionAsync(draft.Id);
        Assert.Equal(WorkflowVersionStatus.Published, stored.Status);
        Assert.Equal(draft.BpmnXml, stored.BpmnXml);
    }

    [Fact]
    public async Task Publish_RequiresActiveManagerButAllowsExplicitSecretaryRole()
    {
        await using var db = OpenContext();
        var manager = await db.Roles.SingleAsync(role => role.Code == RoleCodes.Manager);
        manager.IsActive = false;
        var secretary = new Role { Name = "Secretary", Code = RoleCodes.Secretary };
        db.UserRoles.Add(new UserRole { UserId = _userId, Role = secretary });
        await db.SaveChangesAsync();

        var draft = await CreateWorkflowAsync(ConditionalXml());
        var service = Service(db);
        var error = Assert.Single((await service.PublishAsync(draft.Id, draft.Version)).Errors);
        Assert.Equal("review", error.ElementId);
        Assert.Contains("no active manager", error.Message);
        var explicitSecretary = draft.BpmnXml.Replace(
            "assignmentType=\"department\"",
            $"assignmentType=\"role\" assignedRole=\"{secretary.Id}\""
        );
        var token = await service.SaveDraftAsync(draft.Id, new(explicitSecretary, draft.Version));
        Assert.True((await service.PublishAsync(draft.Id, token)).IsValid);
    }

    [Theory]
    [InlineData("inactive role", "missing or inactive role")]
    [InlineData("missing role", "missing or inactive role")]
    [InlineData("unassigned role", "no eligible employees")]
    [InlineData("missing membership", "user ineligible")]
    [InlineData("wrong department", "user ineligible")]
    public async Task Publish_RejectsUnavailableRoleAssignments(string scenario, string diagnostic)
    {
        await using var db = OpenContext();
        var role = new Role
        {
            Name = "Auditor",
            Code = "AUDITOR",
            IsActive = scenario != "inactive role",
        };
        if (scenario != "missing role")
            db.Roles.Add(role);
        if (scenario == "wrong department")
        {
            var employee = await db.Users.SingleAsync(user => user.Id == _userId);
            var unit = new OrganizationalUnit { Name = "Other department" };
            db.OrganizationalUnits.Add(unit);
            employee.OrganizationalUnitId = unit.Id;
            db.UserRoles.Add(new UserRole { UserId = _userId, Role = role });
        }
        await db.SaveChangesAsync();

        var specific = scenario is "missing membership" or "wrong department"
            ? $" assignedUser=\"{_userId}\""
            : "";
        var xml = ConditionalXml()
            .Replace(
                "assignmentType=\"department\"",
                $"assignmentType=\"role\" assignedRole=\"{role.Id}\"{specific}"
            );
        var draft = await CreateWorkflowAsync(xml);
        var result = await Service(db).PublishAsync(draft.Id, draft.Version);
        var error = Assert.Single(result.Errors);
        Assert.Equal("review", error.ElementId);
        Assert.Contains(diagnostic, error.Message);
        Assert.Equal(WorkflowVersionStatus.Draft, (await ReadVersionAsync(draft.Id)).Status);
    }

    [Fact]
    public async Task Publish_PreservesLegacyDefaultPriorityMetadata()
    {
        var xml = ValidXml.Replace(
            """<process id="process" isExecutable="true">""",
            """
            <process id="process" isExecutable="true">
              <extensionElements>
                <project:processSettings defaultPriority="high" />
              </extensionElements>
            """
        );
        Assert.Contains("defaultPriority", xml);
        var draft = await CreateWorkflowAsync(xml);
        await using var db = OpenContext();
        var service = Service(db);

        Assert.Empty((await service.ValidateAsync(draft.Id)).Errors);
        await service.PublishAsync(draft.Id, draft.Version);

        var stored = await ReadVersionAsync(draft.Id);
        Assert.Equal(WorkflowVersionStatus.Published, stored.Status);
        Assert.Equal(xml, stored.BpmnXml);
    }

    [Theory]
    [InlineData("not JSON", "contains invalid JSON")]
    [InlineData("""{"combine":"xor","rules":[]}""", "requires AND and exactly one rule")]
    [InlineData(
        """{"combine":"and","rules":[{"field":"amount","operator":"greaterThan","value":100}]}""",
        "must compare the task decision using equals"
    )]
    [InlineData(
        """{"combine":"and","rules":[{"field":"decision","operator":"equals","value":true}]}""",
        "requires an approved or rejected decision"
    )]
    public async Task Publish_RejectsInvalidGatewayCondition(string condition, string expected)
    {
        var draft = await CreateWorkflowAsync(ConditionalXml(condition));
        await using var db = OpenContext();
        var service = Service(db);

        var result = await service.ValidateAsync(draft.Id);
        var error = Assert.Single(result.Errors);
        Assert.Contains(expected, error.Message);
        Assert.Equal("normal", error.ElementId);

        Assert.Equal(result.Errors, (await service.PublishAsync(draft.Id, draft.Version)).Errors);
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task ValidateForPublishing_RejectsMissingDepartment()
    {
        var xml = ConditionalXml().Replace(_departmentId.ToString(), Guid.NewGuid().ToString());
        var draft = await CreateWorkflowAsync(xml);
        await using var db = OpenContext();
        var service = Service(db);

        var result = await service.ValidateAsync(draft.Id);
        Assert.Equal(
            new("User task review is assigned to a missing department.", "review"),
            Assert.Single(result.Errors)
        );
        Assert.Equal(result.Errors, (await service.PublishAsync(draft.Id, draft.Version)).Errors);
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task Publish_RejectsLegacyDefaultWithoutSupersedingPublishedVersion()
    {
        var published = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var draft = await CreateNextVersionAsync(published.WorkflowDefinitionId);
        await using var db = OpenContext();
        var service = Service(db);
        var xml = ConditionalXml().Replace("id=\"decide\"", "id=\"decide\" default=\"fallback\"");
        var token = await service.SaveDraftAsync(draft.Id, new(xml, draft.Version));

        var result = await service.ValidateAsync(draft.Id);
        Assert.Equal(
            new("Gateway decide cannot have a default flow.", "decide"),
            Assert.Single(result.Errors)
        );
        Assert.Equal(result.Errors, (await service.PublishAsync(draft.Id, token)).Errors);
        Assert.Equal(published, await ReadVersionAsync(published.Id));
        Assert.Equal(WorkflowVersionStatus.Draft, (await ReadVersionAsync(draft.Id)).Status);
    }

    [Fact]
    public async Task ValidateAndPublish_LinkBothDeadEndDiagnosticsToTheSameTask()
    {
        var xml = ConditionalXml()
            .Replace(
                "</process>",
                """
                  <userTask id="deadEnd" />
                  <sequenceFlow id="toDeadEnd" sourceRef="decide" targetRef="deadEnd" />
                </process>
                """
            );
        var draft = await CreateWorkflowAsync(xml);
        await using var db = OpenContext();
        var service = Service(db);

        var validation = await service.ValidateAsync(draft.Id);
        Assert.Collection(
            validation.Errors,
            error => Assert.Equal(new("Node deadEnd cannot reach an end.", "deadEnd"), error),
            error => Assert.Equal(new("Invalid user task: deadEnd.", "deadEnd"), error)
        );
        Assert.Equal(
            validation.Errors,
            (await service.PublishAsync(draft.Id, draft.Version)).Errors
        );
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    private string ConditionalXml(
        string approvedCondition =
            """{"combine":"and","rules":[{"field":"decision","operator":"equals","value":"approved"}]}"""
    ) =>
        BpmnTestDiagrams.Process(
            $$"""
            <startEvent id="start" />
            <userTask id="review">
              <extensionElements>
                <project:userTaskSettings assignmentType="department" assignedDepartment="{{_departmentId:D}}" />
              </extensionElements>
            </userTask>
            <exclusiveGateway id="decide" />
            <endEvent id="approved">
              <extensionElements><project:endEventSettings outcome="approved" /></extensionElements>
            </endEvent>
            <endEvent id="rejected">
              <extensionElements><project:endEventSettings outcome="rejected" /></extensionElements>
            </endEvent>
            <sequenceFlow id="first" sourceRef="start" targetRef="review" />
            <sequenceFlow id="decision" sourceRef="review" targetRef="decide" />
            <sequenceFlow id="normal" sourceRef="decide" targetRef="approved">
              <conditionExpression language="urn:project:workflow:conditions:1"><![CDATA[{{approvedCondition}}]]></conditionExpression>
            </sequenceFlow>
            <sequenceFlow id="fallback" sourceRef="decide" targetRef="rejected">
              <conditionExpression language="urn:project:workflow:conditions:1"><![CDATA[{"combine":"and","rules":[{"field":"decision","operator":"equals","value":"rejected"}]}]]></conditionExpression>
            </sequenceFlow>
            """
        );

    [Fact]
    public async Task CreateVersion_ConcurrentRequestsCreateAtMostOneDraft()
    {
        var published = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var gate = new ConcurrentDraftInsertGate();
        await using var firstContext = OpenContext(gate);
        await using var secondContext = OpenContext(gate);
        var attempts = await Task.WhenAll(
            TryCreateDraftAsync(firstContext, published.WorkflowDefinitionId),
            TryCreateDraftAsync(secondContext, published.WorkflowDefinitionId)
        );

        var winner = Assert.Single(attempts.OfType<Guid>());
        var versions = await ReadVersionsAsync(published.WorkflowDefinitionId);
        var draft = Assert.Single(versions, item => item.Status == WorkflowVersionStatus.Draft);
        Assert.Equal(winner, draft.Id);
        Assert.Equal(2, draft.VersionNumber);
        Assert.Equal(published.BpmnXml, (await ReadVersionAsync(winner)).BpmnXml);
    }

    [Fact]
    public async Task SetActive_DisablesDefinitionAndPreservesExistingVersions()
    {
        var published = await CreateWorkflowAsync(ValidXml, WorkflowVersionStatus.Published);
        var draft = await CreateNextVersionAsync(published.WorkflowDefinitionId);
        await using var db = OpenContext();
        var service = Service(db);

        await service.SetActiveAsync(published.WorkflowDefinitionId, false);

        var definition = await service.GetByIdAsync(published.WorkflowDefinitionId);
        Assert.NotNull(definition);
        Assert.False(definition.IsActive);
        Assert.Equal(2, definition.Versions.Count);
        Assert.Equal(published, await ReadVersionAsync(published.Id));
        Assert.Equal(draft, await ReadVersionAsync(draft.Id));
    }

    [Fact]
    public async Task GetVersion_PreservesOriginalXmlIncludingWhitespaceAndComments()
    {
        var xml = "<?xml version=\"1.0\"?>\r\n<!-- exact XML -->\r\n" + ValidXml + "\r\n";
        var version = await CreateWorkflowAsync(xml);

        Assert.Equal(xml, (await ReadVersionAsync(version.Id)).BpmnXml);
    }

    private AppDbContext OpenContext(IInterceptor? interceptor = null)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_directory, "workflows.db"),
            Pooling = false,
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection.ToString());
        if (interceptor is not null)
            options.AddInterceptors(interceptor);
        return new AppDbContext(options.Options);
    }

    private static WorkflowService Service(AppDbContext db) =>
        new(
            new WorkflowRepository(db, new WorkflowTaskAccess(db)),
            new BpmnParser(new BpmnValidator())
        );

    private async Task<WorkflowVersionDto> CreateWorkflowAsync(
        string xml,
        WorkflowVersionStatus status = WorkflowVersionStatus.Draft
    )
    {
        await using var db = OpenContext();
        var service = Service(db);
        var id = await service.CreateAsync(
            _userId,
            new("Test workflow", "Testing version management", xml)
        );
        var version = await db.WorkflowVersions.SingleAsync(item =>
            item.WorkflowDefinitionId == id
        );
        if (status != WorkflowVersionStatus.Draft)
        {
            // Set up existing history independently of the incomplete publish validation.
            version.Status = status;
            version.PublishedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        return await ReadVersionAsync(version.Id);
    }

    private async Task<WorkflowVersionDto> CreateNextVersionAsync(Guid definitionId)
    {
        await using var db = OpenContext();
        var id = await Service(db).CreateVersionAsync(definitionId, _userId);
        return await ReadVersionAsync(id);
    }

    private async Task<WorkflowVersionDto> ReadVersionAsync(Guid id)
    {
        await using var db = OpenContext();
        return Assert.IsType<WorkflowVersionDto>(await Service(db).GetVersionAsync(id));
    }

    private async Task<IReadOnlyList<WorkflowVersionSummaryDto>> ReadVersionsAsync(
        Guid definitionId
    )
    {
        await using var db = OpenContext();
        return Assert
            .IsType<WorkflowDefinitionDto>(await Service(db).GetByIdAsync(definitionId))
            .Versions;
    }

    private async Task<Guid?> TryCreateDraftAsync(AppDbContext db, Guid definitionId)
    {
        try
        {
            return await Service(db).CreateVersionAsync(definitionId, _userId);
        }
        catch (DbUpdateException error) when (SqliteWriteConflict.IsCompetingDraftInsert(error))
        {
            return null; // The database rejected the competing insert with a unique constraint violation.
        }
    }

    private sealed class ConcurrentDraftInsertGate : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            // Both requests must pass the existing draft check before either insert is allowed.
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothReady.TrySetResult();
            await _bothReady.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return result;
        }
    }
}
