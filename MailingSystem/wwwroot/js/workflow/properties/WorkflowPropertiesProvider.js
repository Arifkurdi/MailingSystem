import { END_EVENT_SETTINGS } from "../moddle/workflowModdleTypes";
import { createSettingsEntry } from "./entries/PropertyEntry";
import { GatewayGroup } from "./groups/GatewayGroup";
import { group, identityEntries, nativeProperty } from "./groups/IdentityGroup";
import { VariablesGroup } from "./groups/ProcessGroup";
import { SequenceFlowGroups } from "./groups/SequenceFlowGroups";
import { UserTaskAssignmentGroup } from "./groups/UserTaskAssignmentGroup";
import { label, options } from "./utils/propertyHelpers";

const elements = {
  "bpmn:Process": ["process", "Process", "العملية"],
  "bpmn:StartEvent": ["start", "Start event", "حدث البداية"],
  "bpmn:EndEvent": ["end", "End event", "حدث النهاية"],
  "bpmn:UserTask": ["task", "User task", "مهمة مستخدم"],
  "bpmn:ExclusiveGateway": ["gateway", "Exclusive gateway", "بوابة حصرية"],
  "bpmn:SequenceFlow": ["flow", "Sequence flow", "مسار الانتقال"],
};

class WorkflowPropertiesProvider {
  constructor(propertiesPanel, directory, modeling, moddle) {
    this.directory = directory;
    this.services = { modeling, moddle };
    propertiesPanel.registerProvider(500, this);
  }

  getGroups(element) {
    return () => {
      const { businessObject } = element;
      const type = elements[businessObject?.$type];
      if (!type) return [];

      const [id, en, ar] = type;
      if (id === "gateway") return [GatewayGroup(element)];
      if (id === "flow") {
        return SequenceFlowGroups(element, this.services);
      }
      const entries = identityEntries(id, businessObject, label("ID", "المعرّف"), label("Name", "الاسم"));

      if (id === "process") {
        entries.push(nativeProperty("process-executable", businessObject, "isExecutable",
          label("Executable", "قابلة للتنفيذ"), { type: "checkbox" }));
      }
      if (id === "end") {
        entries.push(createSettingsEntry(
          { settingsOwner: businessObject, settingsType: END_EVENT_SETTINGS, prefix: "end" },
          "outcome",
          label("Outcome", "النتيجة"),
          {
            type: "select",
            choices: options([
              ["approved", "Approved", "تمت الموافقة"],
              ["rejected", "Rejected", "تم الرفض"],
            ]),
          },
        ));
      }

      const groups = [group(`workflow-${id}`, label(en, ar), entries, true)];
      if (id === "process") groups.push(VariablesGroup(element, businessObject, this.services));
      if (id === "task") groups.push(UserTaskAssignmentGroup(businessObject, this.directory));
      return groups;
    };
  }
}

WorkflowPropertiesProvider.$inject = ["propertiesPanel", "workflowDirectory", "modeling", "moddle"];

export default {
  __init__: ["customPropertiesProvider"],
  customPropertiesProvider: ["type", WorkflowPropertiesProvider],
};
