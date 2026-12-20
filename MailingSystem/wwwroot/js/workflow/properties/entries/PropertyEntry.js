import {
  CheckboxEntry,
  SelectEntry,
  TextAreaEntry,
  TextFieldEntry,
  isCheckboxEntryEdited,
  isSelectEntryEdited,
  isTextAreaEntryEdited,
  isTextFieldEntryEdited,
} from "@bpmn-io/properties-panel";
import { jsx, jsxs } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useService } from "bpmn-js-properties-panel";
import { DepartmentRoleEntry } from "./DepartmentRoleEntry";
import { UserSearchEntry } from "./UserSearchEntry";
import { getSettings, label, updateSettings } from "../utils/propertyHelpers";

const controls = {
  text: [TextFieldEntry, isTextFieldEntryEdited],
  textarea: [TextAreaEntry, isTextAreaEntryEdited],
  select: [SelectEntry, isSelectEntryEdited],
  checkbox: [CheckboxEntry, isCheckboxEntryEdited],
  radio: [RadioEntry],
  "department-role": [DepartmentRoleEntry, isSelectEntryEdited],
  "user-search": [UserSearchEntry],
  readonly: [ReadOnlyEntry, () => false],
};

export function createPropertyEntry(id, text, entryOptions) {
  const [Control, isEdited] = controls[entryOptions.type ?? "text"];
  return {
    id,
    label: text,
    component: WorkflowPropertyEntry,
    isEdited: isEdited ?? (() => Boolean(entryOptions.read()?.length)),
    Control,
    entryOptions,
  };
}

export function createSettingsEntry({ settingsType, settingsOwner, prefix }, name, text, entryOptions = {}) {
  return createPropertyEntry(`${prefix}-${name}`, text, {
    ...entryOptions,
    read: () => {
      const value = getSettings(settingsOwner, settingsType)?.get(name);
      return entryOptions.normalizeValue ? entryOptions.normalizeValue(value) : value;
    },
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
    disabled, description, placeholder, validate,
    directory, multiple, departmentId, roleId, roleAssignment,
  } = entryOptions;
  const fallback = type === "checkbox" ? false : "";

  const controlProps = {
    element,
    id,
    label: fieldLabel,
    debounce,
    disabled,
    description,
    getValue: () => read() ?? fallback,
    setValue: (newValue, error) => {
      if (error) return;
      const value = newValue === "" ? undefined : newValue;
      write?.(value, { modeling, moddle, commandStack }, element);
    },
    validate,
    directory, multiple, departmentId, roleId, roleAssignment,
  };

  if (type === "department-role" || type === "user-search") {
    return jsx(Control, controlProps, JSON.stringify([element.id, roleAssignment, departmentId, roleId]));
  }
  if (!["select", "radio"].includes(type)) return jsx(Control, controlProps, element);

  const value = read();
  const available = [...choices];
  if (value && !choices.some((choice) => choice.value === value)) {
    available.push({
      value,
      label: `${value} (${label("unavailable", "غير متاح")})`,
      disabled: true,
    });
  }
  if (available.length === 0) {
    controlProps.disabled = true;
    controlProps.description = description || label("No options available.", "لا توجد خيارات متاحة.");
  }
  if (type === "radio") {
    return jsx(RadioEntry, {
      ...controlProps, choices: available, description: controlProps.description || (!value ? placeholder : undefined),
    }, element);
  }

  return jsx(SelectEntry, {
    ...controlProps,
    getOptions: () => empty
      ? [{ value: "", label: placeholder || label("Select…", "اختر…") }, ...available]
      : available,
  }, element);
}

function RadioEntry({ id, label: fieldLabel, getValue, setValue, choices, description }) {
  const value = getValue();
  const inputName = `bio-properties-panel-${id}`;
  return jsxs("fieldset", {
    class: "bio-properties-panel-entry workflow-assignment-type",
    "data-entry-id": id,
    "aria-describedby": description ? `${inputName}-description` : undefined,
    children: [
      jsx("legend", { class: "bio-properties-panel-label", children: fieldLabel }),
      jsx("div", {
        class: "workflow-assignment-choices",
        children: choices.map(choice => jsxs("label", {
          class: "workflow-assignment-choice",
          children: [
            jsx("input", {
              type: "radio", name: inputName, value: choice.value, checked: value === choice.value,
              disabled: choice.disabled, onChange: () => setValue(choice.value),
            }),
            jsx("span", { children: choice.label }),
          ],
        }, choice.value)),
      }),
      description && jsx("p", {
        id: `${inputName}-description`, class: "workflow-assignment-help", children: description,
      }),
    ],
  });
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
