import { ListGroup } from "@bpmn-io/properties-panel";
import { INPUT_MAPPING, OUTPUT_MAPPING } from "../../moddle/workflowModdleTypes";
import { visibleVariables } from "../../validation/variables";
import { mappingPath } from "../../validation/workflowValidator";
import { createModdleItemEntry } from "../entries/PropertyEntry";
import {
  createChild,
  getSettings,
  itemKey,
  label,
  updateSettings,
} from "../utils/propertyHelpers";

export function MappingGroups(element, services, settingsType, operation) {
  const businessObject = element.businessObject;
  const settings = () => getSettings(businessObject, settingsType);
  const variables = visibleVariables(businessObject);
  return ["inputs", "outputs"].flatMap((direction) => {
    const input = direction === "inputs";
    const parameters = operation?.[direction] ?? [];
    const current = () => settings()?.get(direction) ?? [];
    const items = current();
    if (operation && !parameters.length && !items.length) return [];
    const save = (items) =>
      updateSettings(services, element, businessObject, settingsType, {
        [direction]: items,
      });
    const remaining = parameters.filter(
      (name) => !items.some((mapping) => mapping.name === name),
    );
    return [
      {
        id: `workflow-mapping-${direction}`,
        label: input
          ? label("Input mapping", "ربط المدخلات")
          : label("Output mapping", "ربط المخرجات"),
        component: ListGroup,
        add:
          !operation || remaining.length
            ? (event) => {
                event.stopPropagation();
                const type = input ? INPUT_MAPPING : OUTPUT_MAPPING;
                save([
                  ...current(),
                  createChild(services.moddle, settings(), type, {
                    name: remaining[0],
                  }),
                ]);
              }
            : undefined,
        items: items.map((mapping) => {
          const id = `workflow-mapping-${direction}-${itemKey(mapping)}`;
          const keyLabel = input
            ? label("Input parameter", "معامل الإدخال")
            : label("Result parameter", "معامل النتيجة");
          const valueLabel = input
            ? label("Source variable path", "مسار متغير المصدر")
            : label("Target variable path", "مسار متغير الوجهة");
          const keyConfig = operation
            ? {
                type: "select",
                empty: false,
                choices: parameters
                  .filter(
                    (name) => name === mapping.name || remaining.includes(name),
                  )
                  .map((value) => ({ value, label: value })),
              }
            : {
                validate: (value) => {
                  if (value && !mappingPath.test(value))
                    return label("Enter a variable path.", "أدخل مسار متغير.");
                  if (
                    value &&
                    items.some(
                      (other) => other !== mapping && other.name === value,
                    )
                  ) {
                    return label(
                      "This parameter is already mapped.",
                      "هذا المعامل مربوط بالفعل.",
                    );
                  }
                },
              };
          return {
            id,
            label: mapping.name || label("New mapping", "ربط جديد"),
            autoFocusEntry: `${id}-${operation ? "value" : "name"}`,
            entries: [
              createModdleItemEntry(id, mapping, "name", keyLabel, keyConfig),
              createModdleItemEntry(id, mapping, "value", valueLabel, {
                description: label(
                  "For example, request.documentId.",
                  "مثال: request.documentId.",
                ),
                validate: (value) => {
                  if (!value) return;
                  if (!mappingPath.test(value))
                    return label("Enter a variable path.", "أدخل مسار متغير.");
                  if (!variables.has(value.split(".")[0]))
                    return label(
                      "Declare this variable in the process first.",
                      "عرّف هذا المتغير في العملية أولاً.",
                    );
                },
              }),
            ],
            remove: (event) => {
              event.stopPropagation();
              save(current().filter((other) => other !== mapping));
            },
          };
        }),
      },
    ];
  });
}
