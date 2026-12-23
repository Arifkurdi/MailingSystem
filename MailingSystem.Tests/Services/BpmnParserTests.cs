using System.Xml.Linq;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Workflows.Models;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;

namespace MailingSystem.Tests.Services;

public class BpmnParserTests
{
    private static readonly XNamespace Bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";
    private static readonly XNamespace Project = "urn:project:workflow:1";
    private static readonly XNamespace Diagram = "http://www.omg.org/spec/BPMN/20100524/DI";
    private static readonly Guid EmployeeId = Guid.Parse("059102af-d66b-495b-b8aa-56cefdf92628");
    private static readonly string ResignationXml = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "resignation-workflow.bpmn")
    );
    private readonly BpmnParser _parser = new(new BpmnValidator());

    [Fact]
    public void Parse_ResignationExportNavigatesAllBranches()
    {
        var graph = _parser.Parse(ResignationXml);

        Assert.Equal("Resignation", graph.ProcessId);
        Assert.Equal(9, graph.Nodes.Count());
        var flows = graph.Nodes.SelectMany(node => graph.GetOutgoingFlows(node.Id)).ToArray();
        Assert.Equal(10, flows.Length);
        Assert.Equal(6, flows.Count(flow => flow.Condition is not null));
        Assert.Equal(WorkflowNodeType.StartEvent, graph.StartNode.Type);
        Assert.Empty(graph.GetIncomingFlows(graph.StartNode.Id));

        var hr = graph.GetNextNode(graph.StartNode.Id);
        var it = AssertDecision(graph, hr, "HRApproval", "HRDecision", "ITApproval", 1);
        var finance = AssertDecision(graph, it, "ITApproval", "ITDecision", "FinanceApproval", 2);
        var approved = AssertDecision(
            graph,
            finance,
            "FinanceApproval",
            "FinanceDecision",
            "ApprovedEnd",
            3
        );
        Assert.Equal(WorkflowTaskOutcome.Approved, approved.EndOutcome);
        Assert.Equal(WorkflowNodeType.EndEvent, approved.Type);
        Assert.Empty(graph.GetOutgoingFlows(approved.Id));
        Assert.Equal(3, graph.GetIncomingFlows("RejectedEnd").Count);
    }

    [Fact]
    public void Parse_SequentialWorkflowWithoutDiagramResolvesUserAndEnd()
    {
        var graph = _parser.Parse(BpmnTestDiagrams.Sequential(EmployeeId));
        var review = graph.GetNextNode("start");

        Assert.Equal("review", review.Name);
        Assert.Equal(
            new TaskAssignment(AssignmentType.User, UserId: EmployeeId),
            review.Assignment
        );
        Assert.Equal(WorkflowTaskOutcome.Approved, graph.GetNextNode(review.Id).EndOutcome);
        Assert.Throws<InvalidOperationException>(() =>
            graph.ResolveGateway(review.Id, WorkflowTaskOutcome.Approved)
        );
        Assert.Throws<InvalidOperationException>(() => graph.GetNode("REVIEW"));
        Assert.Throws<InvalidOperationException>(() => graph.GetNextNode("end"));
    }

    [Fact]
    public void Parse_UsesNamespaceUrisForNodesExtensionsAndConditionType()
    {
        var xml = ResignationXml
            .Replace("xmlns:bpmn=", "xmlns:model=")
            .Replace("bpmn:", "model:")
            .Replace("xmlns:project=", "xmlns:custom=")
            .Replace("project:", "custom:")
            .Replace("urn:custom:", "urn:project:");

        var graph = _parser.Parse(xml);
        Assert.Equal(
            "ITApproval",
            graph.ResolveGateway("HRDecision", WorkflowTaskOutcome.Approved).Id
        );
        Assert.Equal(WorkflowTaskOutcome.Rejected, graph.GetNode("RejectedEnd").EndOutcome);
    }

    [Fact]
    public void Parse_MergeFollowsSingleUnconditionalFlow()
    {
        var xml = ChangeResignation(process =>
        {
            foreach (
                var flow in process
                    .Elements(Bpmn + "sequenceFlow")
                    .Where(flow => (string?)flow.Attribute("targetRef") == "RejectedEnd")
            )
                flow.SetAttributeValue("targetRef", "Merge");

            process.Add(
                new XElement(Bpmn + "exclusiveGateway", new XAttribute("id", "Merge")),
                new XElement(
                    Bpmn + "sequenceFlow",
                    new XAttribute("id", "Finish"),
                    new XAttribute("sourceRef", "Merge"),
                    new XAttribute("targetRef", "RejectedEnd")
                )
            );
        });
        var graph = _parser.Parse(xml);

        Assert.Equal(3, graph.GetIncomingFlows("Merge").Count);
        Assert.Equal("RejectedEnd", graph.GetNextNode("Merge").Id);
        Assert.Equal("RejectedEnd", graph.ResolveGateway("Merge", WorkflowTaskOutcome.Rejected).Id);
        Assert.Throws<InvalidOperationException>(() => graph.GetNextNode("HRDecision"));
    }

    [Theory]
    [InlineData("", "must have exactly one assignment")]
    [InlineData(
        """<project:userTaskSettings assignmentType="role" assignedRole="department-manager" />""",
        "requires a valid role ID"
    )]
    [InlineData(
        """<project:userTaskSettings assignmentType="role" assignedRole="c29179c5-72e8-4e94-8a77-82996c463a46" />""",
        "requires a valid department ID"
    )]
    [InlineData(
        """<project:userTaskSettings assignmentType="role" assignedDepartment="c29179c5-72e8-4e94-8a77-82996c463a46" />""",
        "requires a valid role ID"
    )]
    [InlineData(
        """<project:userTaskSettings assignmentType="department" assignedDepartment="c29179c5-72e8-4e94-8a77-82996c463a46" assignedUser="c29179c5-72e8-4e94-8a77-82996c463a46" />""",
        "invalid assignment configuration"
    )]
    [InlineData(
        """<project:userTaskSettings assignmentType="user" assignedUser="invalid" />""",
        "requires a valid user ID"
    )]
    [InlineData(
        """<project:userTaskSettings assignmentType="department" assignedDepartment="00000000-0000-0000-0000-000000000000" />""",
        "requires a valid department ID"
    )]
    public void Parse_RejectsUnsupportedOrMissingAssignment(string assignmentXml, string error)
    {
        var xml = BpmnTestDiagrams
            .Sequential(EmployeeId)
            .Replace(
                $"""<project:userTaskSettings assignmentType="user" assignedUser="{EmployeeId:D}" />""",
                assignmentXml
            );
        AssertInvalid(xml, error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_RoleAssignmentKeepsAllIds(bool specific)
    {
        var department = Guid.NewGuid();
        var role = Guid.NewGuid();
        var user = specific ? $" assignedUser=\"{EmployeeId}\"" : "";
        var xml = BpmnTestDiagrams
            .Sequential(EmployeeId)
            .Replace(
                $"assignmentType=\"user\" assignedUser=\"{EmployeeId}\"",
                $"assignmentType=\"role\" assignedDepartment=\"{department}\" assignedRole=\"{role}\"{user}"
            );

        Assert.Equal(
            new TaskAssignment(AssignmentType.Role, specific ? EmployeeId : null, department, role),
            _parser.Parse(xml).GetNode("review").Assignment
        );
    }

    [Fact]
    public void Parse_RejectsRoleAttributesOnUserAssignments()
    {
        var xml = BpmnTestDiagrams
            .Sequential(EmployeeId)
            .Replace(
                $"assignedUser=\"{EmployeeId}\"",
                $"assignedUser=\"{EmployeeId}\" assignedRole=\"obsolete-label\""
            );
        AssertInvalid(xml, "requires a valid role ID");
    }

    [Theory]
    [InlineData("unknown", "requires an approved or rejected outcome")]
    [InlineData(null, "must have exactly one outcome setting")]
    public void Parse_RequiresExplicitRecognizedEndOutcome(string? outcome, string error)
    {
        var xml = ChangeResignation(process =>
        {
            var settings = process.Descendants(Project + "endEventSettings").First();
            if (outcome is null)
                settings.Remove();
            else
                settings.SetAttributeValue("outcome", outcome);
        });
        AssertInvalid(xml, error);
    }

    [Theory]
    [InlineData("urn:external", "{}", "unsupported condition language")]
    [InlineData("urn:project:workflow:conditions:1", "{", "contains invalid JSON")]
    [InlineData("urn:project:workflow:conditions:1", "[]", "requires AND and exactly one rule")]
    [InlineData(
        "urn:project:workflow:conditions:1",
        """{"combine":"and","rules":[{},{}]}""",
        "requires AND and exactly one rule"
    )]
    public void Parse_RejectsUnsupportedCondition(string language, string body, string error)
    {
        var xml = ChangeResignation(process =>
        {
            var expression = process.Descendants(Bpmn + "conditionExpression").First();
            expression.SetAttributeValue("language", language);
            expression.Value = body;
        });
        AssertInvalid(xml, error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_RejectsDuplicateOrMissingDecisionOutcome(bool removeCondition)
    {
        var xml = ChangeResignation(process =>
        {
            var flow = Element(process, "sequenceFlow", "HRDecline");
            var expression = flow.Element(Bpmn + "conditionExpression")!;
            if (removeCondition)
                expression.Remove();
            else
                expression.Value = expression.Value.Replace("rejected", "approved");
        });
        AssertInvalid(
            xml,
            "Decision gateway HRDecision requires one approved and one rejected branch."
        );
    }

    [Fact]
    public void Parse_RejectsGatewayWithMultipleIncomingFlows()
    {
        var xml = ChangeResignation(process =>
        {
            Element(process, "sequenceFlow", "HRAccept")
                .SetAttributeValue("targetRef", "ITDecision");
            Element(process, "sequenceFlow", "HRDecline")
                .SetAttributeValue("targetRef", "ITApproval");
        });
        AssertInvalid(
            xml,
            "Decision gateway ITDecision must have one incoming flow from a user task."
        );
    }

    [Fact]
    public void Parse_RejectsConditionOnOrdinaryFlow()
    {
        var xml = ChangeResignation(process =>
        {
            var expression = process.Descendants(Bpmn + "conditionExpression").First();
            Element(process, "sequenceFlow", "Begin").Add(new XElement(expression));
        });
        AssertInvalid(xml, "Flow Begin can only have a condition on a decision gateway branch.");
    }

    [Theory]
    [InlineData("startEvent", "timerEventDefinition")]
    [InlineData("endEvent", "terminateEventDefinition")]
    [InlineData("userTask", "standardLoopCharacteristics")]
    [InlineData("userTask", "multiInstanceLoopCharacteristics")]
    [InlineData("userTask", "script")]
    public void Parse_RejectsUnsupportedNestedBehavior(string owner, string behavior)
    {
        var xml = ChangeResignation(process =>
            process.Element(Bpmn + owner)!.Add(new XElement(Bpmn + behavior))
        );
        AssertInvalid(xml, $"Unsupported behavior '{behavior}'");
    }

    [Fact]
    public void Parse_RejectsUnknownExecutionExtension()
    {
        var xml = ChangeResignation(process =>
            process
                .Descendants(Bpmn + "extensionElements")
                .First()
                .Add(new XElement(Project + "listener"))
        );
        AssertInvalid(xml, "Unsupported extension 'listener'");
    }

    [Fact]
    public void Parse_RejectsInvalidSequenceReference()
    {
        var xml = ChangeResignation(process =>
            Element(process, "sequenceFlow", "Begin").SetAttributeValue("targetRef", "missing")
        );
        var diagnostic = Assert.Single(
            Assert.Throws<WorkflowValidationException>(() => _parser.Parse(xml)).Result.Errors
        );
        Assert.Contains("Invalid sequence flow", diagnostic.Message);
        Assert.Equal("Begin", diagnostic.ElementId);
    }

    [Fact]
    public void Parse_RejectsReachableCycle()
    {
        var xml = ChangeResignation(process =>
            Element(process, "sequenceFlow", "ITDecline")
                .SetAttributeValue("targetRef", "HRApproval")
        );
        AssertInvalid(xml, "Workflow cycles are not supported.");
    }

    [Fact]
    public void Parse_RejectsMalformedXml()
    {
        AssertInvalid("<definitions>", "Invalid BPMN XML.");
    }

    private static WorkflowNode AssertDecision(
        WorkflowGraph graph,
        WorkflowNode task,
        string taskId,
        string gatewayId,
        string approvedId,
        int department
    )
    {
        Assert.Equal(taskId, task.Id);
        Assert.Equal(WorkflowNodeType.UserTask, task.Type);
        Assert.Equal(
            new TaskAssignment(
                AssignmentType.Department,
                DepartmentId: Guid.Parse($"00000000-0000-0000-0000-{department:D12}")
            ),
            task.Assignment
        );
        var gateway = graph.GetNextNode(taskId);
        Assert.Equal(gatewayId, gateway.Id);
        var rejected = graph.ResolveGateway(gatewayId, WorkflowTaskOutcome.Rejected);
        Assert.Equal("RejectedEnd", rejected.Id);
        Assert.Equal(WorkflowTaskOutcome.Rejected, rejected.EndOutcome);
        var approved = graph.ResolveGateway(gatewayId, WorkflowTaskOutcome.Approved);
        Assert.Equal(approvedId, approved.Id);
        return approved;
    }

    private static string ChangeResignation(Action<XElement> change)
    {
        var document = XDocument.Parse(ResignationXml);
        document.Root!.Elements(Diagram + "BPMNDiagram").Remove();
        change(document.Root.Element(Bpmn + "process")!);
        return document.ToString();
    }

    private static XElement Element(XElement process, string type, string id) =>
        process.Elements(Bpmn + type).Single(element => (string?)element.Attribute("id") == id);

    private void AssertInvalid(string xml, string expected) =>
        Assert.Contains(
            Assert.Throws<WorkflowValidationException>(() => _parser.Parse(xml)).Result.Errors,
            error => error.Message.Contains(expected, StringComparison.Ordinal)
        );
}
