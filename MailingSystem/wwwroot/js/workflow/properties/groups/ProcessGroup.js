import { ListGroup } from "@bpmn-io/properties-panel";
import {
  catalogOptions,
  categories,
  ownerOptions,
  priorities,
} from "../../catalogs";
import { PROCESS_SETTINGS, VARIABLE } from "../../moddle/workflowModdleTypes";
import {
  processVariables,
  variableNameError,
  variableTypes,
} from "../../validation/variables";
import { createModdleItemEntry, createPropertyEntry, createSettingsEntry } from "../entries/PropertyEntry";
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
import { group, identityEntries, nativeProperty } from "./IdentityGroup";

export function ProcessGroup(process, catalogs) {
  const context = {
    settingsOwner: process,
    settingsType: PROCESS_SETTINGS,
    prefix: "process",
  };
  const field = (name, en, ar, config) =>
    createSettingsEntry(context, name, label(en, ar), config);
  return group(
    "workflow-process",
    label("Process", "العملية"),
    [
      ...identityEntries(
        "process",
        process,
        label("Process ID", "معرّف العملية"),
        label("Process name", "اسم العملية"),
      ),
      field("category", "Category", "الفئة", {
        type: "select",
        choices: categories(),
      }),
      field("version", "Version", "الإصدار", {
        description: label(
          "Version of this draft definition.",
          "إصدار مسودة تعريف العملية.",
        ),
      }),
      field("owner", "Process owner", "مالك العملية", {
        type: "select",
        choices: ownerOptions(catalogs),
      }),
      nativeProperty(
        "process-executable",
        process,
        "isExecutable",
        label("Executable", "قابلة للتنفيذ"),
        { type: "checkbox" },
      ),
      field("allowCancellation", "Allow cancellation", "السماح بالإلغاء", {
        type: "checkbox",
      }),
      field("allowSuspension", "Allow suspension", "السماح بالتعليق", {
        type: "checkbox",
      }),
      field("defaultPriority", "Default priority", "الأولوية الافتراضية", {
        type: "select",
        choices: priorities(),
      }),
      field("defaultDeadline", "Default deadline", "المهلة الافتراضية", {
        type: "duration",
      }),
      field("tags", "Tags", "الوسوم", {
        type: "multi",
        choices: catalogOptions(catalogs.tags),
      }),
    ],
    true,
  );
}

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
