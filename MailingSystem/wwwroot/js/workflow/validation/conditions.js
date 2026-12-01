import { label, options } from "../properties/utils/propertyHelpers";
import { matchesType, visibleVariables } from "./variables";

export const CONDITION_LANGUAGE = "urn:project:workflow:conditions:1";

const comparable = ["string", "number", "boolean", "date", "datetime", "enum"];
const ordered = ["number", "date", "datetime"];
const operators = [
  ["equals", "Equals", "يساوي", comparable],
  ["notEquals", "Does not equal", "لا يساوي", comparable],
  ["greaterThan", "Greater than", "أكبر من", ordered],
  ["lessThan", "Less than", "أقل من", ordered],
  ["greaterOrEqual", "Greater than or equal", "أكبر من أو يساوي", ordered],
  ["lessOrEqual", "Less than or equal", "أقل من أو يساوي", ordered],
  ["contains", "Contains", "يحتوي على", ["string"]],
  ["isEmpty", "Is empty", "فارغ"],
  ["isNotEmpty", "Is not empty", "غير فارغ"],
];

export function conditionOperators(variable) {
  if (!variable) return [];
  return options(
    operators.filter(
      ([, , , types]) => !types || types.includes(variable.dataType),
    ),
  );
}

export function hasOperand(operator) {
  return Boolean(operator && !["isEmpty", "isNotEmpty"].includes(operator));
}

export function supportsConditions(source) {
  return [
    "bpmn:Activity",
    "bpmn:ExclusiveGateway",
    "bpmn:InclusiveGateway",
    "bpmn:ComplexGateway",
  ].some((type) => source?.$instanceOf(type));
}

export function supportsDefault(source) {
  return Boolean(source?.$descriptor.propertiesByName.default);
}

export function readCondition(flow) {
  const expression = flow.conditionExpression;
  if (!expression) return { mode: "always" };
  if (expression.language !== CONDITION_LANGUAGE) return { mode: "external" };
  try {
    const condition = JSON.parse(expression.body);
    if (
      ["and", "or"].includes(condition?.combine) &&
      Array.isArray(condition.rules) &&
      condition.rules.every(
        (rule) => rule && typeof rule === "object" && !Array.isArray(rule),
      )
    ) {
      return {
        mode: "expression",
        combine: condition.combine,
        rules: condition.rules,
      };
    }
  } catch {
    // The mode lets the designer show the issue and replace the expression explicitly.
  }
  return { mode: "invalid" };
}

export function conditionError(flow) {
  const condition = readCondition(flow);
  if (condition.mode === "invalid")
    return label(
      "Replace the unreadable condition.",
      "استبدل الشرط غير القابل للقراءة.",
    );
  if (condition.mode !== "expression") return;
  if (!supportsConditions(flow.sourceRef) || flow.sourceRef.default === flow) {
    return label(
      "This sequence flow cannot have a condition.",
      "لا يمكن إضافة شرط إلى مسار الانتقال هذا.",
    );
  }
  if (!condition.rules.length)
    return label("Add at least one condition.", "أضف شرطاً واحداً على الأقل.");
  const variables = visibleVariables(flow.$parent);
  for (const rule of condition.rules) {
    const variable = variables.get(rule.field);
    if (!variable)
      return label(
        "Choose a variable that is visible to this flow.",
        "اختر متغيراً متاحاً لهذا المسار.",
      );
    if (
      !conditionOperators(variable).some(({ value }) => value === rule.operator)
    ) {
      return label(
        "Choose an operator for the variable type.",
        "اختر عملية تناسب نوع المتغير.",
      );
    }
    if (
      hasOperand(rule.operator) &&
      (!matchesType(rule.value, variable) || rule.value === "")
    ) {
      return label(
        "Enter a condition value that matches the variable type.",
        "أدخل قيمة شرط تتوافق مع نوع المتغير.",
      );
    }
  }
}
