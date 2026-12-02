import { PROCESS_SETTINGS } from "../moddle/workflowModdleTypes";
import {
  getSettings,
  label,
  options,
  findOwningProcess,
} from "../properties/utils/propertyHelpers";

export const variableTypes = () =>
  options([
    ["string", "String", "نص"],
    ["number", "Number", "رقم"],
    ["boolean", "Boolean", "قيمة منطقية"],
    ["date", "Date", "تاريخ"],
    ["datetime", "Date and time", "تاريخ ووقت"],
    ["enum", "Enum", "قائمة قيم ثابتة"],
    ["object", "Object", "كائن"],
    ["array", "Array", "مصفوفة"],
  ]);

export function processVariables(process) {
  return getSettings(process, PROCESS_SETTINGS)?.variables ?? [];
}

export function enumChoices(variable) {
  return (variable.enumValues ?? "")
    .split(/\r?\n/)
    .map((item) => item.trim())
    .filter(Boolean);
}

export function visibleVariables(object) {
  const process = findOwningProcess(object);
  const variables = processVariables(process);
  const visible = new Map();
  for (let scope = object; scope; scope = scope.$parent) {
    for (const variable of variables) {
      const owner = variable.scope ?? process;
      if (owner === scope && variable.name && !visible.has(variable.name)) {
        visible.set(variable.name, variable);
      }
    }
    if (scope === process) break;
  }
  return visible;
}

export function variableNameError(name, variables, variable) {
  if (!/^[a-zA-Z_][a-zA-Z0-9_]*$/.test(name ?? "")) {
    return label(
      "Use letters A–Z, digits, and underscores. Start with a letter or underscore.",
      "استخدم حروف A–Z والأرقام والشرطة السفلية. ابدأ بحرف أو شرطة سفلية.",
    );
  }
  if (
    variables.some(
      (item) =>
        item !== variable &&
        item.scope === variable.scope &&
        item.name === name,
    )
  ) {
    return label(
      "This name is already used in this scope.",
      "هذا الاسم مستخدم في هذا النطاق.",
    );
  }
}

function isDate(value) {
  if (typeof value !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(value))
    return false;
  const date = new Date(value);
  return (
    !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === value
  );
}

export function matchesType(value, variable) {
  switch (variable.dataType) {
    case "string":
      return typeof value === "string";
    case "number":
      return typeof value === "number" && Number.isFinite(value);
    case "boolean":
      return typeof value === "boolean";
    case "date":
      return isDate(value);
    case "datetime":
      return (
        typeof value === "string" &&
        /^\d{4}-\d{2}-\d{2}T(?:[01]\d|2[0-3]):[0-5]\d:[0-5]\d(?:\.\d+)?(?:Z|[+-](?:[01]\d|2[0-3]):[0-5]\d)$/.test(
          value,
        ) &&
        isDate(value.slice(0, 10)) &&
        !Number.isNaN(Date.parse(value))
      );
    case "enum":
      return enumChoices(variable).includes(value);
    case "object":
      return (
        value !== null && typeof value === "object" && !Array.isArray(value)
      );
    case "array":
      return Array.isArray(value);
    default:
      return false;
  }
}

export function parseLiteral(raw, variable) {
  if (!variable || typeof raw !== "string" || raw === "") return undefined;
  if (!["number", "boolean", "object", "array"].includes(variable.dataType)) {
    return matchesType(raw, variable) ? raw : undefined;
  }
  try {
    const value = JSON.parse(raw);
    return matchesType(value, variable) ? value : undefined;
  } catch {
    return undefined;
  }
}

export function literalError(variable) {
  if (variable?.dataType === "date")
    return label(
      "Enter a date as YYYY-MM-DD.",
      "أدخل التاريخ بتنسيق YYYY-MM-DD.",
    );
  if (variable?.dataType === "datetime")
    return label(
      "Enter an ISO 8601 date and time with a time zone.",
      "أدخل التاريخ والوقت بتنسيق ISO 8601 مع المنطقة الزمنية.",
    );
  return label(
    "Enter a value that matches the variable type.",
    "أدخل قيمة تتوافق مع نوع المتغير.",
  );
}
