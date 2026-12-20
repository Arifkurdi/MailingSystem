import { postTaskCommand } from "./workflow-api.js";
import { bindDelegationDialogs } from "./workflow-delegation.js";

const task = document.getElementById("workflow-task");

if (task) {
  const actions = task.querySelectorAll("[data-task-command]");
  const status = task.querySelector("#task-action-status");
  const comment = task.querySelector("#task-comment");
  const token = task.querySelector('input[name="__RequestVerificationToken"]').value;
  const reload = task.querySelector("[data-task-reload]");
  let state = { busy: false, reloadRequired: false };

  function update(busy, reloadRequired) {
    state = { busy, reloadRequired };
    for (const button of actions) button.disabled = busy || reloadRequired;
    if (comment) comment.disabled = busy || reloadRequired;
    task.dispatchEvent(new Event("task-command-state"));
  }

  function showStatus(message, reloadRequired = false) {
    status.textContent = message;
    status.hidden = !message;
    reload.hidden = !reloadRequired;
  }

  async function submit(url, values, onSuccess, onError, fallback) {
    if (state.busy || state.reloadRequired) return;
    showStatus("");
    update(true, false);

    try {
      await postTaskCommand(url, { ...values, version: task.dataset.version }, token);
      onSuccess();
    } catch (error) {
      // A lost response or a server failure may follow a successful commit.
      const reloadRequired = error.status !== 400;
      const message = reloadRequired ? task.dataset.refresh : fallback(error);
      onError(message, reloadRequired);
      if (reloadRequired) showStatus(message, true);
      update(false, reloadRequired);
    }
  }

  reload.addEventListener("click", () => window.location.reload());
  for (const button of task.querySelectorAll("[data-outcome]")) {
    button.addEventListener("click", () => {
      if (state.busy || state.reloadRequired || !window.confirm(task.dataset.confirm)) return;
      void submit(task.dataset.completeUrl, { outcome: Number(button.dataset.outcome), comment: comment.value },
        () => window.location.assign(task.dataset.pendingUrl), showStatus,
        error => error.message || task.dataset.failure);
    });
  }

  bindDelegationDialogs(task, submit, () => state);
}
