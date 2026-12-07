import { catalogOptions, ownerOptions, priorities } from "../../catalogs";
import { USER_TASK_SETTINGS } from "../../moddle/workflowModdleTypes";
import { visibleVariables } from "../../validation/variables";
import { createSettingsEntry } from "../entries/PropertyEntry";
import { getSettings, label, options } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function UserTaskGroups(element, catalogs) {
  const businessObject = element.businessObject;
  const settings = getSettings(businessObject, USER_TASK_SETTINGS);
  const taskSettings = {
    settingsOwner: businessObject,
    settingsType: USER_TASK_SETTINGS,
    prefix: "task",
  };
  const taskEntry = (name, en, ar, entryOptions) =>
    createSettingsEntry(taskSettings, name, label(en, ar), entryOptions);
  const delegation = taskEntry("allowDelegation", "Allow delegation", "السماح بالتفويض", { type: "checkbox" });
  const assignment = [
    taskEntry("assignmentType", "Assignment type", "نوع الإسناد", {
      type: "select",
      choices: options([
        ["user", "User", "مستخدم"],
        ["role", "Role", "دور"],
        ["department", "Department", "إدارة"],
      ]),
    }),
  ];
  if (settings?.assignmentType === "user") {
    assignment.push(taskEntry("assignedUser", "Assigned user", "المستخدم المكلّف", { type: "select", choices: catalogOptions(catalogs.users) }));
  }
  if (settings?.assignmentType === "role") {
    assignment.push(
      taskEntry("assignedRole", "Assigned role", "الدور المكلّف", { type: "select", choices: catalogOptions(catalogs.roles) }),
      taskEntry("assignmentDepartmentScope", "Department scope", "نطاق الإدارة", { type: "select", choices: options([
        ["any", "Any department", "أي إدارة"],
        ["request", "Request department", "إدارة الطلب"],
        ["specific", "Specific department", "إدارة محددة"],
      ]) }),
    );
  }
  if (settings?.assignmentType === "department" ||
      (settings?.assignmentType === "role" && settings.assignmentDepartmentScope === "specific")) {
    assignment.push(taskEntry("assignedDepartment", "Assigned department", "الإدارة المكلّفة", { type: "select", choices: catalogOptions(catalogs.departments) }));
  }
  const decisions = [...visibleVariables(businessObject).values()]
    .filter(({ dataType }) => dataType === "string" || dataType === "enum")
    .map(({ name }) => ({ value: name, label: name }));
  const selectedForm = catalogs.forms?.find(({ id }) => id === settings?.formId);
  const formVersion = selectedForm?.versions?.find(({ id }) => id === settings?.formVersion);
  const resetFormFields = { requiredFields: [], readOnlyFields: [] };
  const attachments = settings?.allowAttachments ? [
    taskEntry("allowedFileTypes", "Allowed file types", "أنواع الملفات المسموح بها", { type: "multi", choices: options([
      ["pdf", "PDF", "PDF"], ["docx", "DOCX", "DOCX"], ["images", "Images", "صور"],
    ]) }),
    taskEntry("maximumAttachmentSize", "Maximum attachment size (MB)", "الحد الأقصى لحجم المرفق (ميغابايت)", { type: "number", min: 1, step: 1 }),
  ] : [];

  return [
    group("workflow-task", label("User task", "مهمة مستخدم"), [
      ...identityEntries("task", businessObject, label("Task ID", "معرّف المهمة"), label("Task name", "اسم المهمة")),
      taskEntry("priority", "Priority", "الأولوية", { type: "select", choices: priorities() }),
    ], true),
    group("workflow-assignment", label("Assignment", "الإسناد"), [
      ...assignment,
      taskEntry("candidateUsers", "Candidate users", "المستخدمون المرشحون", { type: "multi", choices: catalogOptions(catalogs.users) }),
      taskEntry("candidateGroups", "Candidate groups", "المجموعات المرشحة", { type: "multi", choices: catalogOptions(catalogs.groups) }),
      delegation,
      taskEntry("allowReassignment", "Allow reassignment", "السماح بإعادة الإسناد", { type: "checkbox" }),
      taskEntry("assignmentStrategy", "Assignment strategy", "استراتيجية الإسناد", { type: "select", choices: options([
        ["direct", "Direct", "مباشر"], ["roundRobin", "Round robin", "بالتناوب"], ["manager", "Manager", "المدير"],
      ]) }),
      ...(settings?.assignmentStrategy === "manager"
        ? [taskEntry("managerSource", "Manager source", "مصدر تحديد المدير", { type: "select", choices: options([
          ["directManager", "Employee’s direct manager", "المدير المباشر للموظف"],
          ["requestDepartmentManager", "Manager of the request’s department", "مدير الإدارة المرتبطة بالطلب"],
        ]) })]
        : []),
    ]),
    group("workflow-actions", label("Task actions", "إجراءات المهمة"), [
      taskEntry("allowApproval", "Allow approval", "السماح بالموافقة", { type: "checkbox" }),
      taskEntry("allowRejection", "Allow rejection", "السماح بالرفض", { type: "checkbox" }),
      taskEntry("allowReturn", "Allow return", "السماح بالإرجاع", { type: "checkbox" }),
      taskEntry("allowForward", "Allow forward", "السماح بالإحالة", { type: "checkbox" }),
      { ...delegation, id: "task-action-allowDelegation" },
      taskEntry("requireApprovalComment", "Require approval comment", "طلب تعليق على الموافقة", { type: "checkbox" }),
      taskEntry("requireRejectionReason", "Require rejection reason", "طلب سبب الرفض", { type: "checkbox" }),
      taskEntry("requireSignature", "Require signature", "طلب التوقيع", { type: "checkbox" }),
      taskEntry("decisionVariable", "Decision variable", "متغير القرار", {
        type: "select",
        choices: decisions,
        description: label("Receives approved, rejected, or returned for the corresponding action.", "يتلقى approved أو rejected أو returned حسب الإجراء."),
      }),
    ]),
    group("workflow-forms", label("Forms and attachments", "النماذج والمرفقات"), [
      taskEntry("formId", "Form ID", "معرّف النموذج", {
        type: "select",
        choices: catalogOptions(catalogs.forms),
        buildSettingsUpdate: (formId) => ({ formId, formVersion: undefined, ...resetFormFields }),
      }),
      taskEntry("formVersion", "Form version", "إصدار النموذج", {
        type: "select",
        choices: catalogOptions(selectedForm?.versions),
        buildSettingsUpdate: (version) => ({ formVersion: version, ...resetFormFields }),
      }),
      taskEntry("requiredFields", "Required fields", "الحقول المطلوبة", { type: "multi", choices: catalogOptions(formVersion?.fields) }),
      taskEntry("readOnlyFields", "Read-only fields", "حقول القراءة فقط", { type: "multi", choices: catalogOptions(formVersion?.fields) }),
      taskEntry("allowAttachments", "Allow attachments", "السماح بالمرفقات", { type: "checkbox" }),
      ...attachments,
    ]),
    group("workflow-deadline", label("Deadlines and escalation", "المهل والتصعيد"), [
      taskEntry("dueDuration", "Due duration", "مهلة الإنجاز", { type: "duration" }),
      taskEntry("workingDaysOnly", "Working days only", "أيام العمل فقط", { type: "checkbox" }),
      taskEntry("reminderEnabled", "Reminder enabled", "تفعيل التذكير", { type: "checkbox" }),
      ...(settings?.reminderEnabled ? [taskEntry("reminderInterval", "Reminder interval", "فترة التذكير", { type: "duration" })] : []),
      taskEntry("escalationEnabled", "Escalation enabled", "تفعيل التصعيد", { type: "checkbox" }),
      ...(settings?.escalationEnabled || settings?.onTimeout === "escalate"
        ? [taskEntry("escalationTarget", "Escalation target", "جهة التصعيد", { type: "select", choices: ownerOptions(catalogs) })]
        : []),
      taskEntry("onTimeout", "On timeout", "عند انتهاء المهلة", { type: "select", choices: options([
        ["notify", "Notify", "إشعار"], ["escalate", "Escalate", "تصعيد"], ["cancel", "Cancel", "إلغاء"],
      ]) }),
    ]),
    group("workflow-notifications", label("Notifications", "الإشعارات"), [
      taskEntry("notifyOnAssignment", "Notify on assignment", "إشعار عند الإسناد", { type: "checkbox" }),
      taskEntry("notifyOnCompletion", "Notify on completion", "إشعار عند الإكمال", { type: "checkbox" }),
      taskEntry("notifyOnRejection", "Notify on rejection", "إشعار عند الرفض", { type: "checkbox" }),
      taskEntry("notificationChannels", "Notification channels", "قنوات الإشعار", { type: "multi", choices: options([
        ["inApp", "In-app", "داخل التطبيق"], ["email", "Email", "البريد الإلكتروني"], ["sms", "SMS", "رسالة نصية"],
      ]) }),
      taskEntry("notificationTemplate", "Notification template", "قالب الإشعار", { type: "select", choices: catalogOptions(catalogs.notificationTemplates) }),
    ]),
  ];
}
