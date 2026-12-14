import { createVersion, setActive } from "./workflow-api.js";

const feedback = document.querySelector("[data-workflow-error]");
const buttons = document.querySelectorAll("[data-workflow-create-version], [data-workflow-set-active]");

for (const button of buttons) {
  button.disabled = false;
  button.addEventListener("click", async () => {
    for (const control of buttons) control.disabled = true;
    feedback.hidden = true;
    try {
      if (button.dataset.workflowCreateVersion) {
        const version = await createVersion(button.dataset.workflowCreateVersion);
        window.location.assign(version.designerUrl);
      } else {
        await setActive(button.dataset.workflowSetActive, button.dataset.isActive === "true");
        window.location.reload();
      }
    } catch (error) {
      feedback.textContent = error.message;
      feedback.hidden = false;
      for (const control of buttons) control.disabled = false;
    }
  });
}
