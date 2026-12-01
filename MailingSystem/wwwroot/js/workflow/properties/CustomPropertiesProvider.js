import { ProcessGroup, VariablesGroup } from "./groups/ProcessGroup";
import { UserTaskGroups } from "./groups/UserTaskGroups";
import { ServiceTaskGroups } from "./groups/ServiceTaskGroup";
import { GatewayGroup } from "./groups/GatewayGroup";
import { SequenceFlowGroups } from "./groups/ConditionsGroup";
import { CallActivityGroups, SubprocessGroup } from "./groups/SubprocessGroup";

class CustomPropertiesProvider {
  constructor(propertiesPanel, catalogs, modeling, moddle) {
    this.catalogs = catalogs;
    this.services = { modeling, moddle };
    propertiesPanel.registerProvider(500, this);
  }

  getGroups(element) {
    return (groups) => {
      const owner = element.businessObject;
      if (!owner) return groups;

      const { catalogs, services } = this;
      const stock = groups.filter(({ id }) => id !== "general" && id !== "documentation");
      switch (owner.$type) {
        case "bpmn:Process":
          return [ProcessGroup(owner, catalogs), VariablesGroup(element, owner, services), ...stock];
        case "bpmn:Participant":
          return owner.processRef ? this.participantGroups(element, groups) : groups;
        case "bpmn:UserTask":
          return [...UserTaskGroups(element, catalogs), ...stock];
        case "bpmn:ServiceTask":
          return [...ServiceTaskGroups(element, services), ...stock];
        case "bpmn:SequenceFlow":
          return [...SequenceFlowGroups(element, services), ...stock];
        case "bpmn:CallActivity":
          return [...CallActivityGroups(element, catalogs, services), ...stock];
        default:
          if (owner.$instanceOf("bpmn:Gateway")) return [GatewayGroup(element), ...stock];
          if (owner.$instanceOf("bpmn:SubProcess")) {
            return [SubprocessGroup(element), ...stock.filter(({ id }) => id !== "multiInstance")];
          }
          return groups;
      }
    };
  }

  participantGroups(element, groups) {
    const process = element.businessObject.processRef;
    const general = groups.find(({ id }) => id === "general");
    const processEntries = ["processId", "processName", "isExecutable"];
    const participant = {
      ...general,
      entries: general.entries.filter(({ id }) => !processEntries.includes(id)),
    };
    return [
      ProcessGroup(process, this.catalogs),
      VariablesGroup(element, process, this.services),
      participant,
      ...groups.filter(({ id }) => id !== "general" && id !== "documentation"),
      ...groups.filter(({ id }) => id === "documentation").map((item) => ({
        ...item, entries: item.entries.filter(({ id }) => id !== "processDocumentation"),
      })),
    ];
  }
}

CustomPropertiesProvider.$inject = ["propertiesPanel", "workflowCatalogs", "modeling", "moddle"];

export default {
  __init__: ["customPropertiesProvider"],
  customPropertiesProvider: ["type", CustomPropertiesProvider],
};
