import { ProcessGroup, VariablesGroup } from "./groups/ProcessGroup";
import { UserTaskGroups } from "./groups/UserTaskGroups";
import { ServiceTaskGroups } from "./groups/ServiceTaskGroups";
import { GatewayGroup } from "./groups/GatewayGroup";
import { SequenceFlowGroups } from "./groups/SequenceFlowGroups";
import { CallActivityGroups, SubprocessGroup } from "./groups/SubprocessAndCallActivityGroups";

class WorkflowPropertiesProvider {
  constructor(propertiesPanel, catalogs, modeling, moddle) {
    this.catalogs = catalogs;
    this.services = { modeling, moddle };
    propertiesPanel.registerProvider(500, this);
  }

  getGroups(element) {
    return (groups) => {
      const businessObject = element.businessObject;
      if (!businessObject) return groups;

      const { catalogs, services } = this;
      const retainedGroups = groups.filter(({ id }) => id !== "general" && id !== "documentation");
      switch (businessObject.$type) {
        case "bpmn:Process":
          return [ProcessGroup(businessObject, catalogs), VariablesGroup(element, businessObject, services), ...retainedGroups];
        case "bpmn:Participant":
          return businessObject.processRef ? this.buildPoolAndProcessGroups(element, groups) : groups;
        case "bpmn:UserTask":
          return [...UserTaskGroups(element, catalogs), ...retainedGroups];
        case "bpmn:ServiceTask":
          return [...ServiceTaskGroups(element, services), ...retainedGroups];
        case "bpmn:SequenceFlow":
          return [...SequenceFlowGroups(element, services), ...retainedGroups];
        case "bpmn:CallActivity":
          return [...CallActivityGroups(element, catalogs, services), ...retainedGroups];
        default:
          if (businessObject.$instanceOf("bpmn:Gateway")) return [GatewayGroup(element), ...retainedGroups];
          if (businessObject.$instanceOf("bpmn:SubProcess")) {
            return [SubprocessGroup(element), ...retainedGroups.filter(({ id }) => id !== "multiInstance")];
          }
          return groups;
      }
    };
  }

  buildPoolAndProcessGroups(element, groups) {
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

WorkflowPropertiesProvider.$inject = ["propertiesPanel", "workflowCatalogs", "modeling", "moddle"];

export default {
  __init__: ["customPropertiesProvider"],
  customPropertiesProvider: ["type", WorkflowPropertiesProvider],
};
