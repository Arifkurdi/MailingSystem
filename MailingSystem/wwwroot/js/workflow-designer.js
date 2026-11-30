import BpmnModeler from "bpmn-js/lib/Modeler";
import "bpmn-js/dist/assets/diagram-js.css";
import "bpmn-js/dist/assets/bpmn-js.css";
import "bpmn-js/dist/assets/bpmn-font/css/bpmn.css";

const modeler = new BpmnModeler({
  container: "#bpmnCanvas",
});

async function initializeDesigner() {
  try {
    await modeler.createDiagram();

    const canvas = modeler.get("canvas");
    canvas.zoom("fit-viewport");
  } catch (error) {
    console.error("Failed to initialize BPMN designer:", error);
  }
}

document
  .getElementById("newWorkflow")
  .addEventListener("click", initializeDesigner);

// Download for now, leter send the XML to get validated on BE
document.getElementById("saveWorkflow").addEventListener("click", async () => {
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
    link.download = "workflow.bpmn";
    link.click();

    URL.revokeObjectURL(url);
  } catch (error) {
    console.error("Failed to export workflow:", error);
  }
});

initializeDesigner();
