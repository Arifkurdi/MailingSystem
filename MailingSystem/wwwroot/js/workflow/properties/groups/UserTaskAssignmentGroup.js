import { catalogOptions } from "../../catalogs";
import { USER_TASK_SETTINGS } from "../../moddle/workflowModdleTypes";
import { createSettingsEntry } from "../entries/PropertyEntry";
import { getSettings, label } from "../utils/propertyHelpers";
import { group } from "./IdentityGroup";

export function UserTaskAssignmentGroup(task, directory) {
  const context = {
    settingsOwner: task,
    settingsType: USER_TASK_SETTINGS,
    prefix: "task",
  };
  const settings = getSettings(task, USER_TASK_SETTINGS);
  const { assignmentType, assignedDepartment, assignedRole } = settings ?? {};
  const { labels } = directory;
  const departmentId = directory.departments.find(
    department => department.id === assignedDepartment?.toLowerCase(),
  )?.id;
  const entries = [
    createSettingsEntry(
      context,
      "assignmentType",
      labels.AssignmentType,
      {
        type: "radio",
        choices: [
          { value: "user", label: labels.UserAssignment },
          { value: "department", label: labels.DepartmentAssignment },
          { value: "role", label: labels.RoleAssignment },
        ],
        description:
          assignmentType === "department"
            ? labels.DepartmentManagerApproval
            : undefined,
        placeholder: label(
          "Choose an assignment type.",
          "اختر نوع الإسناد.",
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
  if (assignmentType === "department" || assignmentType === "role") {
    entries.push(
      createSettingsEntry(
        context,
        "assignedDepartment",
        labels.AssignedDepartment,
        {
          type: "select",
          choices: catalogOptions(directory.departments),
          normalizeValue: value => value?.toLowerCase(),
          placeholder: label("Select a department…", "اختر إدارة…"),
          description: assignedDepartment && !departmentId
            ? labels.InvalidAssignedDepartment
            : undefined,
          buildSettingsUpdate: (value) => ({
            assignedDepartment: value,
            assignedRole: undefined,
            assignedUser: undefined,
          }),
        },
      ),
    );
  }
  if (assignmentType === "role") {
    entries.push(createSettingsEntry(context, "assignedRole", labels.AssignedRole, {
      type: "department-role",
      directory,
      departmentId,
      normalizeValue: value => value?.toLowerCase(),
      buildSettingsUpdate: (value) => ({ assignedRole: value, assignedUser: undefined }),
    }));
  }
  if (assignmentType === "user" || assignmentType === "role") {
    const roleAssignment = assignmentType === "role";
    entries.push(createSettingsEntry(context, "assignedUser", labels.AssignedUser, {
      type: "user-search",
      directory,
      roleAssignment,
      departmentId: roleAssignment ? departmentId : undefined,
      roleId: roleAssignment ? assignedRole?.toLowerCase() : undefined,
    }));
  }
  return group("workflow-assignment", label("Assignment", "الإسناد"), entries);
}
