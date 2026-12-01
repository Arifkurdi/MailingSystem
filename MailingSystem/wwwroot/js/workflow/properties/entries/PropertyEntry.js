import {
  CheckboxEntry,
  CheckboxGroup,
  NumberFieldEntry,
  SelectEntry,
  TextAreaEntry,
  TextFieldEntry,
  isCheckboxEntryEdited,
  isNumberFieldEntryEdited,
  isSelectEntryEdited,
  isTextAreaEntryEdited,
  isTextFieldEntryEdited,
} from "@bpmn-io/properties-panel";
import { jsx, jsxs } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useService } from "bpmn-js-properties-panel";
import { DurationEntry } from "./DurationEntry";
import { getSettings, label, updateSettings } from "../utils/propertyHelpers";

const controls = {
  text: [TextFieldEntry, isTextFieldEntryEdited],
  textarea: [TextAreaEntry, isTextAreaEntryEdited],
  number: [NumberFieldEntry, isNumberFieldEntryEdited],
  select: [SelectEntry, isSelectEntryEdited],
  checkbox: [CheckboxEntry, isCheckboxEntryEdited],
  duration: [DurationEntry, isNumberFieldEntryEdited],
  multi: [CheckboxGroup, (node) => Boolean(node?.checked || node?.querySelector("input:checked"))],
  readonly: [ReadOnlyEntry, () => false],
};
const immediate = (callback) => callback;

export function property(id, text, config) {
  return {
    id,
    label: text,
    component: PropertyEntry,
    isEdited: controls[config.type ?? "text"][1],
    config,
  };
}

export function settingsField(context, name, text, config = {}) {
  const { settingsType, owner, prefix } = context;
  return property(`${prefix}-${name}`, text, {
    ...config,
    read: () => getSettings(owner, settingsType)?.get(name),
    write: (value, services, element) => {
      const patch = config.patch?.(value) ?? { [name]: value };
      updateSettings(services, element, owner, settingsType, patch);
    },
  });
}

export function itemField(id, item, name, text, config = {}) {
  return property(`${id}-${name}`, text, {
    ...config,
    read: () => item.get(name),
    write: (value, { modeling }, element) => {
      modeling.updateModdleProperties(element, item, config.patch?.(value) ?? { [name]: value });
    },
  });
}

function PropertyEntry({ element, id, label: fieldLabel, config }) {
  const modeling = useService("modeling");
  const moddle = useService("moddle");
  const debounce = useService("debounceInput");
  const commandStack = useService("commandStack");
  const {
    type = "text", read, write, choices = [], empty = true,
    disabled, description, validate, min, step, preserveMissing = true, commitInvalid = false,
  } = config;
  const value = read();
  const selected = Array.isArray(value) ? value : [value].filter(Boolean);
  const missing = preserveMissing
    ? selected.filter((item) => !choices.some(({ value }) => value === item))
    : [];
  const available = [
    ...choices,
    ...missing.map((item) => ({
      value: item, label: `${item} (${label("unavailable", "غير متاح")})`,
      disabled: type === "select",
    })),
  ];
  const isChoice = type === "select" || type === "multi";
  const fallback = type === "multi" ? [] : type === "checkbox" ? false : "";
  const Control = controls[type][0];

  return jsx(Control, {
    element,
    id,
    label: fieldLabel,
    debounce: type === "number" || type === "duration" ? immediate : debounce,
    disabled: disabled || (isChoice && available.length === 0),
    description: isChoice && available.length === 0
      ? description || label("No options available.", "لا توجد خيارات متاحة.")
      : description,
    getValue: () => read() ?? fallback,
    setValue: (newValue, error) => {
      if (error && !commitInvalid) return;
      const value = newValue === "" ? undefined : newValue;
      write?.(value, { modeling, moddle, commandStack }, element);
    },
    getOptions: () => empty
      ? [{ value: "", label: label("Select…", "اختر…") }, ...available]
      : available,
    options: available,
    validate,
    min,
    step,
  }, element);
}

function ReadOnlyEntry({ id, label, getValue }) {
  const inputId = `bio-properties-panel-${id}`;
  return jsxs("div", {
    class: "bio-properties-panel-entry",
    "data-entry-id": id,
    children: [
      jsx("label", { for: inputId, class: "bio-properties-panel-label", children: label }),
      jsx("input", {
        id: inputId, class: "bio-properties-panel-input", type: "text",
        readOnly: true, value: getValue(),
      }),
    ],
  });
}
