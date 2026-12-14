import { jsx, jsxs } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useEffect, useLayoutEffect, useRef, useState } from "@bpmn-io/properties-panel/preact/hooks";
import { label } from "../utils/propertyHelpers";

export function UserSearchEntry({ id, label: fieldLabel, getValue, setValue, directory, multiple }) {
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState(null);
  const [users, setUsers] = useState({});
  const [replacing, setReplacing] = useState(false);
  const searchInput = useRef(null);
  const changeButton = useRef(null);
  const focusTarget = useRef(null);
  const selected = [getValue()].flat().filter(Boolean);
  const selectionKey = selected.join(",");
  const hasSelection = selected.length > 0;
  const showSearch = multiple || !hasSelection || replacing;
  const labelId = `workflow-${id}-label`;
  const term = query.trim();

  useLayoutEffect(() => {
    const target = focusTarget.current?.current;
    if (!target) return;
    target.focus();
    focusTarget.current = null;
  });

  useEffect(() => {
    if (!selectionKey) return;
    const controller = new AbortController();
    for (const userId of selectionKey.split(",")) {
      if (Object.hasOwn(users, userId)) continue;
      directory.get(userId, controller.signal).then((user) => {
        if (!controller.signal.aborted) setUsers(current => ({ ...current, [userId]: user }));
      }).catch(() => { /* Keep the stored ID visible if the employee is unavailable. */ });
    }
    return () => controller.abort();
  }, [directory, selectionKey]);

  useEffect(() => {
    if (!showSearch || !term) return;

    const controller = new AbortController();
    const timer = setTimeout(async () => {
      try {
        const results = await directory.search(term, controller.signal);
        if (controller.signal.aborted) return;
        setSearch({ term, results });
      } catch (error) {
        if (!controller.signal.aborted && error.name !== "AbortError") {
          setSearch({ term, error: label("Couldn’t search users.", "تعذر البحث عن المستخدمين.") });
        }
      }
    }, 200);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [directory, showSearch, term]);

  function choose(user) {
    focusTarget.current = multiple ? searchInput : changeButton;
    setUsers(current => ({ ...current, [user.id]: user }));
    setValue(multiple ? [...selected, user.id] : user.id);
    setReplacing(false);
    setQuery("");
    setSearch(null);
  }

  function toggleReplacement() {
    focusTarget.current = replacing ? changeButton : searchInput;
    setReplacing(!replacing);
    setQuery("");
    setSearch(null);
  }

  function clear(userId) {
    if (!multiple) {
      focusTarget.current = searchInput;
      setReplacing(false);
    }
    setValue(multiple ? selected.filter(value => value !== userId) : "");
  }

  const currentSearch = search?.term === term ? search : null;
  const available = currentSearch?.results?.filter(user => !selected.includes(user.id)) ?? [];
  const status = !term ? "" : currentSearch?.error || (!currentSearch
    ? label("Searching…", "جارٍ البحث…")
    : available.length > 0 ? "" : currentSearch.results.length
      ? label("Matching users are already selected.", "المستخدمون المطابقون محددون بالفعل.")
      : label("No users found.", "لم يُعثر على مستخدمين."));

  return jsxs("fieldset", {
    class: "bio-properties-panel-entry workflow-user-picker",
    "data-entry-id": id,
    children: [
      jsx("legend", { id: labelId, class: "bio-properties-panel-label", children: fieldLabel }),
      jsxs("div", {
        class: "workflow-user-picker-controls",
        children: [
          ...selected.map(userId => {
            const user = users[userId];
            const name = user?.fullName || userId;
            return jsxs("div", {
              class: "workflow-assigned-user",
              children: [
                userDetails(name, user?.email),
                jsxs("div", {
                  class: "workflow-assigned-user-actions",
                  children: [
                    !multiple && jsx("button", {
                      type: "button", ref: changeButton, onClick: toggleReplacement,
                      "aria-label": replacing ? undefined : `${label("Change assignment for", "تغيير إسناد")} ${name}`,
                      children: replacing ? label("Cancel", "إلغاء") : label("Change", "تغيير"),
                    }),
                    !replacing && jsx("button", {
                      type: "button", onClick: () => clear(userId),
                      "aria-label": `${label("Clear assignment for", "مسح إسناد")} ${name}`,
                      children: label("Clear", "مسح"),
                    }),
                  ],
                }),
              ],
            }, userId);
          }),
          showSearch && jsx("input", {
            ref: searchInput, type: "search", class: "bio-properties-panel-input workflow-user-search", dir: "auto", value: query,
            "aria-labelledby": labelId,
            placeholder: label("Search by name or email", "البحث بالاسم أو البريد الإلكتروني"),
            onInput: event => {
              const value = event.currentTarget.value;
              if (value.trim() !== term) setSearch(null);
              setQuery(value);
            },
          }),
          showSearch && jsx("div", { class: "workflow-user-search-status", role: "status", children: status }),
          showSearch && available.length > 0 && jsx("ul", {
            class: "workflow-user-results",
            "aria-label": label("Search results", "نتائج البحث"),
            children: available.map(user => jsx("li", {
              children: jsx("button", {
                type: "button", onClick: () => choose(user), children: userDetails(user.fullName, user.email),
              }),
            }, user.id)),
          }),
        ],
      }),
    ],
  });
}

function userDetails(name, email) {
  return jsxs("span", {
    class: "workflow-user-details",
    children: [
      jsx("bdi", { children: name }),
      email && jsx("bdi", { class: "workflow-user-email", children: email }),
    ],
  });
}
