import BpmnModeler from "bpmn-js/lib/Modeler";
import BpmnViewer from "bpmn-js/lib/NavigatedViewer";
import "bpmn-js/dist/assets/diagram-js.css";
import "bpmn-js/dist/assets/bpmn-js.css";
import "bpmn-js/dist/assets/bpmn-font/css/bpmn.css";
import "@bpmn-io/properties-panel/dist/assets/properties-panel.css";
import {
  BpmnPropertiesPanelModule,
  BpmnPropertiesProviderModule,
} from "bpmn-js-properties-panel";
import workflowPropertiesProvider from "./workflow/properties/WorkflowPropertiesProvider";
import workflowModelingTools from "./workflow/WorkflowModelingTools";
import { workflowModdleExtensions } from "./workflow/moddle/workflowModdleTypes";
import { label, findOwningProcess } from "./workflow/properties/utils/propertyHelpers";
import {
  getAssignee, getDepartmentRoles, getOrganizationalUnits, getVersion, publishWorkflow,
  saveDraft, searchAssignees, validateWorkflow,
} from "./workflow/workflow-api";

const designer = document.getElementById("workflowDesigner");
const workspace = designer.querySelector(".workflow-workspace");
const toolbar = designer.querySelectorAll(".workflow-actions button");
const feedback = document.getElementById("workflowFeedback");
const status = document.getElementById("workflowSaveStatus");
const fileInput = document.getElementById("workflowFile");
const urls = designer.dataset;
let modeler;
let token;
let dirty = false;
let busy = false;
const invalidElementMarker = "workflow-invalid";
const markedElements = new Set();

function setStatus(message) {
  status.textContent = message;
  status.hidden = !message;
}

function showErrors(errors = []) {
  if (markedElements.size > 0) {
    const canvas = modeler.get("canvas");
    for (const element of markedElements) canvas.removeMarker(element, invalidElementMarker);
    modeler.get("overlays").remove({ type: invalidElementMarker });
    markedElements.clear();
  }

  feedback.hidden = errors.length === 0;
  feedback.replaceChildren();
  if (!errors.length) return;

  const list = document.createElement("ul");
  list.className = "mb-0";
  for (const { message, elementId } of errors) {
    const item = document.createElement("li");
    const element = elementId && modeler?.get("elementRegistry").get(elementId);
    const canvas = element && modeler.get("canvas");
    if (element && element !== canvas.getRootElement()) {
      if (!markedElements.has(element)) {
        canvas.addMarker(element, invalidElementMarker);
        markedElements.add(element);
        if (!element.waypoints) {
          const badge = document.createElement("span");
          badge.className = "workflow-invalid-badge";
          badge.textContent = "!";
          badge.setAttribute("aria-hidden", "true");
          modeler.get("overlays").add(element, invalidElementMarker, {
            position: { top: -10, right: 10 },
            html: badge,
          });
        }
      }
      const button = document.createElement("button");
      button.type = "button";
      button.className = "btn btn-link p-0 text-start text-reset";
      button.textContent = message;
      button.addEventListener("click", () => {
        modeler.get("selection").select(element);
        canvas.scrollToElement(element);
      });
      item.append(button);
    } else {
      item.textContent = message;
    }
    list.append(item);
  }
  feedback.append(list);
}

function setBusy(value) {
  busy = value;
  workspace.inert = value;
  for (const button of toolbar) button.disabled = value;
}

function fitCanvas() {
  modeler.get("canvas").zoom("fit-viewport");
}

async function runAction(action) {
  if (busy) return;
  const keyboard = modeler.get("keyboard", false);
  const wasBound = Boolean(keyboard?.getBinding());
  if (wasBound) keyboard.unbind();
  setBusy(true);
  showErrors();
  try {
    await action();
  } catch (error) {
    setStatus("");
    showErrors(error.diagnostics ?? [{ message: error.status === 409 ? label(
      "This version was modified elsewhere. Download your changes before reloading.",
      "عُدّل هذا الإصدار في مكان آخر. نزّل تغييراتك قبل إعادة التحميل.",
    ) : error.message }]);
  } finally {
    setBusy(false);
    if (wasBound) keyboard.bind();
  }
}

async function save() {
  const { xml } = await modeler.saveXML({ format: true });
  const version = await saveDraft(urls.versionUrl, xml, token);
  token = version.version;
  dirty = false;
  setStatus(label("Draft saved.", "تم حفظ المسودة."));
}

async function validate() {
  if (dirty) await save();
  const result = await validateWorkflow(urls.validateUrl);
  showErrors(result.errors);
  setStatus(result.isValid
    ? label("Workflow validation passed.", "اجتاز سير العمل التحقق.")
    : label("Workflow validation failed.", "لم يجتز سير العمل التحقق."));
  return result.isValid;
}

async function publish() {
  if (!window.confirm(label(
    "Publish this version? Published designs are read-only.",
    "هل تريد نشر هذا الإصدار؟ المخططات المنشورة للقراءة فقط.",
  ))) return;
  if (!await validate()) return;
  await publishWorkflow(urls.publishUrl, token);
  window.location.reload();
}

async function download() {
  const { xml } = await modeler.saveXML({ format: true });
  const url = URL.createObjectURL(new Blob([xml], { type: "application/xml" }));
  const link = document.createElement("a");
  link.href = url;
  const root = modeler.get("canvas").getRootElement();
  const process = findOwningProcess(root.businessObject);
  link.download = `${process?.id || "workflow"}.bpmn`;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

function markDirty() {
  dirty = true;
  showErrors();
  setStatus(label("Unsaved changes", "تغييرات غير محفوظة"));
}

function bindEditActions() {
  document.getElementById("saveWorkflow").addEventListener("click", () => runAction(save));
  document.getElementById("validateWorkflow").addEventListener("click", () => runAction(validate));
  document.getElementById("publishWorkflow").addEventListener("click", () => runAction(publish));
  document.getElementById("openWorkflow").addEventListener("click", () => fileInput.click());
  fileInput.addEventListener("change", () => {
    const file = fileInput.files[0];
    fileInput.value = "";
    if (!file || (dirty && !window.confirm(label(
      "Replace this diagram and discard your unsaved changes?",
      "هل تريد استبدال المخطط وتجاهل التغييرات غير المحفوظة؟",
    )))) return;

    runAction(async () => {
      const { xml } = await modeler.saveXML();
      const wasDirty = dirty;
      try {
        await modeler.importXML(await file.text());
        fitCanvas();
        markDirty();
      } catch {
        await modeler.importXML(xml);
        fitCanvas();
        dirty = wasDirty;
        throw new Error(label("Could not open this BPMN file.", "تعذر فتح ملف BPMN هذا."));
      }
    });
  });
}

window.addEventListener("beforeunload", (event) => {
  if (!dirty) return;
  event.preventDefault();
  event.returnValue = "";
});

document.addEventListener("profile-switching", (event) => {
  if (dirty && !window.confirm(label(
    "Switch user and discard unsaved workflow changes?",
    "هل تريد تبديل المستخدم وتجاهل تغييرات سير العمل غير المحفوظة؟",
  ))) event.preventDefault();
});

document.addEventListener("profile-switched", () => { dirty = false; });

async function initialize() {
  const version = await getVersion(urls.versionUrl);
  token = version.version;
  const readOnly = urls.readOnly === "true" || version.status !== 0;
  const options = { container: "#bpmnCanvas", moddleExtensions: workflowModdleExtensions };
  if (readOnly) {
    document.getElementById("bpmnproperties")?.closest(".workflow-properties").remove();
    workspace.classList.add("workflow-read-only");
    for (const action of designer.querySelectorAll("[data-workflow-edit]")) action.hidden = true;
    modeler = new BpmnViewer(options);
    if (urls.readOnly !== "true") {
      setStatus(label("This version is now read-only.", "هذا الإصدار للقراءة فقط الآن."));
    }
  } else {
    const directory = {
      departments: await getOrganizationalUnits(urls.unitsUrl),
      labels: JSON.parse(urls.assignmentLabels),
      getRoles: (departmentId, signal) => getDepartmentRoles(urls.rolesUrl, departmentId, signal),
      search: (filters) => searchAssignees(urls.usersUrl, filters),
      get: (id, filters, signal) => getAssignee(urls.assigneeUrl, id, filters, signal),
    };
    modeler = new BpmnModeler({
      ...options,
      propertiesPanel: { parent: "#bpmnproperties" },
      additionalModules: [
        BpmnPropertiesPanelModule,
        BpmnPropertiesProviderModule,
        {
          workflowDirectory: ["value", directory],
          debounceInput: ["value", (callback) => callback],
        },
        workflowPropertiesProvider,
        workflowModelingTools,
      ],
    });
  }

  await modeler.importXML(version.bpmnXml);
  fitCanvas();
  if (!readOnly) {
    modeler.on("commandStack.changed", markDirty);
    bindEditActions();
  }
  document.getElementById("downloadWorkflow").addEventListener("click", () => runAction(download));
  setBusy(false);
}

initialize().catch((error) => showErrors([{ message: error.message }]));
