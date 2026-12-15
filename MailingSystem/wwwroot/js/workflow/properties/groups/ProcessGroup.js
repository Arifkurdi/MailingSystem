import { ListGroup } from "@bpmn-io/properties-panel";
import { PROCESS_SETTINGS, VARIABLE } from "../../moddle/workflowModdleTypes";
import {
  processVariables,
  variableNameError,
  variableTypes,
} from "../../validation/variables";
import { createModdleItemEntry, createPropertyEntry } from "../entries/PropertyEntry";
import { variableValueConfig } from "../entries/VariableValueEntry";
import {
  createChild,
  displayName,
  getSettings,
  itemKey,
  label,
  walkProcessFlowElements,
  updateSettings,
} from "../utils/propertyHelpers";

export function VariablesGroup(element, process, services) {
  const variables = processVariables(process);
  const scopes = [...walkProcessFlowElements(process)].filter((item) =>
    item.$instanceOf("bpmn:SubProcess"),
  );
  const scopeOptions = [
    { value: "", label: label("Process", "العملية") },
    ...scopes.map((scope) => ({
      value: scope.id,
      label:
        displayName(scope) === scope.id
          ? scope.id
          : `${displayName(scope)} (${scope.id})`,
    })),
  ];
  const save = (next) =>
    updateSettings(services, element, process, PROCESS_SETTINGS, {
      variables: next,
    });

  return {
    id: "workflow-variables",
    label: label("Process variables", "متغيرات العملية"),
    component: ListGroup,
    add: (event) => {
      event.stopPropagation();
      const settings = getSettings(process, PROCESS_SETTINGS);
      const variable = createChild(
        services.moddle,
        settings,
        VARIABLE,
        { dataType: "string" },
      );
      save([...processVariables(process), variable]);
    },
    items: variables.map((variable) => {
      const id = `workflow-variable-${itemKey(variable)}`;
      const field = (name, en, ar, config) =>
        createModdleItemEntry(id, variable, name, label(en, ar), config);
      const entries = [
        field("name", "Variable name", "اسم المتغير", {
          validate: (name) => variableNameError(name, variables, variable),
        }),
        field("dataType", "Data type", "نوع البيانات", {
          type: "select",
          empty: false,
          choices: variableTypes(),
          buildSettingsUpdate: (dataType) => ({ dataType, defaultValue: undefined }),
        }),
      ];
      if (variable.dataType === "enum") {
        entries.push(
          field("enumValues", "Allowed values", "القيم المسموح بها", {
            type: "textarea",
            description: label(
              "Enter one value per line. Values are case-sensitive.",
              "أدخل قيمة واحدة في كل سطر. القيم حساسة لحالة الأحرف.",
            ),
          }),
        );
      }
      entries.push(
        field(
          "defaultValue",
          "Default value",
          "القيمة الافتراضية",
          variableValueConfig(variable),
        ),
        field("required", "Required", "مطلوب", { type: "checkbox" }),
        createPropertyEntry(`${id}-scope`, label("Scope", "النطاق"), {
          type: "select",
          empty: false,
          choices: scopeOptions,
          read: () => variable.scope?.id ?? "",
          validate: (scopeId) => {
            const scope = scopes.find(({ id }) => id === scopeId);
            if (
              variable.name &&
              variables.some(
                (item) =>
                  item !== variable &&
                  item.scope === scope &&
                  item.name === variable.name,
              )
            ) {
              return label(
                "This name is already used in this scope.",
                "هذا الاسم مستخدم في هذا النطاق.",
              );
            }
          },
          write: (scopeId, { modeling }) =>
            modeling.updateModdleProperties(element, variable, {
              scope: scopes.find(({ id }) => id === scopeId),
            }),
        }),
        field("description", "Description", "الوصف", { type: "textarea" }),
      );
      return {
        id,
        label: variable.name || label("New variable", "متغير جديد"),
        autoFocusEntry: `${id}-name`,
        entries,
        remove: (event) => {
          event.stopPropagation();
          save(processVariables(process).filter((item) => item !== variable));
        },
      };
    }),
  };
}
