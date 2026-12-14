const profile = document.querySelector("[data-profile-switch]");
const profileNotice = "mailing-system.profile-switch";

if (profile) {
  const trigger = profile.querySelector("#profile-trigger");
  const list = profile.querySelector("#profile-choices");
  const choices = Array.from(list.querySelectorAll("[role=option]"));
  const feedback = profile.querySelector("[role=status]");
  let busy = false;
  let noticeTimer;

  function announce(message, failed = false) {
    clearTimeout(noticeTimer);
    feedback.toggleAttribute("data-failed", failed);
    feedback.textContent = message;
    if (message === profile.dataset.success) {
      noticeTimer = setTimeout(() => { feedback.textContent = ""; }, 5000);
    }
  }

  function setOpen(open, returnFocus = false) {
    list.hidden = !open;
    trigger.setAttribute("aria-expanded", String(open));
    if (open) {
      announce("");
      (choices.find(choice => choice.getAttribute("aria-selected") === "true") ?? choices[0])?.focus();
    } else if (returnFocus) {
      trigger.focus();
    }
  }

  async function commit(choice) {
    if (!choice || busy) return;
    setOpen(false, true);
    const userId = choice.dataset.userId;
    if (userId === profile.dataset.activeUser) return;
    if (!document.dispatchEvent(new Event("profile-switching", { cancelable: true }))) return;

    busy = true;
    const workspace = document.querySelector(".app-workspace");
    trigger.setAttribute("aria-disabled", "true");
    trigger.setAttribute("aria-busy", "true");
    workspace.inert = true;
    announce(profile.dataset.progress);
    try {
      const form = new FormData(profile);
      form.set("userId", userId);
      const response = await fetch(profile.action, {
        method: "POST",
        headers: { Accept: "application/json" },
        body: form,
        redirect: "error",
      });
      if (!response.ok) throw new Error("Profile switch failed.");
      const result = await response.json();
      const destination = new URL(result.redirectUrl, location.href);
      if (destination.origin !== location.origin || result.userId !== userId)
        throw new Error("Unexpected profile switch response.");

      try { sessionStorage.setItem(profileNotice, userId); } catch { /* Storage is optional. */ }
      // Keep the old identity visible until a fresh document is loaded with the new cookie.
      document.dispatchEvent(new Event("profile-switched"));
      location.replace(destination.href);
    } catch {
      busy = false;
      trigger.removeAttribute("aria-disabled");
      trigger.removeAttribute("aria-busy");
      workspace.inert = false;
      announce(profile.dataset.error, true);
      trigger.focus();
    }
  }

  profile.addEventListener("submit", event => event.preventDefault());
  trigger.addEventListener("click", () => {
    if (!busy) setOpen(list.hidden);
  });
  trigger.addEventListener("keydown", event => {
    if (busy || !["ArrowDown", "ArrowUp"].includes(event.key)) return;
    event.preventDefault();
    setOpen(true);
  });

  list.addEventListener("click", event => commit(event.target.closest("[role=option]")));
  list.addEventListener("keydown", event => {
    const index = choices.indexOf(document.activeElement);
    switch (event.key) {
      case "Escape":
        event.preventDefault();
        setOpen(false, true);
        break;
      case "Enter":
      case " ":
        event.preventDefault();
        commit(choices[index]);
        break;
      case "ArrowDown":
      case "ArrowUp":
      case "Home":
      case "End": {
        event.preventDefault();
        const next = { Home: 0, End: choices.length - 1, ArrowDown: index + 1, ArrowUp: index - 1 }[event.key];
        choices[Math.max(0, Math.min(next, choices.length - 1))]?.focus();
        break;
      }
    }
  });
  profile.addEventListener("focusout", event => {
    if (!profile.contains(event.relatedTarget)) setOpen(false);
  });
  document.addEventListener("pointerdown", event => {
    if (!profile.contains(event.target)) setOpen(false);
  });
  window.addEventListener("pageshow", event => {
    if (event.persisted) location.reload();
  });

  try {
    if (sessionStorage.getItem(profileNotice) === profile.dataset.activeUser) {
      sessionStorage.removeItem(profileNotice);
      requestAnimationFrame(() => announce(profile.dataset.success));
    }
  } catch { /* Storage is optional. */ }
}
