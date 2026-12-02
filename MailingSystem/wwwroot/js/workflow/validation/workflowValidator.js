import { serviceOperations } from "../catalogs";
import {
  CALL_ACTIVITY_SETTINGS,
  SERVICE_TASK_SETTINGS,
  USER_TASK_SETTINGS,
} from "../moddle/workflowModdleTypes";
import {
  displayName,
  getSettings,
  label,
  walkProcessFlowElements,
} from "../properties/utils/propertyHelpers";
import { conditionError } from "./conditions";
import {
  enumChoices,
  parseLiteral,
  processVariables,
  variableNameError,
  variableTypes,
  visibleVariables,
} from "./variables";

export const mappingPath =
  /^[a-zA-Z_][a-zA-Z0-9_]*(?:\.[a-zA-Z_][a-zA-Z0-9_]*)*$/;

export function validateWorkflow(definitions) {
  const issues = [];
  for (const process of definitions.rootElements.filter(
    (item) => item.$type === "bpmn:Process",
  )) {
    const elements = [...walkProcessFlowElements(process)];
    const variables = processVariables(process);
    for (const variable of variables) {
      const values =
        variable.dataType === "enum" ? enumChoices(variable) : undefined;
      const name = variable.name || label("New variable", "متغير جديد");
      const error = variableNameError(variable.name, variables, variable);
      const issuesForVariable = [
        error,
        variable.scope && !elements.includes(variable.scope)
          ? label(
              "Choose a scope within this process.",
              "اختر نطاقاً داخل هذه العملية.",
            )
          : undefined,
        !variableTypes().some(({ value }) => value === variable.dataType)
          ? label(
              "Choose a supported variable type.",
              "اختر نوع متغير مدعوماً.",
            )
          : undefined,
        values && (!values.length || new Set(values).size !== values.length)
          ? label(
              "Provide unique values for this enum.",
              "أدخل قيماً فريدة لهذه القائمة.",
            )
          : undefined,
        variable.defaultValue !== undefined &&
        parseLiteral(variable.defaultValue, variable) === undefined
          ? label(
              "The default value must match the variable type.",
              "يجب أن تتوافق القيمة الافتراضية مع نوع المتغير.",
            )
          : undefined,
      ];
      for (const issue of issuesForVariable.filter(Boolean)) {
        issues.push({
          element: displayName(process),
          message: `${name} · ${issue}`,
        });
      }
    }
    for (const element of elements) {
      for (const message of elementIssues(element)) {
        if (message) issues.push({ element: displayName(element), message });
      }
    }
  }
  return issues;
}

function elementIssues(element) {
  if (element.$type === "bpmn:SequenceFlow") return [conditionError(element)];
  if (element.$type === "bpmn:UserTask") return [decisionError(element)];
  if (element.$type === "bpmn:CallActivity")
    return mappingErrors(element, getSettings(element, CALL_ACTIVITY_SETTINGS));
  if (element.$type !== "bpmn:ServiceTask") return [];

  const settings = getSettings(element, SERVICE_TASK_SETTINGS);
  if (!settings) return [];
  const operation = serviceOperations.find(
    ({ id }) => id === settings.operation,
  );
  if (
    (settings.operation ||
      settings.handler ||
      settings.inputs?.length ||
      settings.outputs?.length) &&
    (!operation || settings.handler !== operation.handler)
  ) {
    return [
      label(
        "Choose an approved operation and its handler.",
        "اختر عملية معتمدة ومعالجها.",
      ),
    ];
  }
  return mappingErrors(element, settings, operation);
}

function decisionError(element) {
  const settings = getSettings(element, USER_TASK_SETTINGS);
  if (!settings?.decisionVariable) return;
  const variable = visibleVariables(element).get(settings.decisionVariable);
  if (variable?.dataType === "string") return;
  if (variable?.dataType === "enum") {
    const choices = enumChoices(variable);
    const actions = [
      ["allowApproval", "approved"],
      ["allowRejection", "rejected"],
      ["allowReturn", "returned"],
    ];
    const missing = actions.filter(
      ([flag, value]) => settings[flag] && !choices.includes(value),
    );
    if (!missing.length) return;
    return `${label("Add these decision values to the enum", "أضف قيم القرار التالية إلى القائمة")} · ${missing.map(([, value]) => value).join(", ")}`;
  }
  return label(
    "Choose a visible String or Enum decision variable.",
    "اختر متغير قرار نصياً أو من قائمة قيم ثابتة ضمن النطاق.",
  );
}

function mappingErrors(element, settings, operation) {
  if (!settings) return [];
  const variables = visibleVariables(element);
  const errors = [];
  for (const direction of ["inputs", "outputs"]) {
    const names = new Set();
    for (const item of settings[direction] ?? []) {
      if (
        !mappingPath.test(item.name ?? "") ||
        names.has(item.name) ||
        (operation && !operation[direction]?.includes(item.name))
      ) {
        errors.push(
          label(
            "Each mapped parameter must be valid and unique.",
            "يجب أن يكون كل معامل مربوط صالحاً وفريداً.",
          ),
        );
      }
      if (
        !mappingPath.test(item.value ?? "") ||
        !variables.has(item.value.split(".")[0])
      ) {
        errors.push(
          label(
            "Each mapping needs a path to a visible workflow variable.",
            "يحتاج كل ربط إلى مسار لمتغير سير عمل متاح.",
          ),
        );
      }
      names.add(item.name);
    }
  }
  return errors;
}
