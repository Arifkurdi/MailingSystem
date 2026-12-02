import { isExpanded } from "bpmn-js/lib/util/DiUtil";
import { getDi } from "bpmn-js/lib/util/ModelUtil";
import { catalogOptions } from "../../catalogs";
import { CALL_ACTIVITY_SETTINGS } from "../../moddle/workflowModdleTypes";
import { createPropertyEntry, createSettingsEntry } from "../entries/PropertyEntry";
import { createChild, getSettings, label, options, executePropertyUpdatesAsOneCommand } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";
import { MappingGroups } from "./MappingGroups";

export function SubprocessGroup(element) {
  const businessObject = element.businessObject;
  const loop = businessObject.loopCharacteristics;
  const multi = loop?.$type === "bpmn:MultiInstanceLoopCharacteristics";
  const plane = getDi(element)?.$type === "bpmndi:BPMNPlane";
  const entries = [
    ...identityEntries("subprocess", businessObject, label("Subprocess ID", "معرّف العملية الفرعية"), label("Name", "الاسم")),
    createPropertyEntry("subprocess-expanded", label("Expanded", "عرض الخطوات الداخلية"), {
      type: "checkbox",
      disabled: plane,
      read: () => isExpanded(element),
      write: (_, { modeling }) => modeling.toggleCollapse(element),
    }),
    createPropertyEntry("subprocess-multi-instance", label("Multi-instance", "متعددة المثيلات"), {
      type: "checkbox",
      read: () => multi,
      write: (enabled, { modeling, moddle }) => {
        const loopCharacteristics = enabled
          ? createChild(moddle, businessObject, "bpmn:MultiInstanceLoopCharacteristics", { isSequential: false })
          : undefined;
        modeling.updateProperties(element, { loopCharacteristics });
      },
    }),
  ];
  if (multi) {
    entries.push(
      createPropertyEntry("subprocess-execution-mode", label("Execution mode", "نمط التنفيذ"), {
        type: "select", empty: false,
        choices: options([["sequential", "Sequential", "تسلسلي"], ["parallel", "Parallel", "متوازٍ"]]),
        read: () => loop.isSequential ? "sequential" : "parallel",
        write: (mode, { modeling }) => modeling.updateModdleProperties(element, loop, { isSequential: mode === "sequential" }),
      }),
      createPropertyEntry("subprocess-loop-cardinality", label("Loop cardinality", "عدد المثيلات"), {
        read: () => loop.loopCardinality?.body,
        write: (body, services) => writeExpression(element, loop, "loopCardinality", body, services),
      }),
      createPropertyEntry("subprocess-completion-condition", label("Completion condition", "شرط الإكمال"), {
        type: "textarea",
        read: () => loop.completionCondition?.body,
        write: (body, services) => writeExpression(element, loop, "completionCondition", body, services),
      }),
    );
  }
  return group("workflow-subprocess", label("Subprocess", "عملية فرعية"), entries, true);
}

function writeExpression(element, businessObject, name, body, { modeling, moddle }) {
  const previous = businessObject.get(name);
  if (previous?.$type === "bpmn:FormalExpression" && body) {
    modeling.updateModdleProperties(element, previous, { body });
    return;
  }
  const expression = body ? createChild(moddle, businessObject, "bpmn:FormalExpression", { body }) : undefined;
  modeling.updateModdleProperties(element, businessObject, { [name]: expression });
}

export function CallActivityGroups(element, catalogs, services) {
  const businessObject = element.businessObject;
  const processes = catalogs.calledProcesses ?? [];
  const called = processes.find(({ id }) => id === businessObject.calledElement);
  return [
    group("workflow-call-activity", label("Call activity", "استدعاء عملية"), [
      ...identityEntries("call-activity", businessObject, label("Activity ID", "معرّف النشاط"), label("Name", "الاسم")),
      createPropertyEntry("call-activity-process", label("Called process", "العملية المستدعاة"), {
        type: "select", choices: catalogOptions(processes),
        read: () => businessObject.calledElement,
        write: (calledElement, { commandStack }) => {
          const updates = [[element, { calledElement }]];
          const settings = getSettings(businessObject, CALL_ACTIVITY_SETTINGS);
          if (settings) {
            updates.push([element, { calledProcessVersion: undefined }, settings]);
          }
          executePropertyUpdatesAsOneCommand(commandStack, updates);
        },
      }),
      createSettingsEntry({ settingsOwner: businessObject, settingsType: CALL_ACTIVITY_SETTINGS, prefix: "call-activity" },
        "calledProcessVersion", label("Called process version", "إصدار العملية المستدعاة"), {
          type: "select", choices: catalogOptions(called?.versions),
        }),
    ], true),
    ...MappingGroups(element, services, CALL_ACTIVITY_SETTINGS),
  ];
}
