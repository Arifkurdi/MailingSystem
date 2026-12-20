import { SelectEntry } from "@bpmn-io/properties-panel";
import { jsx } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useEffect, useState } from "@bpmn-io/properties-panel/preact/hooks";
import { catalogOptions } from "../../catalogs";
import { label } from "../utils/propertyHelpers";

export function DepartmentRoleEntry({ directory, departmentId, ...props }) {
  const [result, setResult] = useState(null);
  const { labels } = directory;

  useEffect(() => {
    if (!departmentId) return;
    const controller = new AbortController();
    directory.getRoles(departmentId, controller.signal).then(roles => {
      if (!controller.signal.aborted) setResult({ roles });
    }).catch(() => {
      if (!controller.signal.aborted) setResult({ error: true });
    });
    return () => controller.abort();
  }, [directory, departmentId]);

  const value = props.getValue();
  const choices = catalogOptions(result?.roles);
  const loading = Boolean(departmentId && !result);
  const unavailable = value && (!departmentId || (result?.roles &&
    !choices.some(choice => choice.value === value)));
  const options = [
    { value: "", label: label("Select a role…", "اختر دورًا وظيفيًا…") },
    ...choices,
  ];
  if (value && !choices.some(choice => choice.value === value)) {
    options.push({ value, label: value, disabled: true });
  }

  const description = [
    !departmentId && labels.SelectDepartmentFirst,
    loading && labels.LoadingDepartmentRoles,
    result?.error && labels.LoadDepartmentRolesFailed,
    result?.roles?.length === 0 && labels.NoAvailableRoles,
    unavailable && labels.AssignmentUnavailable,
  ].filter(Boolean).join(" ");

  return jsx(SelectEntry, {
    ...props,
    getOptions: () => options,
    disabled: !departmentId || loading || (!value && choices.length === 0),
    description,
  });
}
