import { serviceOperations } from "../../catalogs";
import { SERVICE_TASK_SETTINGS } from "../../moddle/workflowTypes";
import { settingsField } from "../entries/PropertyEntry";
import { getSettings, label, options } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";
import { MappingGroups } from "./MappingGroups";

export function ServiceTaskGroups(element, services) {
  const owner = element.businessObject;
  const settings = getSettings(owner, SERVICE_TASK_SETTINGS);
  const operation = serviceOperations.find(({ id }) => id === settings?.operation);
  const field = (name, en, ar, config) => settingsField(
    { owner, settingsType: SERVICE_TASK_SETTINGS, prefix: "service" }, name, label(en, ar), config,
  );
  return [
    group("workflow-service-task", label("Service task", "مهمة آلية"), [
      ...identityEntries("service", owner, label("Task ID", "معرّف المهمة"), label("Name", "الاسم")),
      field("operation", "Operation type", "نوع العملية", {
        type: "select",
        choices: serviceOperations.map(({ id, en, ar }) => ({ value: id, label: label(en, ar) })),
        patch: (operation) => ({
          operation,
          handler: serviceOperations.find(({ id }) => id === operation)?.handler,
          inputs: [],
          outputs: [],
        }),
      }),
      field("handler", "Service handler", "معالج الخدمة", {
        type: "select", empty: false,
        choices: operation ? [{ value: operation.handler, label: operation.handler }] : [],
      }),
      field("timeout", "Timeout", "المهلة", { type: "duration" }),
      field("retryCount", "Retry count", "عدد المحاولات", { type: "number", min: 0, step: 1 }),
      field("retryDelay", "Retry delay", "الفاصل بين المحاولات", { type: "duration" }),
      field("errorHandling", "Error handling", "معالجة الأخطاء", {
        type: "select", choices: options([["retry", "Retry", "إعادة المحاولة"], ["raiseError", "Raise error", "إطلاق خطأ"]]),
      }),
      field("idempotent", "Idempotency", "منع تكرار الأثر", { type: "checkbox" }),
    ], true),
    ...MappingGroups(element, services, SERVICE_TASK_SETTINGS, operation ?? {}),
  ];
}
