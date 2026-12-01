import { catalogOptions, ownerOptions, priorities } from "../../catalogs";
import { USER_TASK_SETTINGS } from "../../moddle/workflowTypes";
import { visibleVariables } from "../../validation/variables";
import { settingsField } from "../entries/PropertyEntry";
import { getSettings, label, options } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function UserTaskGroups(element, catalogs) {
  const owner = element.businessObject;
  const settings = getSettings(owner, USER_TASK_SETTINGS);
  const field = (name, en, ar, config) => settingsField(
    { owner, settingsType: USER_TASK_SETTINGS, prefix: "task" }, name, label(en, ar), config,
  );
  const checkbox = (name, en, ar) => field(name, en, ar, { type: "checkbox" });
  const select = (name, en, ar, choices, config) => field(name, en, ar, { type: "select", choices, ...config });
  const multi = (name, en, ar, choices) => field(name, en, ar, { type: "multi", choices });
  const duration = (name, en, ar) => field(name, en, ar, { type: "duration" });
  const delegation = checkbox("allowDelegation", "Allow delegation", "السماح بالتفويض");
  const assignment = [
    select("assignmentType", "Assignment type", "نوع الإسناد", options([
      ["user", "User", "مستخدم"], ["role", "Role", "دور"], ["department", "Department", "إدارة"],
    ])),
  ];
  if (settings?.assignmentType === "user") {
    assignment.push(select("assignedUser", "Assigned user", "المستخدم المكلّف", catalogOptions(catalogs.users)));
  }
  if (settings?.assignmentType === "role") {
    assignment.push(
      select("assignedRole", "Assigned role", "الدور المكلّف", catalogOptions(catalogs.roles)),
      select("assignmentDepartmentScope", "Department scope", "نطاق الإدارة", options([
        ["any", "Any department", "أي إدارة"],
        ["request", "Request department", "إدارة الطلب"],
        ["specific", "Specific department", "إدارة محددة"],
      ])),
    );
  }
  if (settings?.assignmentType === "department" ||
      (settings?.assignmentType === "role" && settings.assignmentDepartmentScope === "specific")) {
    assignment.push(select("assignedDepartment", "Assigned department", "الإدارة المكلّفة", catalogOptions(catalogs.departments)));
  }
  const decisions = [...visibleVariables(owner).values()]
    .filter(({ dataType }) => dataType === "string" || dataType === "enum")
    .map(({ name }) => ({ value: name, label: name }));
  const selectedForm = catalogs.forms?.find(({ id }) => id === settings?.formId);
  const formVersion = selectedForm?.versions?.find(({ id }) => id === settings?.formVersion);
  const resetFormFields = { requiredFields: [], readOnlyFields: [] };
  const attachments = settings?.allowAttachments ? [
    multi("allowedFileTypes", "Allowed file types", "أنواع الملفات المسموح بها", options([
      ["pdf", "PDF", "PDF"], ["docx", "DOCX", "DOCX"], ["images", "Images", "صور"],
    ])),
    field("maximumAttachmentSize", "Maximum attachment size (MB)", "الحد الأقصى لحجم المرفق (ميغابايت)", { type: "number", min: 1, step: 1 }),
  ] : [];

  return [
    group("workflow-task", label("User task", "مهمة مستخدم"), [
      ...identityEntries("task", owner, label("Task ID", "معرّف المهمة"), label("Task name", "اسم المهمة")),
      select("priority", "Priority", "الأولوية", priorities()),
    ], true),
    group("workflow-assignment", label("Assignment", "الإسناد"), [
      ...assignment,
      multi("candidateUsers", "Candidate users", "المستخدمون المرشحون", catalogOptions(catalogs.users)),
      multi("candidateGroups", "Candidate groups", "المجموعات المرشحة", catalogOptions(catalogs.groups)),
      delegation,
      checkbox("allowReassignment", "Allow reassignment", "السماح بإعادة الإسناد"),
      select("assignmentStrategy", "Assignment strategy", "استراتيجية الإسناد", options([
        ["direct", "Direct", "مباشر"], ["roundRobin", "Round robin", "بالتناوب"], ["manager", "Manager", "المدير"],
      ])),
      ...(settings?.assignmentStrategy === "manager"
        ? [select("managerSource", "Manager source", "مصدر تحديد المدير", options([
          ["directManager", "Employee’s direct manager", "المدير المباشر للموظف"],
          ["requestDepartmentManager", "Manager of the request’s department", "مدير الإدارة المرتبطة بالطلب"],
        ]))]
        : []),
    ]),
    group("workflow-actions", label("Task actions", "إجراءات المهمة"), [
      checkbox("allowApproval", "Allow approval", "السماح بالموافقة"),
      checkbox("allowRejection", "Allow rejection", "السماح بالرفض"),
      checkbox("allowReturn", "Allow return", "السماح بالإرجاع"),
      checkbox("allowForward", "Allow forward", "السماح بالإحالة"),
      { ...delegation, id: "task-action-allowDelegation" },
      checkbox("requireApprovalComment", "Require approval comment", "طلب تعليق على الموافقة"),
      checkbox("requireRejectionReason", "Require rejection reason", "طلب سبب الرفض"),
      checkbox("requireSignature", "Require signature", "طلب التوقيع"),
      select("decisionVariable", "Decision variable", "متغير القرار", decisions, {
        description: label("Receives approved, rejected, or returned for the corresponding action.", "يتلقى approved أو rejected أو returned حسب الإجراء."),
      }),
    ]),
    group("workflow-forms", label("Forms and attachments", "النماذج والمرفقات"), [
      select("formId", "Form ID", "معرّف النموذج", catalogOptions(catalogs.forms), {
        patch: (formId) => ({ formId, formVersion: undefined, ...resetFormFields }),
      }),
      select("formVersion", "Form version", "إصدار النموذج", catalogOptions(selectedForm?.versions), {
        patch: (version) => ({ formVersion: version, ...resetFormFields }),
      }),
      multi("requiredFields", "Required fields", "الحقول المطلوبة", catalogOptions(formVersion?.fields)),
      multi("readOnlyFields", "Read-only fields", "حقول القراءة فقط", catalogOptions(formVersion?.fields)),
      checkbox("allowAttachments", "Allow attachments", "السماح بالمرفقات"),
      ...attachments,
    ]),
    group("workflow-deadline", label("Deadlines and escalation", "المهل والتصعيد"), [
      duration("dueDuration", "Due duration", "مهلة الإنجاز"),
      checkbox("workingDaysOnly", "Working days only", "أيام العمل فقط"),
      checkbox("reminderEnabled", "Reminder enabled", "تفعيل التذكير"),
      ...(settings?.reminderEnabled ? [duration("reminderInterval", "Reminder interval", "فترة التذكير")] : []),
      checkbox("escalationEnabled", "Escalation enabled", "تفعيل التصعيد"),
      ...(settings?.escalationEnabled || settings?.onTimeout === "escalate"
        ? [select("escalationTarget", "Escalation target", "جهة التصعيد", ownerOptions(catalogs))]
        : []),
      select("onTimeout", "On timeout", "عند انتهاء المهلة", options([
        ["notify", "Notify", "إشعار"], ["escalate", "Escalate", "تصعيد"], ["cancel", "Cancel", "إلغاء"],
      ])),
    ]),
    group("workflow-notifications", label("Notifications", "الإشعارات"), [
      checkbox("notifyOnAssignment", "Notify on assignment", "إشعار عند الإسناد"),
      checkbox("notifyOnCompletion", "Notify on completion", "إشعار عند الإكمال"),
      checkbox("notifyOnRejection", "Notify on rejection", "إشعار عند الرفض"),
      multi("notificationChannels", "Notification channels", "قنوات الإشعار", options([
        ["inApp", "In-app", "داخل التطبيق"], ["email", "Email", "البريد الإلكتروني"], ["sms", "SMS", "رسالة نصية"],
      ])),
      select("notificationTemplate", "Notification template", "قالب الإشعار", catalogOptions(catalogs.notificationTemplates)),
    ]),
  ];
}
