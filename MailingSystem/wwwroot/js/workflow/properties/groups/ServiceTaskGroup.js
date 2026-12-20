import { catalogOptions } from "../../catalogs";
import { SERVICE_TASK_SETTINGS } from "../../moddle/workflowModdleTypes";
import { createSettingsEntry } from "../entries/PropertyEntry";
import { getSettings, label, options } from "../utils/propertyHelpers";
import { group } from "./IdentityGroup";

export function ServiceTaskAssignmentGroup(task, directory) {
  const context = {
    settingsOwner: task,
    settingsType: SERVICE_TASK_SETTINGS,
    prefix: "task",
  };
  const assignmentType = getSettings(
    task,
    SERVICE_TASK_SETTINGS,
  )?.assignmentType;
  const entries = [
    createSettingsEntry(
      context,
      "assignmentType",
      label("Assign to", "إسناد إلى"),
      {
        type: "radio",
        choices: options([
          ["user", "Specific user", "مستخدم محدد"],
          ["department", "Department", "إدارة"],
        ]),
        description:
          assignmentType === "department"
            ? label(
                "Any eligible member of the department can complete the task.",
                "يمكن لأي عضو مؤهل في الإدارة إكمال المهمة.",
              )
            : undefined,
        placeholder: label(
          "Choose a user or department to assign this task.",
          "اختر مستخدمًا أو إدارة لإسناد هذه المهمة.",
        ),
        buildSettingsUpdate: (value) => ({
          assignmentType: value,
          assignedUser: undefined,
          assignedDepartment: undefined,
          assignedRole: undefined,
          assignmentDepartmentScope: undefined,
        }),
      },
    ),
  ];
  if (assignmentType === "user") {
    entries.push(
      createSettingsEntry(
        context,
        "assignedUser",
        label("Assigned user", "المستخدم المكلّف"),
        { type: "user-search", directory },
      ),
    );
  }
  if (assignmentType === "department") {
    entries.push(
      createSettingsEntry(
        context,
        "assignedDepartment",
        label("Assigned department", "الإدارة المكلّفة"),
        {
          type: "select",
          choices: catalogOptions(directory.departments),
          placeholder: label("Select a department…", "اختر إدارة…"),
          description:
            directory.departments.length === 0
              ? label("No departments available.", "لا توجد إدارات متاحة.")
              : undefined,
        },
      ),
    );
  }
  return group("workflow-assignment", label("Assignment", "الإسناد"), entries);
}
