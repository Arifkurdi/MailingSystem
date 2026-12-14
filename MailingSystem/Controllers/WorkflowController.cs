using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.ViewModel;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[DevelopmentWorkflow]
[AutoValidateAntiforgeryToken]
public class WorkflowController(
    IWorkflowService workflows, ICurrentUser currentUser) : Controller
{
    private const string DefaultBpmnXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                          xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                          xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                          id="Definitions_1" targetNamespace="urn:mailing-system:workflow">
          <bpmn:process id="Process_1" isExecutable="true">
            <bpmn:startEvent id="StartEvent_1" />
          </bpmn:process>
          <bpmndi:BPMNDiagram id="Diagram_1">
            <bpmndi:BPMNPlane id="Plane_1" bpmnElement="Process_1">
              <bpmndi:BPMNShape id="StartEvent_1_di" bpmnElement="StartEvent_1">
                <dc:Bounds x="150" y="150" width="36" height="36" />
              </bpmndi:BPMNShape>
            </bpmndi:BPMNPlane>
          </bpmndi:BPMNDiagram>
        </bpmn:definitions>
        """;

    [HttpGet("/Workflow")]
    public async Task<IActionResult> Index(string? search)
    {
        var definitions = await workflows.GetAllAsync();
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            definitions = definitions.Where(workflow =>
                workflow.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        }

        return View(new WorkflowIndexViewModel(definitions, search));
    }

    [HttpGet]
    public IActionResult Create() => View(new CreateWorkflowViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CreateWorkflowViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        try
        {
            var id = await workflows.CreateAsync(currentUser.UserId,
                new CreateWorkflowDto(model.Name, model.Description, DefaultBpmnXml));
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ValidationException error)
        {
            ModelState.AddModelError(string.Empty, error.Message);
            return View(model);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        var workflow = await workflows.GetByIdAsync(id);
        return workflow is null ? NotFound() : View(workflow);
    }

    [HttpGet]
    public async Task<IActionResult> Designer(Guid? id)
    {
        if (id is null)
            return RedirectToAction(nameof(Index));

        var version = await workflows.GetVersionAsync(id.Value);
        if (version is null)
            return NotFound();

        var workflow = await workflows.GetByIdAsync(version.WorkflowDefinitionId);
        if (workflow is null)
            return NotFound();

        return View(new WorkflowDesignerViewModel(workflow.Id, version.Id, workflow.Name,
            version.VersionNumber, version.Status));
    }
}
