import { CONDITION_LANGUAGE, readCondition } from "../../validation/conditions";
import { createPropertyEntry } from "../entries/PropertyEntry";
import { createChild, displayName, label, options } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function SequenceFlowGroups(element, { modeling, moddle }) {
  const flow = element.businessObject;
  const source = flow.sourceRef;
  const isDefault = source?.default === flow;
  const canSetDecision = source?.$type === "bpmn:ExclusiveGateway" && !isDefault;
  const condition = readCondition(flow);
  const entries = [
    ...identityEntries("flow", flow, label("Flow ID", "معرّف المسار"), label("Name", "الاسم")),
    createPropertyEntry("flow-source", label("Source", "المصدر"), {
      type: "readonly", read: () => displayName(source),
    }),
    createPropertyEntry("flow-target", label("Target", "الوجهة"), {
      type: "readonly", read: () => displayName(flow.targetRef),
    }),
  ];
  if (isDefault) {
    entries.push(createPropertyEntry("flow-is-default", label("Default flow", "المسار الافتراضي"), {
      type: "checkbox",
      description: label("Clear the default to publish this gateway.", "أزل المسار الافتراضي لنشر هذه البوابة."),
      read: () => source.default === flow,
      write: () => modeling.updateProperties(element.source, { default: undefined }),
    }));
  }

  const groups = [group("workflow-flow", label("Sequence flow", "مسار الانتقال"), entries, true)];
  if (!canSetDecision && condition === "always") return groups;

  const choices = [["always", "Unconditional", "دون شرط"]];
  if (canSetDecision) {
    choices.push(["approved", "Approved", "تمت الموافقة"], ["rejected", "Rejected", "تم الرفض"]);
  }
  if (condition === "legacy") {
    choices.push(["legacy", "Imported condition", "شرط مستورد"]);
  }

  const decision = createPropertyEntry("flow-decision", label("Task decision", "قرار المهمة"), {
    type: "select", choices: options(choices), empty: false,
    description: condition === "legacy"
      ? label("Replace or clear this condition before publishing.", "استبدل هذا الشرط أو أزله قبل النشر.")
      : undefined,
    read: () => readCondition(flow),
    write: (value) => {
      if (value === "legacy") return;
      const expression = value === "always"
        ? undefined
        : createChild(moddle, flow, "bpmn:FormalExpression", {
          language: CONDITION_LANGUAGE,
          body: JSON.stringify({
            combine: "and",
            rules: [{ field: "decision", operator: "equals", value }],
          }),
        });
      modeling.updateProperties(element, { conditionExpression: expression });
    },
  });
  groups.push(group("workflow-conditions", label("Transition condition", "شرط الانتقال"), [decision], true));
  return groups;
}
