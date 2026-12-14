using System.Xml.Linq;
using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.ViewModel;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Tests.Controllers;

public class WorkflowControllerTests
{
    [Fact]
    public async Task Designer_ForPublishedVersion_ReturnsReadOnlyModel()
    {
        var service = new WorkflowServiceStub();
        var result = Assert.IsType<ViewResult>(await new WorkflowController(service, new StubCurrentUser()).Designer(service.Version.Id));
        var model = Assert.IsType<WorkflowDesignerViewModel>(result.Model);
        Assert.Equal(service.Version.Id, model.VersionId);
        Assert.True(model.IsReadOnly);
    }

    [Fact]
    public async Task Create_SuppliesServerOwnedDiagramWithAnExecutableProcessAndLayout()
    {
        var service = new WorkflowServiceStub();
        var user = new StubCurrentUser();
        var controller = new WorkflowController(service, user);

        var result = Assert.IsType<RedirectToActionResult>(await controller.Create(new CreateWorkflowViewModel
        {
            Name = "Resignation",
            Description = "Review a resignation request",
        }));

        Assert.Equal(nameof(WorkflowController.Details), result.ActionName);
        Assert.Equal(user.UserId, service.CreatorId);
        var create = Assert.IsType<CreateWorkflowDto>(service.CreateRequest);
        Assert.Equal("Resignation", create.Name);
        var document = XDocument.Parse(create.BpmnXml);
        XNamespace bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";
        XNamespace di = "http://www.omg.org/spec/BPMN/20100524/DI";
        Assert.Equal("true", (string?)Assert.Single(document.Descendants(bpmn + "process")).Attribute("isExecutable"));
        Assert.Single(document.Descendants(bpmn + "startEvent"));
        Assert.Single(document.Descendants(di + "BPMNShape"));
    }

    [Fact]
    public async Task Api_ValidateAndRejectedPublishReturnTheSameDiagnostics()
    {
        var service = new WorkflowServiceStub
        {
            Validation = new([new("Task cannot reach an end.", "review"), new("Invalid user task.", "review")]),
        };
        var controller = new WorkflowApiController(service, new StubCurrentUser());

        var validation = Assert.IsType<OkObjectResult>(await controller.Validate(service.Version.Id));
        var publish = Assert.IsType<BadRequestObjectResult>(
            await controller.Publish(service.Version.Id, new(service.Version.Version)));

        Assert.Equal(service.Validation, Assert.IsType<WorkflowValidationResult>(validation.Value));
        Assert.Equal(service.Validation, Assert.IsType<WorkflowValidationResult>(publish.Value));
    }

    [Fact]
    public async Task TemplatesRequireAnActiveCurrentEmployee()
    {
        var actor = new StubCurrentUser();
        var template = new PublishedWorkflowDto(Guid.NewGuid(), Guid.NewGuid(), "Resignation", null, 1);
        var workflows = new WorkflowServiceStub { Templates = [template] };
        var inactive = new WorkflowTemplatesController(workflows, new StubUserDirectory(), actor);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await inactive.GetAll()).StatusCode);

        var employee = new UserDto(actor.UserId, "Employee", "employee@example.test", Guid.NewGuid(), "HR");
        var active = new WorkflowTemplatesController(workflows, new StubUserDirectory(employee), actor);
        var result = Assert.IsType<OkObjectResult>(await active.GetAll());
        Assert.Equal(template, Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<PublishedWorkflowDto>>(result.Value)));
    }

    private sealed class WorkflowServiceStub : IWorkflowService
    {
        public WorkflowVersionDto Version { get; } = new(Guid.NewGuid(), Guid.NewGuid(), 2, "<stored />",
            WorkflowVersionStatus.Published, Guid.NewGuid());
        public CreateWorkflowDto? CreateRequest { get; private set; }
        public Guid? CreatorId { get; private set; }
        public WorkflowValidationResult Validation { get; init; } = new([]);
        public IReadOnlyList<PublishedWorkflowDto> Templates { get; init; } = [];

        public Task<Guid> CreateAsync(Guid userId, CreateWorkflowDto dto)
        {
            CreateRequest = dto;
            CreatorId = userId;
            return Task.FromResult(Version.WorkflowDefinitionId);
        }

        public Task<WorkflowVersionDto?> GetVersionAsync(Guid versionId) =>
            Task.FromResult<WorkflowVersionDto?>(versionId == Version.Id ? Version : null);

        public Task<WorkflowDefinitionDto?> GetByIdAsync(Guid definitionId) =>
            Task.FromResult<WorkflowDefinitionDto?>(new(definitionId, "Resignation", null, true, "Administrator",
                DateTime.UtcNow, []));

        public Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync() => throw new NotSupportedException();
        public Task<IReadOnlyList<PublishedWorkflowDto>> GetPublishedAsync() => Task.FromResult(Templates);
        public Task<Guid> SaveDraftAsync(Guid versionId, SaveWorkflowDraftDto dto) => throw new NotSupportedException();
        public Task<Guid> CreateVersionAsync(Guid definitionId, Guid userId) => throw new NotSupportedException();
        public Task<WorkflowValidationResult> ValidateAsync(Guid versionId) => Task.FromResult(Validation);
        public Task<WorkflowValidationResult> PublishAsync(Guid versionId, Guid expectedVersion) =>
            Task.FromResult(Validation);
        public Task SetActiveAsync(Guid definitionId, bool isActive) => throw new NotSupportedException();
    }
}
