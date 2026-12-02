import { ListGroup } from "@bpmn-io/properties-panel";
import {
  CONDITION_LANGUAGE, conditionOperators, hasOperand, readCondition, supportsConditions, supportsDefault,
} from "../../validation/conditions";
import { parseLiteral, visibleVariables } from "../../validation/variables";
import { createPropertyEntry } from "../entries/PropertyEntry";
import { variableValueConfig } from "../entries/VariableValueEntry";
import { createChild, displayName, label, options } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function SequenceFlowGroups(element, services) {
  const flow = element.businessObject;
  const source = flow.sourceRef;
  const isDefault = source?.default === flow;
  const condition = readCondition(flow);
  const canEdit = supportsConditions(source) && !isDefault;
  const variables = visibleVariables(flow.$parent);
  const modeOptions = [["always", "Always", "دائماً"]];
  if (canEdit || condition.mode === "expression") modeOptions.push(["expression", "Expression", "تعبير"]);
  if (condition.mode === "external") modeOptions.push(["external", "Imported expression", "تعبير مستورد"]);
  if (condition.mode === "invalid") modeOptions.push(["invalid", "Unreadable expression", "تعبير غير قابل للقراءة"]);

  const writeCondition = (value) => {
    const expression = value && createChild(services.moddle, flow, "bpmn:FormalExpression", {
      language: CONDITION_LANGUAGE,
      body: JSON.stringify(value),
    });
    services.modeling.updateProperties(element, { conditionExpression: expression });
  };
  const flowEntries = [
    ...identityEntries("flow", flow, label("Flow ID", "معرّف المسار"), label("Name", "الاسم")),
    createPropertyEntry("flow-source", label("Source", "المصدر"), { type: "readonly", read: () => displayName(source) }),
    createPropertyEntry("flow-target", label("Target", "الوجهة"), { type: "readonly", read: () => displayName(flow.targetRef) }),
  ];
  if (supportsDefault(source)) {
    flowEntries.push(createPropertyEntry("flow-is-default", label("Is default", "مسار افتراضي"), {
      type: "checkbox",
      disabled: !isDefault && Boolean(flow.conditionExpression),
      description: flow.conditionExpression
        ? label("Set the condition type to Always before marking this flow as default.", "اختر نوع الشرط «دائماً» قبل تعيين المسار كافتراضي.")
        : undefined,
      read: () => isDefault,
      write: (checked, { modeling }) => modeling.updateProperties(element.source, { default: checked ? flow : undefined }),
    }));
  }
  const conditions = [
    createPropertyEntry("flow-condition-type", label("Condition type", "نوع الشرط"), {
      type: "select", choices: options(modeOptions), empty: false,
      disabled: modeOptions.length === 1,
      description: condition.mode === "external"
        ? label("This BPMN expression is preserved. Select Expression to replace it with rules.", "يُحفظ تعبير BPMN المستورد. اختر «تعبير» لاستبداله بقواعد.")
        : undefined,
      read: () => condition.mode,
      write: (mode) => {
        if (mode === "always") writeCondition(undefined);
        if (mode === "expression" && canEdit) writeCondition({ combine: "and", rules: [] });
      },
    }),
  ];
  const groups = [
    group("workflow-flow", label("Sequence flow", "مسار الانتقال"), flowEntries, true),
    group("workflow-conditions", label("Transition conditions", "شروط الانتقال"), conditions, true),
  ];
  if (condition.mode === "expression" && canEdit) {
    conditions.push(createPropertyEntry("flow-condition-combine", label("Combine rules", "طريقة جمع الشروط"), {
      type: "select", empty: false,
      choices: options([["and", "AND", "و (AND)"], ["or", "OR", "أو (OR)"]]),
      read: () => condition.combine,
      write: (combine) => writeCondition({ combine, rules: readCondition(flow).rules }),
    }));
    groups.push(rulesGroup(flow, condition, variables, writeCondition));
  }
  return groups;
}

function rulesGroup(flow, condition, variables, writeCondition) {
  const choices = [...variables.keys()].map((name) => ({ value: name, label: name }));
  const change = (modify) => {
    const current = readCondition(flow);
    if (current.mode === "expression") {
      writeCondition({ combine: current.combine, rules: modify(current.rules) });
    }
  };
  return {
    id: "workflow-condition-rules",
    label: label("Condition rules", "قواعد الشرط"),
    component: ListGroup,
    shouldOpen: true,
    add: (event) => {
      event.stopPropagation();
      change((rules) => [...rules, {}]);
    },
    items: condition.rules.map((rule, index) => {
      const id = `flow-condition-rule-${index + 1}`;
      const variable = variables.get(rule.field);
      const changeRule = (patch) => change((rules) => rules.map((item, i) => i === index ? { ...item, ...patch } : item));
      const entries = [
        createPropertyEntry(`${id}-field`, label("Condition field", "حقل الشرط"), {
          type: "select", choices,
          description: choices.length ? undefined : label("Add process variables first.", "أضف متغيرات العملية أولاً."),
          read: () => rule.field,
          write: (field) => changeRule({ field, operator: conditionOperators(variables.get(field))[0]?.value, value: undefined }),
        }),
        createPropertyEntry(`${id}-operator`, label("Operator", "العملية"), {
          type: "select", empty: false, choices: conditionOperators(variable),
          read: () => rule.operator,
          write: (operator) => changeRule({ operator, value: undefined }),
        }),
      ];
      if (variable && hasOperand(rule.operator)) {
        entries.push(createPropertyEntry(`${id}-value`, label("Condition value", "قيمة الشرط"), {
          ...variableValueConfig(variable),
          commitInvalid: true,
          read: () => rule.value === undefined ? "" : String(rule.value),
          write: (raw) => changeRule({ value: parseLiteral(raw, variable) ?? raw }),
        }));
      }
      return {
        id,
        label: rule.field || `${label("Rule", "الشرط")} ${index + 1}`,
        entries,
        autoFocusEntry: `${id}-field`,
        remove: (event) => {
          event.stopPropagation();
          change((rules) => rules.filter((_, i) => i !== index));
        },
      };
    }),
  };
}
