export const CONDITION_LANGUAGE = "urn:project:workflow:conditions:1";

export function readCondition(flow) {
  const expression = flow.conditionExpression;
  if (!expression) return "always";
  if (expression.language !== CONDITION_LANGUAGE) return "legacy";

  try {
    const condition = JSON.parse(expression.body);
    if (condition?.combine === "and" && Array.isArray(condition.rules) && condition.rules.length === 1) {
      const rule = condition.rules[0];
      if (rule?.field === "decision" && rule.operator === "equals" && ["approved", "rejected"].includes(rule.value)) {
        return rule.value;
      }
    }
  } catch {
    return "legacy";
  }
  return "legacy";
}
