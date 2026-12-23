using MailingSystem.Infrastructure.Workflows.Validation;

namespace MailingSystem.Tests.Services;

public class BpmnValidatorTests
{
    private readonly BpmnValidator _validator = new();

    private const string Start = """<startEvent id="start" />""";
    private const string Task = """<userTask id="review" />""";
    private const string End = """<endEvent id="end" />""";
    private const string FirstFlow =
        """<sequenceFlow id="first" sourceRef="start" targetRef="review" />""";
    private const string LastFlow =
        """<sequenceFlow id="last" sourceRef="review" targetRef="end" />""";
    private const string SequentialProcess = Start + Task + End + FirstFlow + LastFlow;

    [Theory]
    [InlineData("<definitions>")]
    [InlineData("""<!DOCTYPE definitions [<!ELEMENT definitions ANY>]><definitions />""")]
    public void Validate_RejectsInvalidXmlAndDtd(string xml)
    {
        var result = _validator.Validate(xml);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal("Invalid BPMN XML.", error.Message);
        Assert.Null(error.ElementId);
    }

    [Fact]
    public void Validate_RejectsOversizedXml()
    {
        var xml = BpmnTestDiagrams.Process(
            $"<!--{new string('x', 1_000_000)}-->{SequentialProcess}"
        );

        Assert.Equal(
            "BPMN document is too large.",
            Assert.Single(_validator.Validate(xml).Errors).Message
        );
    }

    [Theory]
    [InlineData(Task + End + FirstFlow + LastFlow, "Exactly one start event is required.")]
    [InlineData(
        SequentialProcess + """<startEvent id="other-start" />""",
        "Exactly one start event is required."
    )]
    [InlineData(Start + Task + FirstFlow + LastFlow, "At least one end event is required.")]
    [InlineData(
        SequentialProcess + """<userTask id="review" />""",
        "Duplicate element ID: review."
    )]
    [InlineData(
        Start
            + Task
            + End
            + FirstFlow
            + """<sequenceFlow id="broken" sourceRef="review" targetRef="missing" />""",
        "Invalid sequence flow: id=\"broken\""
    )]
    [InlineData(
        SequentialProcess + """<userTask id="disconnected" />""",
        "Node disconnected is unreachable."
    )]
    [InlineData(
        SequentialProcess + """<parallelGateway id="parallel" />""",
        "Unsupported element: parallelGateway."
    )]
    public void Validate_RejectsInvalidStructure(string processContents, string expectedError)
    {
        var result = _validator.Validate(BpmnTestDiagrams.Process(processContents));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Message == expectedError);
    }

    [Fact]
    public void Validate_RejectsCycleEvenWhenAllNodesAreReachableAndCanReachTheEnd()
    {
        var xml = BpmnTestDiagrams.Process(
            Start
                + Task
                + End
                + FirstFlow
                + """
                <exclusiveGateway id="decision" />
                <sequenceFlow id="check" sourceRef="review" targetRef="decision" />
                <sequenceFlow id="retry" sourceRef="decision" targetRef="review" />
                <sequenceFlow id="finish" sourceRef="decision" targetRef="end" />
                """
        );

        Assert.Equal(
            "Workflow cycles are not supported.",
            Assert.Single(_validator.Validate(xml).Errors).Message
        );
    }

    [Fact]
    public void Validate_AcceptsSequentialProcess()
    {
        var result = _validator.Validate(BpmnTestDiagrams.Process(SequentialProcess));

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }
}

internal static class BpmnTestDiagrams
{
    public static string Process(string contents) =>
        $"""
            <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL" xmlns:project="urn:project:workflow:1"
                         targetNamespace="urn:tests">
              <process id="process" isExecutable="true">
                {contents}
              </process>
            </definitions>
            """;

    public static string Sequential(Guid employeeId) =>
        Process(
            $"""
            <startEvent id="start" />
            <userTask id="review">
              <extensionElements>
                <project:userTaskSettings assignmentType="user" assignedUser="{employeeId:D}" />
              </extensionElements>
            </userTask>
            <endEvent id="end">
              <extensionElements><project:endEventSettings outcome="approved" /></extensionElements>
            </endEvent>
            <sequenceFlow id="first" sourceRef="start" targetRef="review" />
            <sequenceFlow id="last" sourceRef="review" targetRef="end" />
            """
        );
}
