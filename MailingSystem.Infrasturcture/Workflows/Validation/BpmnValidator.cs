using System.ComponentModel.DataAnnotations;
using System.Xml;
using System.Xml.Linq;
using MailingSystem.Core.DTOs;

namespace MailingSystem.Infrastructure.Workflows.Validation;

public class BpmnValidator
{
    internal static readonly XNamespace Bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";
    internal static readonly XNamespace Project = "urn:project:workflow:1";
    private static readonly XNamespace Diagram = "http://www.omg.org/spec/BPMN/20100524/DI";
    private static readonly XName XmlSchemaType = XName.Get(
        "type",
        "http://www.w3.org/2001/XMLSchema-instance"
    );

    private static readonly HashSet<string> SupportedNodes = new()
    {
        "startEvent",
        "endEvent",
        "userTask",
        "exclusiveGateway",
    };

    private static readonly HashSet<string> MetadataElements = new()
    {
        "documentation",
        "extensionElements",
        "laneSet",
    };

    public static XDocument Parse(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            throw new ValidationException("BPMN XML is required.");
        }

        if (xml.Length > 1_000_000)
        {
            throw new ValidationException("BPMN document is too large.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 1_000_000,
        };

        try
        {
            using var input = new StringReader(xml);

            using var reader = XmlReader.Create(input, settings);

            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw new ValidationException("Invalid BPMN XML.");
        }
    }

    // BPMN process is fundamentally a directed graph.
    public WorkflowValidationResult Validate(string xml) => Validate(xml, out _);

    internal static bool IsExecutableNode(XElement element) =>
        element.Name.Namespace == Bpmn && SupportedNodes.Contains(element.Name.LocalName);

    internal WorkflowValidationResult Validate(string xml, out XDocument? document)
    {
        var errors = new List<WorkflowValidationError>();
        document = null;

        try
        {
            document = Parse(xml);
        }
        catch (ValidationException ex)
        {
            errors.Add(new(ex.Message));
            return new WorkflowValidationResult(errors);
        }

        if (document.Root?.Name != Bpmn + "definitions")
        {
            errors.Add(new("Invalid BPMN definitions element."));
            return new WorkflowValidationResult(errors);
        }

        var processes = document.Root.Elements(Bpmn + "process").ToList();
        if (processes.Count != 1)
        {
            errors.Add(new("Exactly one process is required."));
            return new WorkflowValidationResult(errors);
        }

        var process = processes[0];
        foreach (var element in document.Root.Elements())
        {
            if (
                element != process
                && element.Name != Diagram + "BPMNDiagram"
                && element.Name != Bpmn + "documentation"
            )
                AddError(element, $"Unsupported definitions element: {element.Name.LocalName}.");
        }

        if ((string?)process.Attribute("isExecutable") != "true")
        {
            AddError(process, "The process must be executable.");
        }

        if (string.IsNullOrWhiteSpace((string?)process.Attribute("id")))
            errors.Add(new("The process must have an ID."));

        ValidateAttributes(process, AddError, "id", "name", "isExecutable");

        var elements = process.Elements().ToList();
        foreach (var element in elements)
        {
            if (IsExecutableNode(element) || element.Name == Bpmn + "sequenceFlow")
            {
                ValidateFlowElement(element, AddError);
                continue;
            }

            if (element.Name.Namespace == Bpmn && MetadataElements.Contains(element.Name.LocalName))
            {
                if (element.Name == Bpmn + "extensionElements")
                    ValidateExtensions(process, element, Project + "processSettings", AddError);
                else if (element.Name == Bpmn + "laneSet")
                    ValidateLanes(element, AddError);
                continue;
            }

            AddError(element, $"Unsupported element: {element.Name.LocalName}.");
        }

        var nodes = elements.Where(IsExecutableNode).ToList();

        var flows = process.Elements(Bpmn + "sequenceFlow").ToList();
        var starts = nodes.Where(n => n.Name == Bpmn + "startEvent").ToList();
        var ends = nodes.Where(n => n.Name == Bpmn + "endEvent").ToList();
        var tasks = nodes.Where(n => n.Name == Bpmn + "userTask").ToList();

        if (starts.Count != 1)
            errors.Add(new("Exactly one start event is required."));

        if (ends.Count == 0)
            errors.Add(new("At least one end event is required."));

        if (tasks.Count == 0)
            errors.Add(new("At least one user task is required."));

        var ids = new HashSet<string>();

        foreach (var element in nodes.Concat(flows))
        {
            var id = (string?)element.Attribute("id");
            if (string.IsNullOrWhiteSpace(id))
            {
                errors.Add(new("A workflow element has no ID."));
            }
            else if (!ids.Add(id))
            {
                errors.Add(new($"Duplicate element ID: {id}."));
            }
        }

        if (errors.Count > 0)
            return new WorkflowValidationResult(errors);

        ValidateConnections(nodes, flows, starts[0], ends, errors);

        return new WorkflowValidationResult(errors);

        void AddError(XElement element, string message)
        {
            var id = (string?)element.Attribute("id");
            errors.Add(new(message, string.IsNullOrWhiteSpace(id) ? null : id));
        }
    }

    private static void ValidateFlowElement(XElement element, Action<XElement, string> addError)
    {
        var allowedAttributes = element.Name.LocalName switch
        {
            "sequenceFlow" => new[] { "id", "name", "sourceRef", "targetRef" },
            "exclusiveGateway" => new[] { "id", "name", "default", "gatewayDirection" },
            "startEvent" => new[] { "id", "name", "isInterrupting" },
            _ => new[] { "id", "name" },
        };
        ValidateAttributes(element, addError, allowedAttributes);

        foreach (var child in element.Elements())
        {
            if (child.Name == Bpmn + "documentation")
                continue;

            if (
                IsExecutableNode(element)
                && !child.HasElements
                && (child.Name == Bpmn + "incoming" || child.Name == Bpmn + "outgoing")
            )
                continue;

            if (
                child.Name == Bpmn + "conditionExpression"
                && element.Name == Bpmn + "sequenceFlow"
                && !child.HasElements
                && IsFormalExpression(child)
                && child
                    .Attributes()
                    .All(attribute =>
                        attribute.IsNamespaceDeclaration
                        || attribute.Name == "language"
                        || attribute.Name == XmlSchemaType
                    )
            )
                continue;

            if (child.Name == Bpmn + "extensionElements")
            {
                var allowed = element.Name.LocalName switch
                {
                    "userTask" => Project + "userTaskSettings",
                    "endEvent" => Project + "endEventSettings",
                    _ => null,
                };
                ValidateExtensions(element, child, allowed, addError);
                continue;
            }

            addError(
                element,
                $"Unsupported behavior '{child.Name.LocalName}' on element '{(string?)element.Attribute("id")}'."
            );
        }
    }

    private static bool IsFormalExpression(XElement element)
    {
        var type = (string?)element.Attribute(XmlSchemaType);
        if (type is null)
            return true;

        var parts = type.Split(':');
        return parts switch
        {
            ["tFormalExpression"] => element.GetDefaultNamespace() == Bpmn,
            [var prefix, "tFormalExpression"] when prefix.Length > 0 =>
                element.GetNamespaceOfPrefix(prefix) == Bpmn,
            _ => false,
        };
    }

    private static void ValidateExtensions(
        XElement owner,
        XElement container,
        XName? allowed,
        Action<XElement, string> addError
    )
    {
        void Report(XElement _, string message) => addError(owner, message);

        ValidateAttributes(container, Report);
        foreach (var extension in container.Elements())
        {
            if (extension.Name != allowed)
            {
                Report(
                    extension,
                    $"Unsupported extension '{extension.Name.LocalName}' on element '{(string?)owner.Attribute("id")}'."
                );
                continue;
            }

            if (extension.Name == Project + "processSettings")
            {
                ValidateAttributes(
                    extension,
                    Report,
                    "category",
                    "version",
                    "owner",
                    "defaultPriority"
                );
                foreach (var child in extension.Elements())
                {
                    if (child.Name == Project + "variable")
                    {
                        ValidateAttributes(
                            child,
                            Report,
                            "name",
                            "dataType",
                            "defaultValue",
                            "required",
                            "scope"
                        );
                        if (
                            child
                                .Elements()
                                .All(part =>
                                    !part.HasElements
                                    && (
                                        part.Name == Project + "description"
                                        || part.Name == Project + "enumValues"
                                    )
                                )
                        )
                            continue;
                    }
                    else if (child.Name == Project + "tags" && !child.HasElements)
                    {
                        continue;
                    }

                    Report(child, $"Unsupported process setting '{child.Name.LocalName}'.");
                }
                continue;
            }

            if (extension.Name == Project + "userTaskSettings")
                ValidateAttributes(
                    extension,
                    Report,
                    "assignmentType",
                    "assignedUser",
                    "assignedDepartment",
                    "assignedRole"
                );
            else
                ValidateAttributes(extension, Report, "outcome");

            if (extension.HasElements)
                Report(extension, $"Unsupported nested behavior in '{extension.Name.LocalName}'.");
        }
    }

    private static void ValidateLanes(XElement laneSet, Action<XElement, string> addError)
    {
        var pending = new Stack<XElement>(laneSet.Elements());
        while (pending.TryPop(out var child))
        {
            if (child.Name == Bpmn + "documentation")
                continue;

            if (child.Name == Bpmn + "lane" || child.Name == Bpmn + "childLaneSet")
            {
                foreach (var nested in child.Elements())
                    pending.Push(nested);
            }
            else if (child.Name != Bpmn + "flowNodeRef" || child.HasElements)
            {
                addError(laneSet, $"Unsupported lane behavior '{child.Name.LocalName}'.");
            }
        }
    }

    private static void ValidateAttributes(
        XElement element,
        Action<XElement, string> addError,
        params string[] allowed
    )
    {
        foreach (var attribute in element.Attributes())
        {
            if (
                !attribute.IsNamespaceDeclaration
                && (
                    attribute.Name.Namespace != XNamespace.None
                    || !allowed.Contains(attribute.Name.LocalName)
                )
            )
            {
                addError(
                    element,
                    $"Unsupported attribute '{attribute.Name}' on '{element.Name.LocalName}'."
                );
            }
        }
    }

    private static void ValidateConnections(
        List<XElement> nodes,
        List<XElement> flows,
        XElement start,
        List<XElement> ends,
        List<WorkflowValidationError> errors
    )
    {
        var graph = nodes.ToDictionary(n => (string)n.Attribute("id")!, _ => new List<string>());

        var reverseGraph = nodes.ToDictionary(
            n => (string)n.Attribute("id")!,
            _ => new List<string>()
        );

        foreach (var flow in flows)
        {
            var source = (string?)flow.Attribute("sourceRef");
            var target = (string?)flow.Attribute("targetRef");

            if (
                source is null
                || target is null
                || !graph.ContainsKey(source)
                || !graph.ContainsKey(target)
            )
            {
                var id = flow.Attribute("id")!;
                errors.Add(new($"Invalid sequence flow: {id}", id.Value));
                continue;
            }

            graph[source].Add(target);
            reverseGraph[target].Add(source);
        }

        if (errors.Count > 0)
            return;

        var startId = (string)start.Attribute("id")!;
        var endIds = ends.Select(e => (string)e.Attribute("id")!).ToList();
        var reachable = Traverse(graph, new[] { startId });
        var canReachEnd = Traverse(reverseGraph, endIds);

        foreach (var node in nodes)
        {
            var id = (string)node.Attribute("id")!;
            var incoming = reverseGraph[id].Count;
            var outgoing = graph[id].Count;

            if (!reachable.Contains(id))
                errors.Add(new($"Node {id} is unreachable.", id));

            if (!canReachEnd.Contains(id))
                errors.Add(new($"Node {id} cannot reach an end.", id));

            switch (node.Name.LocalName)
            {
                case "startEvent":
                    if (incoming != 0 || outgoing != 1)
                        errors.Add(new($"Invalid start event: {id}.", id));
                    break;

                case "endEvent":
                    if (incoming == 0 || outgoing != 0)
                        errors.Add(new($"Invalid end event: {id}.", id));
                    break;

                case "userTask":
                    if (incoming == 0 || outgoing != 1)
                        errors.Add(new($"Invalid user task: {id}.", id));
                    break;

                case "exclusiveGateway":
                    if (incoming == 0 || outgoing == 0)
                        errors.Add(new($"Invalid gateway: {id}.", id));
                    break;
            }
        }

        if (HasCycle(graph))
        {
            errors.Add(new("Workflow cycles are not supported."));
        }
    }

    // breadth-first search
    private static HashSet<string> Traverse(
        Dictionary<string, List<string>> graph,
        IEnumerable<string> startIds
    )
    {
        var visited = new HashSet<string>();
        var queue = new Queue<string>(startIds);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (!visited.Add(current))
                continue;

            foreach (var next in graph[current])
            {
                queue.Enqueue(next);
            }
        }

        return visited;
    }

    // Kahn's algorithm
    private static bool HasCycle(Dictionary<string, List<string>> graph)
    {
        var degrees = graph.Keys.ToDictionary(id => id, _ => 0);

        foreach (var targets in graph.Values)
        {
            foreach (var target in targets)
                degrees[target]++;
        }

        var queue = new Queue<string>(degrees.Where(x => x.Value == 0).Select(x => x.Key));
        var processed = 0;

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            processed++;
            foreach (var target in graph[current])
            {
                degrees[target]--;

                if (degrees[target] == 0)
                    queue.Enqueue(target);
            }
        }

        return processed != graph.Count;
    }
}
