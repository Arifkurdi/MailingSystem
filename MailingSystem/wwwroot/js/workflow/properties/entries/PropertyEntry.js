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

export function createPropertyEntry(id, text, entryOptions) {
  const [Control, isEdited] = controls[entryOptions.type ?? "text"];
  return {
    id,
    label: text,
    component: WorkflowPropertyEntry,
    isEdited,
    Control,
    entryOptions,
  };
}

export function createSettingsEntry({ settingsType, settingsOwner, prefix }, name, text, entryOptions = {}) {
  return createPropertyEntry(`${prefix}-${name}`, text, {
    ...entryOptions,
    read: () => getSettings(settingsOwner, settingsType)?.get(name),
    write: (value, services, element) => {
      const properties = entryOptions.buildSettingsUpdate?.(value) ?? { [name]: value };
      updateSettings(services, element, settingsOwner, settingsType, properties);
    },
  });
}

export function createModdleItemEntry(id, moddleRecord, name, text, entryOptions = {}) {
  return createPropertyEntry(`${id}-${name}`, text, {
    ...entryOptions,
    read: () => moddleRecord.get(name),
    write: (value, { modeling }, element) => {
      modeling.updateModdleProperties(element, moddleRecord, entryOptions.buildSettingsUpdate?.(value) ?? { [name]: value });
    },
  });
}

function WorkflowPropertyEntry({ element, id, label: fieldLabel, Control, entryOptions }) {
  const modeling = useService("modeling");
  const moddle = useService("moddle");
  const debounce = useService("debounceInput");
  const commandStack = useService("commandStack");
  const {
    type = "text", read, write, choices = [], empty = true,
    disabled, description, validate, min, step, commitInvalid = false,
  } = entryOptions;
  const fallback = type === "multi" ? [] : type === "checkbox" ? false : "";

  const controlProps = {
    element,
    id,
    label: fieldLabel,
    debounce: type === "number" || type === "duration" ? immediate : debounce,
    disabled,
    description,
    getValue: () => read() ?? fallback,
    setValue: (newValue, error) => {
      if (error && !commitInvalid) return;
      const value = newValue === "" ? undefined : newValue;
      write?.(value, { modeling, moddle, commandStack }, element);
    },
    validate,
    min,
    step,
  };

  if (type !== "select" && type !== "multi") return jsx(Control, controlProps, element);

  const value = read();
  const selected = Array.isArray(value) ? value : [value].filter(Boolean);
  const available = [...choices];
  for (const selectedValue of selected) {
    if (!choices.some(({ value }) => value === selectedValue)) {
      available.push({
        value: selectedValue,
        label: `${selectedValue} (${label("unavailable", "غير متاح")})`,
        disabled: type === "select",
      });
    }
  }
  if (available.length === 0) {
    controlProps.disabled = true;
    controlProps.description = description || label("No options available.", "لا توجد خيارات متاحة.");
  }
  if (type === "multi") return jsx(CheckboxGroup, { ...controlProps, options: available }, element);

  return jsx(SelectEntry, {
    ...controlProps,
    getOptions: () => empty
      ? [{ value: "", label: label("Select…", "اختر…") }, ...available]
      : available,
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
