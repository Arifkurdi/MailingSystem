using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Xml.Linq;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Workflows.Models;
using MailingSystem.Infrastructure.Workflows.Validation;

namespace MailingSystem.Infrastructure.Workflows.Parsing;

public class BpmnParser(BpmnValidator validator)
{
    private static readonly XNamespace Bpmn = BpmnValidator.Bpmn;
    private static readonly XNamespace Project = BpmnValidator.Project;
    private const string ConditionLanguage = "urn:project:workflow:conditions:1";

    public WorkflowGraph Parse(string xml)
    {
        var result = Validate(xml, out var graph);
        if (!result.IsValid)
            throw new WorkflowValidationException(result);

        return graph!;
    }

    internal WorkflowValidationResult Validate(string xml, out WorkflowGraph? graph)
    {
        graph = null;

        var structural = validator.Validate(xml, out var document);
        if (!structural.IsValid)
            return structural;

        var process = document!.Root!.Element(Bpmn + "process")!;
        var errors = new List<WorkflowValidationError>();
        var nodes = new List<WorkflowNode>();
        var flows = new List<SequenceFlow>();

        foreach (var element in process.Elements())
        {
            try
            {
                if (BpmnValidator.IsExecutableNode(element))
                    nodes.Add(ParseNode(element));
                else if (element.Name == Bpmn + "sequenceFlow")
                    flows.Add(ParseFlow(element));
            }
            catch (ValidationException error)
            {
                AddError((string)element.Attribute("id")!, error.Message);
            }
        }

        if (errors.Count == 0)
        {
            var candidate = new WorkflowGraph((string)process.Attribute("id")!, nodes, flows);
            ValidateTransitions(candidate, AddError);
            if (errors.Count == 0)
                graph = candidate;
        }

        return new WorkflowValidationResult(errors);

        void AddError(string id, string message) => errors.Add(new(message, id));
    }

    private static WorkflowNode ParseNode(XElement element)
    {
        var id = (string)element.Attribute("id")!;
        var name = (string?)element.Attribute("name") ?? id;
        return element.Name.LocalName switch
        {
            "startEvent" => new(id, name, WorkflowNodeType.StartEvent),
            "endEvent" => new(
                id,
                name,
                WorkflowNodeType.EndEvent,
                EndOutcome: ParseEndOutcome(element, id)
            ),
            "userTask" => new(
                id,
                name,
                WorkflowNodeType.UserTask,
                Assignment: ParseAssignment(element, id)
            ),
            "exclusiveGateway" => new(
                id,
                name,
                WorkflowNodeType.ExclusiveGateway,
                DefaultFlowId: (string?)element.Attribute("default")
            ),
            _ => throw new ValidationException($"Unsupported node '{id}'."),
        };
    }

    private static TaskAssignment ParseAssignment(XElement element, string taskId)
    {
        var settings = element
            .Elements(Bpmn + "extensionElements")
            .Elements(Project + "userTaskSettings")
            .ToList();
        if (settings.Count != 1)
            throw new ValidationException($"User task {taskId} must have exactly one assignment.");

        var assignment = settings[0];
        var type = (string?)assignment.Attribute("assignmentType");
        var userId = ReadGuid("assignedUser", "user");
        var departmentId = ReadGuid("assignedDepartment", "department");
        var roleId = ReadGuid("assignedRole", "role");
        return type switch
        {
            "user" when userId is null => throw InvalidId("user"),
            "department" or "role" when departmentId is null => throw InvalidId("department"),
            "role" when roleId is null => throw InvalidId("role"),
            "user" when departmentId is null && roleId is null => new(
                AssignmentType.User,
                UserId: userId
            ),
            "department" when userId is null && roleId is null => new(
                AssignmentType.Department,
                DepartmentId: departmentId
            ),
            "role" => new(AssignmentType.Role, userId, departmentId, roleId),
            _ => throw new ValidationException(
                $"User task {taskId} has an invalid assignment configuration."
            ),
        };

        Guid? ReadGuid(string attribute, string target)
        {
            var value = (string?)assignment.Attribute(attribute);
            if (string.IsNullOrWhiteSpace(value))
                return null;
            return Guid.TryParse(value, out var id) && id != Guid.Empty
                ? id
                : throw InvalidId(target);
        }

        ValidationException InvalidId(string target) =>
            new($"User task {taskId} requires a valid {target} ID.");
    }

    private static WorkflowTaskOutcome ParseEndOutcome(XElement element, string id)
    {
        var settings = element
            .Elements(Bpmn + "extensionElements")
            .Elements(Project + "endEventSettings")
            .ToList();
        if (settings.Count != 1)
            throw new ValidationException($"End event {id} must have exactly one outcome setting.");

        return (string?)settings[0].Attribute("outcome") switch
        {
            "approved" => WorkflowTaskOutcome.Approved,
            "rejected" => WorkflowTaskOutcome.Rejected,
            _ => throw new ValidationException(
                $"End event {id} requires an approved or rejected outcome."
            ),
        };
    }

    private static SequenceFlow ParseFlow(XElement element)
    {
        var id = (string)element.Attribute("id")!;
        var expressions = element.Elements(Bpmn + "conditionExpression").ToList();
        if (expressions.Count > 1)
            throw new ValidationException($"Flow {id} must have at most one condition expression.");

        return new SequenceFlow(
            id,
            (string)element.Attribute("sourceRef")!,
            (string)element.Attribute("targetRef")!,
            expressions.Count == 0 ? null : ParseCondition(expressions[0], id)
        );
    }

    private static WorkflowCondition ParseCondition(XElement expression, string id)
    {
        if ((string?)expression.Attribute("language") != ConditionLanguage)
            throw new ValidationException($"Flow {id} uses an unsupported condition language.");

        try
        {
            using var document = JsonDocument.Parse(expression.Value);
            var root = document.RootElement;
            if (
                GetString(root, "combine") != "and"
                || !root.TryGetProperty("rules", out var rules)
                || rules.ValueKind != JsonValueKind.Array
                || rules.GetArrayLength() != 1
            )
            {
                throw new ValidationException(
                    $"Condition for flow {id} requires AND and exactly one rule."
                );
            }

            var rule = rules[0];
            if (GetString(rule, "field") != "decision" || GetString(rule, "operator") != "equals")
                throw new ValidationException(
                    $"Condition for flow {id} must compare the task decision using equals."
                );

            return GetString(rule, "value") switch
            {
                "approved" => new(WorkflowTaskOutcome.Approved),
                "rejected" => new(WorkflowTaskOutcome.Rejected),
                _ => throw new ValidationException(
                    $"Condition for flow {id} requires an approved or rejected decision."
                ),
            };
        }
        catch (JsonException)
        {
            throw new ValidationException($"Condition for flow {id} contains invalid JSON.");
        }
    }

    private static string? GetString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static void ValidateTransitions(WorkflowGraph graph, Action<string, string> addError)
    {
        foreach (var node in graph.Nodes)
        {
            var outgoing = graph.GetOutgoingFlows(node.Id);
            if (node.Type != WorkflowNodeType.ExclusiveGateway || outgoing.Count == 1)
            {
                foreach (var flow in outgoing.Where(flow => flow.Condition is not null))
                    addError(
                        flow.Id,
                        $"Flow {flow.Id} can only have a condition on a decision gateway branch."
                    );
            }

            if (node.Type != WorkflowNodeType.ExclusiveGateway)
                continue;

            if (node.DefaultFlowId is not null)
                addError(node.Id, $"Gateway {node.Id} cannot have a default flow.");

            if (outgoing.Count == 1)
                continue;

            var incoming = graph.GetIncomingFlows(node.Id);
            if (
                incoming.Count != 1
                || graph.GetNode(incoming[0].SourceId).Type != WorkflowNodeType.UserTask
            )
                addError(
                    node.Id,
                    $"Decision gateway {node.Id} must have one incoming flow from a user task."
                );

            if (
                outgoing.Count != 2
                || outgoing.Count(flow =>
                    flow.Condition?.ExpectedOutcome == WorkflowTaskOutcome.Approved
                ) != 1
                || outgoing.Count(flow =>
                    flow.Condition?.ExpectedOutcome == WorkflowTaskOutcome.Rejected
                ) != 1
            )
            {
                addError(
                    node.Id,
                    $"Decision gateway {node.Id} requires one approved and one rejected branch."
                );
            }
        }
    }
}
