let workflowTemplatesRequest;

function loadWorkflowTemplates(url) {
  workflowTemplatesRequest ??= fetch(url).then((response) => {
    if (!response.ok) throw new Error("Could not load workflows.");
    return response.json();
  });
  return workflowTemplatesRequest;
}

document.addEventListener("DOMContentLoaded", () => {
  const compose = document.getElementById("composeWindow");
  document.querySelectorAll(".compose-form").forEach(initializeComposeForm);
  const closeButton = document.getElementById("closeCompose");
  const minimizeButton = document.getElementById("minimizeCompose");
  const maximizeButton = document.getElementById("maximizeCompose");
  const title = document.getElementById("composeTitle");

  if (!compose) return;

  const form = compose.querySelector(".compose-form");

  function setMinimized(minimized) {
    compose.classList.toggle("minimized", minimized);
    maximizeButton?.classList.toggle("d-none", !minimized);
    minimizeButton?.classList.toggle("d-none", minimized);
  }

  closeButton?.addEventListener("click", () => {
    if (form.getAttribute("aria-busy") !== "true") compose.hidden = true;
  });

  document.addEventListener("click", (event) => {
    const trigger = event.target.closest("#openCompose, [data-compose-open]");
    if (trigger) {
      event.preventDefault();
      if (form.getAttribute("aria-busy") === "true") return;
      const replyToId = trigger.dataset.replyToId || "";
      const replyToInput = compose.querySelector('[name="ReplyToId"]');

      if (replyToInput) replyToInput.value = replyToId;
      if (title) {
        title.textContent = replyToId ? title.dataset.replyLabel : title.dataset.newMessageLabel;
      }
      setMinimized(false);
      compose.hidden = false;
      compose.querySelector('[name="Title"]')?.focus();
      return;
    }

    if (!compose.hidden && !compose.contains(event.target) && form.getAttribute("aria-busy") !== "true") {
      compose.hidden = true;
    }
  });

  minimizeButton?.addEventListener("click", () => {
    setMinimized(true);
  });

  maximizeButton?.addEventListener("click", () => {
    setMinimized(false);
  });
});

function initializeComposeForm(form) {
  const { Title, Subject, Body, To, Cc, ReplyToId, __RequestVerificationToken } = form.elements;
  const workflowSelect = form.elements.namedItem("WorkflowVersionId");
  const composeWindow = form.closest(".compose-window");
  const envelope = form.querySelector(".compose-envelope");
  const editor = form.querySelector(".mail-editor");
  const sendButton = form.querySelector(".send-button");
  const sendLabel = sendButton.querySelector(".compose-send-label");
  const workflowNote = form.querySelector(".compose-workflow-availability");
  const recipientFields = form.querySelectorAll("[data-compose-recipients]");
  const saveButton = form.querySelector(".compose-draft-button");
  const deleteButton = form.querySelector(".compose-delete-draft-button");
  const error = form.querySelector(".compose-error");
  const labels = form.dataset;
  let draftId = labels.draftId || "";
  let busy = false;
  let attachmentBusy = false;
  let attachmentFailed = false;
  let draftCreation;
  const attachmentArea = form.querySelector(".compose-attachments");
  const attachments = attachmentArea && initializeAttachments(attachmentArea, {
    ensureDraft: ensureDraftExists,
    uploadUrl: (id) => `${labels.attachmentMailsUrl}/${id}/attachments`,
    token: () => __RequestVerificationToken.value,
    onChange: (active, failed) => {
      attachmentBusy = active;
      attachmentFailed = failed;
      updateControls();
    },
  });
  let selectedWorkflow = workflowSelect?.value || "";
  let availableWorkflowIds = null;
  let workflowLoadFailed = false;

  function clearRecipients() {
    for (const select of [To, Cc]) {
      if (select.tomselect) select.tomselect.clear();
      else select.selectedIndex = -1;
    }
  }

  function updateComposeMode() {
    const hasWorkflow = Boolean(selectedWorkflow);
    for (const field of recipientFields) field.hidden = hasWorkflow;
    for (const select of [To, Cc]) {
      select.disabled = hasWorkflow;
      if (hasWorkflow) select.tomselect?.disable();
      else select.tomselect?.enable();
    }
    sendLabel.textContent = hasWorkflow ? sendLabel.dataset.workflowLabel : sendLabel.dataset.ordinaryLabel;

    const note = workflowLoadFailed
      ? workflowSelect.dataset.loadError
      : hasWorkflow && availableWorkflowIds && !availableWorkflowIds.has(selectedWorkflow)
        ? workflowSelect.dataset.unavailable
        : "";
    workflowNote.textContent = note;
    workflowNote.hidden = !note;
  }

  if (workflowSelect) {
    updateComposeMode();
    workflowSelect.addEventListener("change", () => {
      const selection = workflowSelect.value;
      if (selection && !selectedWorkflow && (To.selectedOptions.length || Cc.selectedOptions.length)) {
        if (!window.confirm(workflowSelect.dataset.confirmClear)) {
          workflowSelect.value = selectedWorkflow;
          return;
        }
        clearRecipients();
      }
      selectedWorkflow = selection;
      updateComposeMode();
      showError("");
    });

    loadWorkflowTemplates(workflowSelect.dataset.templatesUrl)
      .then((templates) => {
        availableWorkflowIds = new Set(templates.map((template) => template.versionId));
        const fallback = workflowSelect.options[1];
        if (fallback && availableWorkflowIds.has(fallback.value)) fallback.remove();
        for (const template of templates) {
          const versionLabel = workflowSelect.dataset.versionLabel.replace("{0}", template.versionNumber);
          workflowSelect.add(new Option(`${template.name} (${versionLabel})`, template.versionId));
        }
        workflowSelect.value = selectedWorkflow;
      })
      .catch(() => { workflowLoadFailed = true; })
      .finally(() => {
        workflowSelect.disabled = false;
        updateComposeMode();
      });
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    submit("send");
  });
  saveButton.addEventListener("click", () => submit("save"));
  deleteButton.addEventListener("click", () => submit("delete"));

  function showError(message) {
    error.hidden = !message;
    error.textContent = message;
  }

  function setBusy(value) {
    busy = value;
    envelope.inert = editor.inert = value;
    attachments?.setBusy(value);
    updateControls();
  }

  function updateControls() {
    const pending = busy || attachmentBusy;
    form.setAttribute("aria-busy", String(pending));
    sendButton.disabled = pending || attachmentFailed;
    saveButton.disabled = deleteButton.disabled = pending;
  }

  function currentMessage() {
    const fields = new FormData(form);
    return {
      title: Title.value,
      subject: Subject.value.trim(),
      body: Body.value,
      workflowVersionId: selectedWorkflow || null,
      to: selectedWorkflow ? [] : fields.getAll("To"),
      cc: selectedWorkflow ? [] : fields.getAll("Cc"),
    };
  }

  function rememberDraft(id) {
    if (!id) throw new Error(labels.errorMessage);
    draftId = id;
    deleteButton.hidden = false;
    const resumeUrl = new URL(labels.composeDraftUrl, document.baseURI);
    resumeUrl.searchParams.set("id", draftId);
    if (!composeWindow) history.replaceState(history.state, "", resumeUrl);
    return id;
  }

  function ensureDraftExists() {
    if (draftId) return Promise.resolve(draftId);
    draftCreation ??= fetch(labels.draftsUrl, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        RequestVerificationToken: __RequestVerificationToken.value,
      },
      body: JSON.stringify(currentMessage()),
    }).then(async (response) => {
      if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || labels.errorMessage);
      }
      return rememberDraft((await response.json()).id);
    }).finally(() => { draftCreation = undefined; });
    return draftCreation;
  }

  async function submit(action) {
    if (busy || attachmentBusy || (action === "send" && attachmentFailed)) return;
    showError("");
    const message = currentMessage();

    if (action === "send") {
      if (selectedWorkflow && !availableWorkflowIds?.has(selectedWorkflow)) {
        showError(workflowLoadFailed ? workflowSelect.dataset.loadError : workflowSelect.dataset.unavailable);
        workflowSelect.focus();
        return;
      }
      if (!selectedWorkflow && !message.to.length) {
        showError(labels.recipientRequired);
        (To.tomselect?.control_input ?? To).focus();
        return;
      }
      if (!message.subject) {
        showError(labels.subjectRequired);
        Subject.focus();
        return;
      }
      if (!message.body.trim()) {
        showError(labels.bodyRequired);
        editor.querySelector('[contenteditable="true"]')?.focus();
        return;
      }
    }

    const draftUrl = draftId ? `${labels.draftsUrl}/${draftId}` : labels.draftsUrl;
    let url = draftUrl;
    const request = { headers: { RequestVerificationToken: __RequestVerificationToken.value } };

    if (action === "delete") {
      request.method = "DELETE";
    } else {
      if (action === "send") url = draftId ? `${draftUrl}/send` : form.action;
      request.method = action === "save" && draftId ? "PUT" : "POST";
      request.headers["Content-Type"] = "application/json";
      request.body = JSON.stringify(message);
    }

    setBusy(true);
    try {
      const response = await fetch(url, request);
      if (!response.ok) {
        const problem = await response.json().catch(() => ({}));
        const draftUnavailable = draftId && (response.status === 404 || response.status === 409);
        showError(draftUnavailable ? labels.draftUnavailableMessage : problem?.detail || labels.errorMessage);
        return;
      }

      if (action === "save") {
        if (!draftId) rememberDraft((await response.json()).id);

        const resumeUrl = new URL(labels.composeDraftUrl, document.baseURI);
        resumeUrl.searchParams.set("id", draftId);
        notify(labels.savedMessage, composeWindow ? resumeUrl.href : undefined);
      } else {
        draftId = "";
        attachments?.reset();
        deleteButton.hidden = true;
        Title.value = Subject.value = ReplyToId.value = "";
        form.querySelector(".compose-reply-note")?.remove();
        clearRecipients();
        if (workflowSelect) {
          selectedWorkflow = workflowSelect.value = "";
          if (workflowSelect.options[1]?.disabled) workflowSelect.options[1].remove();
          updateComposeMode();
        }
        editor.dispatchEvent(new Event("compose:reset-editor"));

        if (composeWindow) composeWindow.hidden = true;
        else history.replaceState(history.state, "", labels.composeUrl);
        notify(action === "send" ? labels.sentMessage : labels.deletedMessage);
      }
    } catch {
      showError(labels.errorMessage);
    } finally {
      setBusy(false);
    }
  }

  function notify(title, detailsUrl) {
    document.dispatchEvent(new CustomEvent("fireNotification", {
      detail: { title, type: "success", detailsUrl },
    }));
  }
}
