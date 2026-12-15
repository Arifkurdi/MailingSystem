import BpmnViewer from "bpmn-js/lib/NavigatedViewer";
import "bpmn-js/dist/assets/diagram-js.css";
import "bpmn-js/dist/assets/bpmn-js.css";
import "bpmn-js/dist/assets/bpmn-font/css/bpmn.css";
import { workflowModdleExtensions } from "./moddle/workflowModdleTypes";

const technical = document.getElementById("workflow-technical-events");
if (technical) {
  const events = document.querySelectorAll('[data-technical="true"]');
  const update = () => {
    for (const event of events) event.hidden = !technical.checked;
  };
  technical.addEventListener("change", update);
  update();
}

const container = document.getElementById("workflow-tracking-canvas");
const payload = document.getElementById("workflow-tracking-data");

async function initializeTracking() {
  const data = JSON.parse(payload.textContent);
  const viewer = new BpmnViewer({ container, moddleExtensions: workflowModdleExtensions });
  try {
    await viewer.importXML(data.bpmnXml);
    const canvas = viewer.get("canvas");
    const registry = viewer.get("elementRegistry");

    function addMarker(id, marker) {
      if (id && marker && registry.get(id)) canvas.addMarker(id, marker);
    }

    for (const id of data.visitedNodeIds) addMarker(id, "workflow-visited");
    for (const id of data.completedTaskNodeIds) addMarker(id, "workflow-completed");
    for (const id of data.traversedFlowIds) addMarker(id, "workflow-traversed");
    addMarker(data.currentNodeId, data.currentMarker);
    canvas.zoom("fit-viewport");
  } catch (error) {
    viewer.destroy();
    throw error;
  }
}

if (container && payload) {
  initializeTracking().catch(() => {
    container.hidden = true;
    document.getElementById("workflow-tracking-legend").hidden = true;
    document.getElementById("workflow-tracking-unavailable").hidden = false;
  });
}
