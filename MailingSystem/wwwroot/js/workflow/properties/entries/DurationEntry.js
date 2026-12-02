import { NumberFieldEntry, SelectEntry, TextFieldEntry } from "@bpmn-io/properties-panel";
import { jsx, jsxs } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useEffect, useState } from "@bpmn-io/properties-panel/preact/hooks";
import { label, options } from "../utils/propertyHelpers";

const units = {
  seconds: ["PT", "S"],
  minutes: ["PT", "M"],
  hours: ["PT", "H"],
  days: ["P", "D"],
  weeks: ["P", "W"],
};

function parseDuration(value) {
  for (const [unit, [prefix, suffix]] of Object.entries(units)) {
    const match = new RegExp(`^${prefix}([0-9]+)${suffix}$`).exec(value);
    if (match) return { amount: Number(match[1]), unit };
  }
}

function durationValue(amount, unit) {
  if (amount === "" || amount == null) return undefined;
  const [prefix, suffix] = units[unit];
  return `${prefix}${amount}${suffix}`;
}

export function DurationEntry(props) {
  const { id, getValue, setValue } = props;
  const value = getValue();
  const parsed = parseDuration(value);
  const [unit, setUnit] = useState(parsed?.unit ?? "hours");
  useEffect(() => {
    if (parsed) setUnit(parsed.unit);
  }, [parsed?.unit]);

  if (value && !parsed) {
    return jsx(TextFieldEntry, {
      ...props,
      description: label("ISO 8601 duration, for example PT1H30M.", "مدة بتنسيق ISO 8601 مثل PT1H30M."),
      validate: (input) => input && !/^P(?=\d|T\d)(?:\d+W|(?:\d+Y)?(?:\d+M)?(?:\d+D)?(?:T(?=\d)(?:\d+H)?(?:\d+M)?(?:\d+(?:\.\d+)?S)?)?)$/.test(input)
        ? label("Enter an ISO 8601 duration.", "أدخل مدة بتنسيق ISO 8601.")
        : undefined,
    });
  }

  return jsxs("div", {
    class: "workflow-duration",
    children: [
      jsx(NumberFieldEntry, {
        ...props,
        min: 1,
        step: 1,
        getValue: () => parsed?.amount,
        setValue: (amount, error) => {
          if (!error) setValue(durationValue(amount, unit));
        },
      }),
      jsx(SelectEntry, {
        id: `${id}-unit`,
        element: props.element,
        label: label("Unit", "الوحدة"),
        disabled: props.disabled,
        getValue: () => parsed?.unit ?? unit,
        setValue: (next) => {
          setUnit(next);
          if (parsed) setValue(durationValue(parsed.amount, next));
        },
        getOptions: () => options([
          ["seconds", "Seconds", "ثوانٍ"],
          ["minutes", "Minutes", "دقائق"],
          ["hours", "Hours", "ساعات"],
          ["days", "Days", "أيام"],
          ["weeks", "Weeks", "أسابيع"],
        ]),
      }),
    ],
  });
}
