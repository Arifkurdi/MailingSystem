using MailingSystem.Core.Enums;

namespace MailingSystem.Infrastructure.Workflows.Models;

public class WorkflowGraph
{
    private readonly Dictionary<string, WorkflowNode> _nodes;
    private readonly ILookup<string, SequenceFlow> _outgoing;
    private readonly ILookup<string, SequenceFlow> _incoming;

    public WorkflowGraph(string processId, IEnumerable<WorkflowNode> nodes, IEnumerable<SequenceFlow> flows)
    {
        ProcessId = processId;
        _nodes = nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var sequenceFlows = flows.ToList();
        _outgoing = sequenceFlows.ToLookup(flow => flow.SourceId, StringComparer.Ordinal);
        _incoming = sequenceFlows.ToLookup(flow => flow.TargetId, StringComparer.Ordinal);
        StartNode = _nodes.Values.Single(node => node.Type == WorkflowNodeType.StartEvent);
    }

    public string ProcessId { get; }
    public WorkflowNode StartNode { get; }
    public IEnumerable<WorkflowNode> Nodes => _nodes.Values;

    public WorkflowNode GetNode(string id) =>
        _nodes.TryGetValue(id, out var node)
            ? node
            : throw new InvalidOperationException($"Workflow node '{id}' was not found.");

    public IReadOnlyList<SequenceFlow> GetOutgoingFlows(string nodeId)
    {
        GetNode(nodeId);
        return _outgoing[nodeId].ToArray();
    }

    public IReadOnlyList<SequenceFlow> GetIncomingFlows(string nodeId)
    {
        GetNode(nodeId);
        return _incoming[nodeId].ToArray();
    }

    public WorkflowNode GetNextNode(string nodeId) => GetNode(GetUnconditionalFlow(nodeId).TargetId);

    public SequenceFlow GetUnconditionalFlow(string nodeId)
    {
        var outgoing = GetOutgoingFlows(nodeId);
        if (outgoing.Count != 1 || outgoing[0].Condition is not null)
            throw new InvalidOperationException($"Node '{nodeId}' must have exactly one unconditional outgoing flow.");

        return outgoing[0];
    }

    public WorkflowNode ResolveGateway(string gatewayId, WorkflowTaskOutcome outcome) =>
        GetNode(ResolveGatewayFlow(gatewayId, outcome).TargetId);

    public SequenceFlow ResolveGatewayFlow(string gatewayId, WorkflowTaskOutcome? outcome)
    {
        if (GetNode(gatewayId).Type != WorkflowNodeType.ExclusiveGateway)
            throw new InvalidOperationException($"Node '{gatewayId}' is not a gateway.");

        var outgoing = _outgoing[gatewayId].ToArray();
        if (outgoing.Length == 1 && outgoing[0].Condition is null)
            return outgoing[0];

        if (outcome is null)
            throw new InvalidOperationException($"Gateway '{gatewayId}' requires a decision.");

        var matches = outgoing.Where(flow => flow.Condition?.ExpectedOutcome == outcome).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException($"Cannot resolve gateway '{gatewayId}' for outcome '{outcome}'.");

        return matches[0];
    }

    internal bool IsDecisionTask(string taskNodeId)
    {
        if (!_nodes.TryGetValue(taskNodeId, out var task) || task.Type != WorkflowNodeType.UserTask)
            return false;

        var next = GetNextNode(taskNodeId);
        return next.Type == WorkflowNodeType.ExclusiveGateway && _outgoing[next.Id].Skip(1).Any();
    }
}
