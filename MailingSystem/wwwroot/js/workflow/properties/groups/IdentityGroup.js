import { createPropertyEntry } from "../entries/PropertyEntry";
import { createChild, label } from "../utils/propertyHelpers";

export function group(id, text, entries, shouldOpen = false) {
  return { id, label: text, entries, shouldOpen };
}

export function nativeProperty(id, businessObject, name, text, entryOptions = {}) {
  return createPropertyEntry(id, text, {
    ...entryOptions,
    read: () => businessObject.get(name),
    write: (value, { modeling, commandStack }, element) => {
      if (businessObject === element.businessObject) {
        modeling.updateProperties(element, { [name]: value });
      } else if (name === "id") {
        commandStack.execute("properties-panel.multi-command-executor", [
          { cmd: "id.updateClaim", context: { id: businessObject.id, element: businessObject, claiming: false } },
          { cmd: "element.updateModdleProperties", context: { element, moddleElement: businessObject, properties: { id: value } } },
          { cmd: "id.updateClaim", context: { id: value, element: businessObject, claiming: true } },
        ]);
      } else {
        modeling.updateModdleProperties(element, businessObject, { [name]: value });
      }
    },
  });
}

export function identityEntries(prefix, businessObject, idLabel, nameLabel) {
  const documentation = () => businessObject.documentation?.find((item) => item.textFormat === "text/plain");
  return [
    nativeProperty(`${prefix}-id`, businessObject, "id", idLabel, {
      validate: (value) => {
        if (!/^[_\p{L}][\p{L}\p{N}\p{M}_.-]*$/u.test(value ?? "")) {
          return label("Enter a valid BPMN identifier.", "أدخل معرّف BPMN صالحاً.");
        }
        const assigned = businessObject.$model.ids.assigned(value);
        if (assigned && assigned !== businessObject) return label("This ID is already in use.", "هذا المعرّف مستخدم بالفعل.");
      },
    }),
    nativeProperty(`${prefix}-name`, businessObject, "name", nameLabel),
    createPropertyEntry(`${prefix}-description`, label("Description", "الوصف"), {
      type: "textarea",
      read: () => documentation()?.text,
      write: (text, { modeling, moddle }, element) => {
        const existing = documentation();
        if (existing && text) {
          modeling.updateModdleProperties(element, existing, { text });
          return;
        }
        const values = (businessObject.documentation ?? []).filter((item) => item !== existing);
        if (text) values.push(createChild(moddle, businessObject, "bpmn:Documentation", { text }));
        modeling.updateModdleProperties(element, businessObject, { documentation: values });
      },
    }),
  ];
}
