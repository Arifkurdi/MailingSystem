import { HubConnectionBuilder } from "@microsoft/signalr";
import { mountToaster, toast } from "@yusufceng1z/ding";

const panel = document.querySelector("[data-notifications]");
if (panel) connectNotifications(panel);

function connectNotifications(panel) {
    const labels = panel.dataset;
    const trigger = panel.querySelector("[data-bs-toggle]");
    const countBadge = panel.querySelector("[data-notification-count]");
    const workflowCountBadge = document.querySelector("[data-workflow-pending-count]");
    const list = panel.querySelector("[data-notification-list]");
    const status = panel.querySelector("[data-notification-status]");
    const markAll = panel.querySelector("[data-mark-all]");
    const previous = panel.querySelector("[data-previous]");
    const next = panel.querySelector("[data-next]");
    const token = panel.querySelector("input[name=__RequestVerificationToken]").value;
    const emptyId = "00000000-0000-0000-0000-000000000000";
    const since = Date.parse(labels.since);
    const shown = new Set();
    const numberFormat = new Intl.NumberFormat(document.documentElement.lang);
    const dateFormat = new Intl.DateTimeFormat(document.documentElement.lang, { dateStyle: "medium", timeStyle: "short" });
    const notificationTypes = {
        1: { title: labels.mailReceived, type: "info", icon: "envelope" },
        2: { title: labels.taskAssigned, type: "info", icon: "clipboard-check" },
        3: { title: labels.taskApproved, type: "success", icon: "check-circle" },
        4: { title: labels.taskRejected, type: "warning", icon: "x-circle" },
        5: { title: labels.workflowCompleted, type: "success", icon: "check-circle" },
        6: { title: labels.workflowRejected, type: "warning", icon: "x-circle" },
        7: { title: labels.taskDelegated, detail: labels.taskDelegatedDetail, type: "info", icon: "clipboard-check" },
        8: { title: labels.delegationRevoked, detail: labels.delegationRevokedDetail, type: "info", icon: "clipboard" },
        9: { title: labels.delegatedTaskCompleted, detail: labels.delegatedTaskCompletedDetail, type: "success", icon: "check-circle" },
    };
    let page = 1;
    let updating = false;
    let refreshPending = false;
    let mutating = false;
    let leaving = false;
    let count = 0;
    let renderedItems = "";

    mountToaster({
        position: "top-center",
        theme: "light",
        labels: { region: labels.title, dismiss: labels.dismiss },
    });
    toast.configure({
        sound: true,
        volume: 0.5,
        springs: {
            enter: { stiffness: 520, damping: 32 },
            morph: { stiffness: 560, damping: 34 },
        },
    });
    document.addEventListener("fireNotification", ({ detail }) => {
        if (leaving) return;
        toast.show(detail.type, detail.title, {
            description: detail.message,
            duration: 5000,
            action: detail.detailsUrl ? {
                label: labels.open,
                onClick: () => window.location.assign(detail.detailsUrl),
            } : undefined,
        });
    });

    const connection = new HubConnectionBuilder()
        .withUrl(labels.hub)
        .withAutomaticReconnect()
        .build();

    connection.on("NotificationsChanged", refresh);
    connection.onreconnected(refresh);
    document.addEventListener("profile-switched", () => {
        leaving = true;
        toast.dismiss();
        void connection.stop();
    });
    trigger.addEventListener("show.bs.dropdown", () => {
        page = 1;
        refresh();
    });
    previous.addEventListener("click", () => {
        page -= 1;
        refresh();
    });
    next.addEventListener("click", () => {
        page += 1;
        refresh();
    });
    markAll.addEventListener("click", () => void markRead("read-all"));

    refresh();
    void startConnection();
    window.setInterval(() => {
        if (!document.hidden) {
            refresh();
            void startConnection();
        }
    }, 30000);
    document.addEventListener("visibilitychange", () => {
        if (!document.hidden) {
            refresh();
            void startConnection();
        }
    });

    async function startConnection() {
        if (leaving || connection.state !== "Disconnected") return;
        try {
            await connection.start();
            refresh();
        } catch {
            // API refreshes continue while the hub is unavailable.
        }
    }

    async function request(suffix = "", options = {}) {
        const response = await fetch(labels.api + suffix, {
            ...options,
            cache: "no-store",
            headers: { "X-Notification-Profile": labels.profile, ...options.headers },
        });
        if (response.status === 409) {
            leaving = true;
            location.reload();
        }
        if (!response.ok) throw new Error("Notification request failed.");
        return response;
    }

    async function get(suffix) {
        return (await request(suffix)).json();
    }

    async function refresh() {
        if (leaving) return;
        refreshPending = true;
        if (updating || mutating) return;
        updating = true;

        try {
            while (refreshPending && !mutating && !leaving) {
                refreshPending = false;
                const requestedPage = page;
                const [first, unread, current] = await Promise.all([
                    get("?page=1"),
                    get("/unread-count"),
                    requestedPage > 1 ? get(`?page=${requestedPage}`) : undefined,
                    refreshWorkflowCount(),
                ]);
                if (leaving || mutating) continue;

                count = unread.count;
                const unreadCount = numberFormat.format(count);
                countBadge.textContent = count > 99 ? `${numberFormat.format(99)}+` : unreadCount;
                countBadge.hidden = count === 0;
                trigger.setAttribute("aria-label", count > 0 ? `${labels.title} (${unreadCount} ${labels.unread})` : labels.title);
                markAll.disabled = count === 0;
                if (requestedPage === page) render(current ?? first);
                await showNewNotifications(first);
            }
        } catch {
            if (!leaving) status.textContent = labels.error;
        } finally {
            updating = false;
            if (refreshPending && !mutating && !leaving) refresh();
        }
    }

    async function refreshWorkflowCount() {
        if (!workflowCountBadge?.dataset.countUrl) return;
        try {
            const response = await fetch(workflowCountBadge.dataset.countUrl, { cache: "no-store" });
            if (!response.ok) return;
            const { count } = await response.json();
            if (leaving) return;
            const text = numberFormat.format(count);
            workflowCountBadge.dataset.workflowPendingCount = count;
            workflowCountBadge.textContent = text;
            workflowCountBadge.hidden = count === 0;
            workflowCountBadge.setAttribute("aria-label", workflowCountBadge.dataset.countLabel.replace("{count}", text));
        } catch {
            // The next notification refresh can retry the workflow count.
        }
    }

    function notificationDate(item) {
        // SQLite returns UTC timestamps without a zone marker.
        return new Date(/(?:Z|[+-]\d\d:\d\d)$/i.test(item.createdAt) ? item.createdAt : item.createdAt + "Z");
    }

    function titleFor(item) {
        return notificationTypes[item.type]?.title ?? labels.title;
    }

    function detailsFor(item) {
        if (item.type === 2 && item.workflowTaskId && labels.taskUrl)
            return labels.taskUrl.replace(emptyId, item.workflowTaskId);
        if (item.type === 7 || item.type === 8 || item.type === 9) {
            if (item.canOpenTask && item.workflowTaskId && labels.taskUrl)
                return labels.taskUrl.replace(emptyId, item.workflowTaskId);
            if (item.canOpenMail && item.mailId && labels.mailUrl)
                return labels.mailUrl.replace(emptyId, item.mailId);
            return null;
        }
        if (item.workflowInstanceId && labels.trackingUrl)
            return labels.trackingUrl.replace(emptyId, item.workflowInstanceId);
        if (item.mailId && labels.mailUrl)
            return labels.mailUrl.replace(emptyId, item.mailId);
        return null;
    }

    function descriptionFor(item) {
        const detail = notificationTypes[item.type]?.detail;
        return detail && item.actorName ? detail.replace("{actor}", () => item.actorName) : null;
    }

    async function showNewNotifications(result) {
        const fresh = [];
        while (!leaving && !mutating) {
            const candidates = result.items.filter(item => notificationDate(item).getTime() >= since);
            fresh.push(...candidates.filter(item => !item.isRead && !shown.has(item.id)));
            if (!result.hasNextPage || candidates.length !== result.items.length ||
                candidates.some(item => shown.has(item.id) || item.isRead)) break;
            result = await get(`?page=${result.page + 1}`);
        }

        if (leaving || mutating) return;
        for (const item of fresh.reverse()) {
            if (shown.has(item.id)) continue;
            shown.add(item.id);
            const url = detailsFor(item);
            toast.show(notificationTypes[item.type]?.type ?? "info", titleFor(item), {
                id: item.id,
                description: [descriptionFor(item), item.subject].filter(Boolean).join(" · "),
                duration: 5000,
                action: url ? {
                    label: labels.open,
                    onClick: () => { void openUnread(item, url); },
                } : undefined,
            });
        }
    }

    function render(result) {
        page = result.page;
        previous.hidden = !result.hasPreviousPage;
        next.hidden = !result.hasNextPage;
        previous.disabled = false;
        next.disabled = false;
        status.textContent = result.items.length ? "" : labels.empty;

        const fingerprint = JSON.stringify(result.items);
        if (renderedItems === fingerprint) return;
        renderedItems = fingerprint;
        const focusedRow = document.activeElement.closest("[data-notification-id]")?.dataset.notificationId;
        const rows = result.items.map(createRow);
        list.replaceChildren(...rows);
        if (focusedRow) {
            const replacement = rows.find(row => row.dataset.notificationId === focusedRow);
            (replacement?.querySelector("a, button") ?? trigger).focus();
        }
    }

    function createRow(item) {
        const category = notificationTypes[item.type];
        const row = document.createElement("li");
        row.className = "notification-row";
        row.dataset.notificationId = item.id;
        row.toggleAttribute("data-unread", !item.isRead);

        const url = detailsFor(item);
        const content = document.createElement(url ? "a" : "div");
        content.className = "notification-content";
        if (url) {
            content.href = url;
            content.addEventListener("click", event => {
                if (item.isRead || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
                event.preventDefault();
                void openUnread(item, url);
            });
        }

        const icon = createIcon(category?.icon ?? "bell");
        icon.classList.add("notification-icon");
        icon.dataset.tone = category?.type ?? "info";

        const copy = document.createElement("span");
        copy.className = "notification-copy";
        const subject = document.createElement("bdi");
        subject.className = "notification-subject";
        subject.dir = "auto";
        subject.textContent = item.subject || titleFor(item);
        copy.append(subject);

        const description = descriptionFor(item);
        if (description) {
            const actor = document.createElement("span");
            actor.className = "notification-meta";
            actor.textContent = description;
            copy.append(actor);
        }

        const meta = document.createElement("span");
        meta.className = "notification-meta";
        if (item.subject) {
            const type = document.createElement("span");
            type.textContent = titleFor(item);
            meta.append(type);
        }

        const time = document.createElement("time");
        const createdAt = notificationDate(item);
        time.dateTime = createdAt.toISOString();
        time.textContent = dateFormat.format(createdAt);
        meta.append(time);
        copy.append(meta);
        content.append(icon, copy);
        row.append(content);

        if (!item.isRead) {
            const unreadLabel = document.createElement("span");
            unreadLabel.className = "visually-hidden";
            unreadLabel.textContent = labels.unread;
            copy.append(unreadLabel);

            const read = document.createElement("button");
            read.type = "button";
            read.className = "notification-mark-read";
            read.setAttribute("aria-label", labels.markRead);
            read.title = labels.markRead;
            read.append(createIcon("check2"));
            read.addEventListener("click", () => void markRead(`${item.id}/read`, item.id));
            row.append(read);
        }

        return row;
    }

    function createIcon(name) {
        const icon = document.createElement("i");
        icon.className = `bi bi-${name}`;
        icon.setAttribute("aria-hidden", "true");
        return icon;
    }

    async function openUnread(item, url) {
        // A failed read receipt should still let the user open the correspondence or task.
        await markRead(`${item.id}/read`, item.id);
        if (!leaving) window.location.assign(url);
    }

    async function markRead(path, id) {
        if (mutating || leaving) return;
        mutating = true;
        panel.setAttribute("aria-busy", "true");
        markAll.disabled = true;
        try {
            await request(`/${path}`, { method: "PATCH", headers: { RequestVerificationToken: token } });
            if (id) toast.dismiss(id);
            else for (const shownId of shown) toast.dismiss(shownId);
        } catch {
            if (!leaving) toast.error(labels.updateError);
        } finally {
            mutating = false;
            panel.removeAttribute("aria-busy");
            markAll.disabled = count === 0;
            refresh();
        }
    }
}
