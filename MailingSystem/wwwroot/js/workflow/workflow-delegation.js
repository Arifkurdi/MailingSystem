import { searchDelegationCandidates } from "./workflow-api.js";

export function bindDelegationDialogs(task, submit, commandState) {
  const delegate = document.getElementById("delegation-form");
  if (delegate) bindDelegate(delegate, task, submit, commandState);

  const revoke = document.getElementById("revoke-delegation-form");
  if (revoke) bindDialog(revoke, task, submit, commandState, () => ({}));
}

function bindDelegate(form, task, submit, commandState) {
  const select = form.querySelector("#delegate-user");
  const reason = form.querySelector("#delegation-reason");
  const status = form.querySelector("#delegation-search-status");
  const retry = form.querySelector("#delegation-search-retry");
  const modal = form.closest(".modal");
  let picker;
  let request;
  let timer;
  let term = "";

  function setSearchStatus(message, canRetry = false) {
    status.textContent = message;
    status.hidden = !message;
    retry.hidden = !canRetry;
  }

  function cancelSearch() {
    clearTimeout(timer);
    request?.abort();
  }

  function search(query, delay = 300) {
    cancelSearch();
    term = query.trim();
    picker.clearOptions();
    picker.refreshOptions(false);
    const controller = new AbortController();
    request = controller;
    setSearchStatus(form.dataset.loading);

    timer = setTimeout(async () => {
      try {
        const options = await searchDelegationCandidates(form.dataset.candidatesUrl, term, controller.signal);
        if (controller.signal.aborted) return;
        picker.addOptions(options);
        picker.refreshOptions(picker.isFocused && options.length > 0);
        setSearchStatus(options.length ? "" : form.dataset.empty);
      } catch {
        if (!controller.signal.aborted) setSearchStatus(form.dataset.searchFailed, true);
      }
    }, delay);
  }

  function selectedValues() {
    const delegateUserId = picker?.getValue();
    return delegateUserId ? { delegateUserId, reason: reason.value.trim() } : null;
  }

  const update = bindDialog(form, task, submit, commandState, selectedValues, locked => {
    reason.disabled = locked;
    retry.disabled = locked;
    if (locked) picker?.disable();
    else picker?.enable();
  });

  modal.addEventListener("shown.bs.modal", () => {
    if (typeof window.TomSelect !== "function") {
      setSearchStatus(form.dataset.searchFailed);
      return;
    }
    picker ??= new window.TomSelect(select, {
      valueField: "id",
      labelField: "fullName",
      searchField: ["fullName", "email"],
      placeholder: select.dataset.placeholder,
      maxItems: 1,
      create: false,
      closeAfterSelect: true,
      openOnFocus: false,
      onType: search,
      onChange: update,
      onInitialize() {
        this.control_input.setAttribute("aria-labelledby", "delegate-user-label");
        this.control_input.setAttribute("aria-describedby", status.id);
        this.control_input.setAttribute("aria-required", "true");
        this.control_input.dir = "auto";
      },
      render: {
        option(user, escape) {
          return `<div><bdi class="fw-semibold">${escape(user.fullName)}</bdi>
            <span class="delegation-option-email"><bdi dir="ltr">${escape(user.email)}</bdi></span></div>`;
        },
        no_results: null,
      },
    });
    picker.focus();
    search("", 0);
    update();
  });
  retry.addEventListener("click", () => search(term, 0));
  modal.addEventListener("hide.bs.modal", event => {
    if (!event.defaultPrevented) cancelSearch();
  });
  modal.addEventListener("hidden.bs.modal", () => {
    picker?.clear(true);
    picker?.clearOptions();
    picker?.setTextboxValue("");
    form.reset();
    setSearchStatus("");
    update();
  });
}

function bindDialog(form, task, submit, commandState, values, updateFields) {
  const modal = form.closest(".modal");
  const confirm = form.querySelector('button[type="submit"]');
  const dismissButtons = form.querySelectorAll('[data-bs-dismiss="modal"]');
  const status = form.querySelector("[data-delegation-error]");
  const reload = form.querySelector("[data-task-reload]");
  const refresh = () => window.location.reload();

  function update() {
    const { busy, reloadRequired } = commandState();
    confirm.disabled = busy || reloadRequired || !values();
    dismissButtons.forEach(button => { button.disabled = busy; });
    updateFields?.(busy || reloadRequired);
  }

  function showError(message, requiresReload = false) {
    status.textContent = message;
    status.hidden = !message;
    reload.hidden = !requiresReload;
  }

  task.addEventListener("task-command-state", update);
  reload.addEventListener("click", refresh);
  modal.addEventListener("hide.bs.modal", event => {
    if (commandState().busy) event.preventDefault();
  });
  modal.addEventListener("hidden.bs.modal", () => showError(""));
  form.addEventListener("submit", event => {
    event.preventDefault();
    const payload = values();
    if (!payload) return;
    showError("");
    void submit(form.dataset.url, payload, refresh, showError, () => form.dataset.invalid);
  });

  return update;
}
