function uploadAttachment(url, file, token, onProgress, messages) {
  return new Promise((resolve, reject) => {
    const request = new XMLHttpRequest();
    request.open("POST", url);
    request.setRequestHeader("RequestVerificationToken", token);
    request.responseType = "json";
    request.upload.onprogress = (event) => {
      if (event.lengthComputable) onProgress(Math.round(event.loaded * 100 / event.total));
    };
    request.onload = () => {
      if (request.status === 201 && request.response?.id) {
        resolve(request.response);
        return;
      }
      reject(new Error(request.response?.detail ||
        (request.status === 413 ? messages.tooLarge : messages.uploadError)));
    };
    request.onerror = request.onabort = () => reject(new Error(messages.uploadError));
    const body = new FormData();
    body.append("file", file);
    request.send(body);
  });
}

function initializeAttachments(area, { ensureDraft, uploadUrl, token, onChange }) {
  const editor = area.closest("form").querySelector(".mail-editor");
  const input = editor.querySelector("[data-attachment-input]");
  const picker = editor.querySelector("[data-attachment-picker]");
  const template = area.querySelector("[data-attachment-template]");
  const list = area.querySelector("[data-attachment-list]");
  const count = area.querySelector("[data-attachment-count]");
  const labels = area.dataset;
  const failed = new Map();
  const sizeFormat = new Intl.NumberFormat(document.documentElement.lang, { maximumFractionDigits: 1 });
  const percentFormat = new Intl.NumberFormat(document.documentElement.lang, { style: "percent" });
  let active = false;
  let composeBusy = false;

  function update() {
    picker.disabled = input.disabled = active || composeBusy;
    area.hidden = list.childElementCount === 0;
    for (const button of list.querySelectorAll("button")) button.disabled = input.disabled;
    count.textContent = `(${list.querySelectorAll("[data-attachment-id]").length})`;
    onChange(active, failed.size > 0);
  }

  function setStatus(row, text, error = false) {
    const status = row.querySelector("[data-attachment-status]");
    status.textContent = text;
    status.classList.toggle("text-danger", error);
  }

  function showUploaded(row, item) {
    row.dataset.attachmentId = item.id;
    const url = `${labels.attachmentUrl}/${item.id}`;
    const download = row.querySelector("[data-attachment-download]");
    download.href = `${url}/download`;
    download.hidden = false;
    const size = row.querySelector("[data-attachment-size]");
    size.textContent = labels.size.replace("{0}", sizeFormat.format(item.sizeInBytes / 1024));
    size.hidden = false;
    setStatus(row, labels.uploaded);
  }

  async function runUpload(entries) {
    active = true;
    update();
    try {
      let url;
      try {
        url = uploadUrl(await ensureDraft());
      } catch (error) {
        for (const [row, file] of entries) markFailed(row, file, error);
        return;
      }
      for (const [row, file] of entries) {
        const retry = row.querySelector("[data-attachment-retry]");
        retry.hidden = true;
        setStatus(row, labels.uploading);
        try {
          const item = await uploadAttachment(url, file, token(), (percent) => {
            setStatus(row, labels.uploadingProgress.replace("{0}", percentFormat.format(percent / 100)));
          }, labels);
          failed.delete(row);
          showUploaded(row, item);
        } catch (error) {
          markFailed(row, file, error);
        }
      }
    } finally {
      active = false;
      update();
    }
  }

  function markFailed(row, file, error) {
    failed.set(row, file);
    row.querySelector("[data-attachment-retry]").hidden = false;
    setStatus(row, error.message || labels.uploadError, true);
  }

  function select(files) {
    if (active || composeBusy || !files.length) return;
    const entries = Array.from(files, (file) => {
      const row = template.content.firstElementChild.cloneNode(true);
      row.querySelector("[data-attachment-name]").textContent = file.name;
      list.append(row);
      setStatus(row, labels.waiting);
      return [row, file];
    });
    void runUpload(entries);
  }

  picker.addEventListener("click", () => input.click());
  input.addEventListener("change", () => {
    select(input.files);
    input.value = "";
  });
  for (const target of [editor, area]) {
    target.addEventListener("dragover", (event) => {
      if (!event.dataTransfer.types.includes("Files")) return;
      event.preventDefault();
      event.stopPropagation();
      event.dataTransfer.dropEffect = active || composeBusy ? "none" : "copy";
    }, true);
    target.addEventListener("drop", (event) => {
      if (!event.dataTransfer.types.includes("Files")) return;
      event.preventDefault();
      event.stopPropagation();
      select(event.dataTransfer.files);
    }, true);
  }
  list.addEventListener("click", async (event) => {
    const button = event.target.closest("button");
    if (!button || active || composeBusy) return;
    const row = button.closest(".attachment-row");
    if (button.hasAttribute("data-attachment-retry")) {
      await runUpload([[row, failed.get(row)]]);
      return;
    }
    if (!button.hasAttribute("data-attachment-remove")) return;
    if (!row.dataset.attachmentId) {
      failed.delete(row);
      row.remove();
      update();
      return;
    }
    active = true;
    update();
    try {
      const response = await fetch(`${labels.attachmentUrl}/${row.dataset.attachmentId}`, {
        method: "DELETE",
        headers: { RequestVerificationToken: token() },
      });
      if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || labels.uploadError);
      }
      row.remove();
    } catch (error) {
      setStatus(row, error.message || labels.uploadError, true);
    } finally {
      active = false;
      update();
    }
  });

  return {
    setBusy(value) {
      composeBusy = value;
      update();
    },
    reset() {
      failed.clear();
      list.replaceChildren();
      update();
    },
  };
}
