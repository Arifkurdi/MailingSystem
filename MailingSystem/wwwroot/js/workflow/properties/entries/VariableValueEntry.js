import { enumChoices, literalError, parseLiteral } from "../../validation/variables";
import { label, options } from "../utils/propertyHelpers";

export function variableValueConfig(variable) {
  const validate = (raw) => raw && parseLiteral(raw, variable) === undefined ? literalError(variable) : undefined;
  if (variable?.dataType === "boolean") {
    return { type: "select", choices: options([["true", "True", "صحيح"], ["false", "False", "خطأ"]]), validate };
  }
  if (variable?.dataType === "enum") {
    return { type: "select", choices: [...new Set(enumChoices(variable))].map((value) => ({ value, label: value })), validate };
  }
  if (["object", "array"].includes(variable?.dataType)) {
    return { type: "textarea", description: label("Enter JSON.", "أدخل بصيغة JSON."), validate };
  }
  return { validate };
}
