import { label, options } from "./properties/utils/propertyHelpers";

export const priorities = () =>
  options([
    // [value, en label, ar label]
    ["low", "Low", "منخفضة"],
    ["normal", "Normal", "عادية"],
    ["high", "High", "مرتفعة"],
  ]);

export const categories = () =>
  options([
    ["hr", "HR", "الموارد البشرية"],
    ["finance", "Finance", "المالية"],
    ["correspondence", "Correspondence", "المراسلات"],
  ]);

export function catalogOptions(items = []) {
  const entries = new Map();
  for (const { id, name } of items) {
    if (id && !entries.has(id))
      entries.set(id, { value: id, label: name || id });
  }
  return [...entries.values()];
}

export function ownerOptions(catalogs) {
  return [
    ...catalogOptions(catalogs.users).map((item) => ({
      value: `user:${item.value}`,
      label: `${label("User", "مستخدم")} · ${item.label}`,
    })),
    ...catalogOptions(catalogs.roles).map((item) => ({
      value: `role:${item.value}`,
      label: `${label("Role", "دور")} · ${item.label}`,
    })),
  ];
}

export const serviceOperations = [
  {
    id: "archiveDocument",
    en: "Archive document",
    ar: "أرشفة المستند",
    handler: "DocumentArchiveHandler",
    inputs: ["documentId"],
    outputs: ["archiveId"],
  },
  {
    id: "updateDocumentStatus",
    en: "Update document status",
    ar: "تحديث حالة المستند",
    handler: "DocumentStatusHandler",
    inputs: ["documentId", "status"],
  },
  {
    id: "generateReferenceNumber",
    en: "Generate reference number",
    ar: "إنشاء رقم مرجعي",
    handler: "ReferenceNumberHandler",
    inputs: ["documentId"],
    outputs: ["referenceNumber"],
  },
  {
    id: "attachDocument",
    en: "Attach document",
    ar: "إرفاق مستند",
    handler: "DocumentAttachmentHandler",
    inputs: ["documentId", "attachmentId"],
  },
  {
    id: "classifyDocument",
    en: "Classify document",
    ar: "تصنيف المستند",
    handler: "DocumentClassificationHandler",
    inputs: ["documentId", "classification"],
  },
  {
    id: "sendCorrespondence",
    en: "Send correspondence",
    ar: "إرسال مراسلة",
    handler: "SendCorrespondenceHandler",
    inputs: ["documentId", "recipientId"],
  },
  {
    id: "forwardCorrespondence",
    en: "Forward correspondence",
    ar: "إحالة مراسلة",
    handler: "ForwardCorrespondenceHandler",
    inputs: ["correspondenceId", "recipientId"],
  },
  {
    id: "registerIncomingLetter",
    en: "Register incoming letter",
    ar: "تسجيل خطاب وارد",
    handler: "IncomingLetterHandler",
    inputs: ["documentId"],
    outputs: ["referenceNumber"],
  },
  {
    id: "registerOutgoingLetter",
    en: "Register outgoing letter",
    ar: "تسجيل خطاب صادر",
    handler: "OutgoingLetterHandler",
    inputs: ["documentId"],
    outputs: ["referenceNumber"],
  },
  {
    id: "notifyUser",
    en: "Notify user",
    ar: "إشعار مستخدم",
    handler: "UserNotificationHandler",
    inputs: ["userId", "templateId"],
  },
  {
    id: "notifyDepartment",
    en: "Notify department",
    ar: "إشعار إدارة",
    handler: "DepartmentNotificationHandler",
    inputs: ["departmentId", "templateId"],
  },
  {
    id: "sendEmail",
    en: "Send email",
    ar: "إرسال بريد إلكتروني",
    handler: "SendEmailHandler",
    inputs: ["recipientId", "templateId"],
  },
];
