import BpmnModeler from "bpmn-js/lib/Modeler";
import "bpmn-js/dist/assets/diagram-js.css";
import "bpmn-js/dist/assets/bpmn-js.css";
import "bpmn-js/dist/assets/bpmn-font/css/bpmn.css";
import "@bpmn-io/properties-panel/dist/assets/properties-panel.css";
import {
  BpmnPropertiesPanelModule,
  BpmnPropertiesProviderModule,
} from "bpmn-js-properties-panel";
import workflowPropertiesProvider from "./workflow/properties/WorkflowPropertiesProvider";
import { workflowModdleExtensions } from "./workflow/moddle/workflowModdleTypes";
import {
  label,
  findOwningProcess,
} from "./workflow/properties/utils/propertyHelpers";
import { validateWorkflow } from "./workflow/validation/workflowValidator";

const designer = document.getElementById("workflowDesigner");
const feedback = document.getElementById("workflowFeedback");
const fileInput = document.getElementById("workflowFile");
const downloadButton = document.getElementById("saveWorkflow");
const openButton = document.getElementById("openWorkflow");
const newButton = document.getElementById("newWorkflow");
const workspace = designer.querySelector(".workflow-workspace");
const catalogs = JSON.parse(designer.dataset.catalogs);

const modeler = new BpmnModeler({
  container: "#bpmnCanvas",
  debounceInput: 250,
  propertiesPanel: {
    parent: "#bpmnproperties",
  },
  moddleExtensions: workflowModdleExtensions,
  additionalModules: [
    BpmnPropertiesPanelModule,
    BpmnPropertiesProviderModule,
    { workflowCatalogs: ["value", catalogs] },
    workflowPropertiesProvider,
  ],
});

let dirty = false;

function setBusy(busy) {
  for (const button of [downloadButton, openButton, newButton])
    button.disabled = busy;
  workspace.inert = busy;
}

function showFeedback(message, issues = [], kind = "danger") {
  feedback.hidden = !message;
  feedback.className = `alert alert-${kind}`;
  feedback.textContent = message;
  if (issues.length) {
    const list = document.createElement("ul");
    list.className = "mt-2 mb-0";
    for (const { element, message } of issues) {
      const item = document.createElement("li");
      item.textContent = `${element} · ${message}`;
      list.append(item);
    }
    feedback.append(list);
  }
}

function fitCanvas() {
  modeler.get("canvas").zoom("fit-viewport");
}

async function initializeDesigner() {
  setBusy(true);
  showFeedback("");
  try {
    await modeler.createDiagram();
    fitCanvas();
    dirty = false;
  } catch (error) {
    console.error("Failed to initialize BPMN designer:", error);
    showFeedback(label("Could not create the diagram.", "تعذر إنشاء المخطط."));
  } finally {
    setBusy(false);
  }
}

modeler.on("commandStack.changed", () => {
  dirty = true;
  showFeedback("");
});

document
  .getElementById("newWorkflowModal")
  .addEventListener("shown.bs.modal", () => {
    document.getElementById("cancelNewWorkflow").focus();
  });

document
  .getElementById("confirmNewWorkflow")
  .addEventListener("click", initializeDesigner);

openButton.addEventListener("click", () => fileInput.click());

fileInput.addEventListener("change", async () => {
  const file = fileInput.files[0];
  fileInput.value = "";
  if (!file) return;
  if (
    dirty &&
    !window.confirm(
      label(
        "Replace this diagram and discard the changes since your last download?",
        "هل تريد استبدال المخطط وتجاهل التغييرات منذ آخر تنزيل؟",
      ),
    )
  )
    return;

  setBusy(true);
  showFeedback("");
  const previous = modeler.getDefinitions();
  const wasDirty = dirty;
  let snapshot;
  try {
    if (previous) snapshot = (await modeler.saveXML()).xml;
    const { warnings } = await modeler.importXML(await file.text());
    fitCanvas();
    dirty = false;
    if (warnings.length) {
      showFeedback(
        label(
          "Opened the diagram with BPMN warnings.",
          "فُتح المخطط مع تحذيرات BPMN.",
        ),
        [],
        "warning",
      );
    }
  } catch (error) {
    console.error("Failed to open workflow:", error);
    if (snapshot && modeler.getDefinitions() !== previous) {
      try {
        await modeler.importXML(snapshot);
        fitCanvas();
      } catch (restoreError) {
        console.error("Failed to restore the previous workflow:", restoreError);
      }
    }
    dirty = wasDirty;
    showFeedback(
      label("Could not open this BPMN file.", "تعذر فتح ملف BPMN هذا."),
    );
  } finally {
    setBusy(false);
  }
});

downloadButton.addEventListener("click", async () => {
  const definitions = modeler.getDefinitions();
  if (!definitions) return;
  const issues = validateWorkflow(definitions);
  const invalidInput = [
    ...designer.querySelectorAll(
      "#bpmnproperties input:invalid, #bpmnproperties .bio-properties-panel-entry.has-error .bio-properties-panel-input",
    ),
  ].find((input) => input.getClientRects().length > 0);
  if (issues.length || invalidInput) {
    showFeedback(
      label(
        "Fix the workflow properties before downloading.",
        "صحّح خصائص سير العمل قبل التنزيل.",
      ),
      issues,
    );
    invalidInput?.focus();
    return;
  }
  showFeedback("");
  try {
    const { xml } = await modeler.saveXML({
      format: true,
    });

    const blob = new Blob([xml], {
      type: "application/xml",
    });

    const url = URL.createObjectURL(blob);

    const link = document.createElement("a");
    link.href = url;
    const root = modeler.get("canvas").getRootElement();
    const process = findOwningProcess(root.businessObject);
    link.download = `${process?.id || "workflow"}.bpmn`;
    link.click();

    setTimeout(() => URL.revokeObjectURL(url), 0);
    dirty = false;
  } catch (error) {
    console.error("Failed to export workflow:", error);
    showFeedback(
      label("Could not download the diagram.", "تعذر تنزيل المخطط."),
    );
  }
});

initializeDesigner();
