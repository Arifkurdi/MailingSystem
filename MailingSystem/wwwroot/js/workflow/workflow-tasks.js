const task = document.getElementById("workflow-task");

if (task) {
  const actions = task.querySelectorAll("[data-outcome]");
  const status = task.querySelector("#task-action-status");
  const comment = task.querySelector("#task-comment");
  const token = task.querySelector('input[name="__RequestVerificationToken"]').value;
  let submitting = false;

  function showStatus(message) {
    status.textContent = message;
    status.hidden = !message;
  }

  function setSubmitting(value) {
    submitting = value;
    for (const button of actions) button.disabled = value;
    comment.disabled = value;
  }

  async function completeTask(outcome) {
    if (submitting || !window.confirm(task.dataset.confirm)) return;
    setSubmitting(true);
    showStatus("");

    try {
      const response = await fetch(task.dataset.completeUrl, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          RequestVerificationToken: token,
        },
        body: JSON.stringify({ outcome, comment: comment.value, version: task.dataset.version }),
      });

      if (response.ok) {
        window.location.assign(task.dataset.pendingUrl);
      } else if (response.status === 400) {
        const problem = await response.json().catch(() => null);
        showStatus(problem?.detail || task.dataset.failure);
        setSubmitting(false);
      } else {
        showStatus(task.dataset.refresh);
      }
    } catch {
      showStatus(task.dataset.refresh);
    }
  }

  for (const button of actions) {
    button.addEventListener("click", () => completeTask(Number(button.dataset.outcome)));
  }
}
