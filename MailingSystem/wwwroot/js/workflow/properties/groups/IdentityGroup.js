import { property } from "../entries/PropertyEntry";
import { createChild, label } from "../utils/propertyHelpers";

export function group(id, text, entries, shouldOpen = false) {
  return { id, label: text, entries, shouldOpen };
}

export function nativeProperty(id, owner, name, text, config = {}) {
  return property(id, text, {
    ...config,
    read: () => owner.get(name),
    write: (value, { modeling, commandStack }, element) => {
      if (owner === element.businessObject) {
        modeling.updateProperties(element, { [name]: value });
      } else if (name === "id") {
        commandStack.execute("properties-panel.multi-command-executor", [
          { cmd: "id.updateClaim", context: { id: owner.id, element: owner, claiming: false } },
          { cmd: "element.updateModdleProperties", context: { element, moddleElement: owner, properties: { id: value } } },
          { cmd: "id.updateClaim", context: { id: value, element: owner, claiming: true } },
        ]);
      } else {
        modeling.updateModdleProperties(element, owner, { [name]: value });
      }
    },
  });
}

export function identityEntries(prefix, owner, idLabel, nameLabel) {
  const documentation = () => owner.documentation?.find((item) => item.textFormat === "text/plain");
  return [
    nativeProperty(`${prefix}-id`, owner, "id", idLabel, {
      validate: (value) => {
        if (!/^[_\p{L}][\p{L}\p{N}\p{M}_.-]*$/u.test(value ?? "")) {
          return label("Enter a valid BPMN identifier.", "أدخل معرّف BPMN صالحاً.");
        }
        const assigned = owner.$model.ids.assigned(value);
        if (assigned && assigned !== owner) return label("This ID is already in use.", "هذا المعرّف مستخدم بالفعل.");
      },
    }),
    nativeProperty(`${prefix}-name`, owner, "name", nameLabel),
    property(`${prefix}-description`, label("Description", "الوصف"), {
      type: "textarea",
      read: () => documentation()?.text,
      write: (text, { modeling, moddle }, element) => {
        const existing = documentation();
        if (existing && text) {
          modeling.updateModdleProperties(element, existing, { text });
          return;
        }
        const values = (owner.documentation ?? []).filter((item) => item !== existing);
        if (text) values.push(createChild(moddle, owner, "bpmn:Documentation", { text }));
        modeling.updateModdleProperties(element, owner, { documentation: values });
      },
    }),
  ];
}
