import { jsx, jsxs } from "@bpmn-io/properties-panel/preact/jsx-runtime";
import { useEffect, useLayoutEffect, useRef, useState } from "@bpmn-io/properties-panel/preact/hooks";
import { label } from "../utils/propertyHelpers";

export function UserSearchEntry({
  id, label: fieldLabel, getValue, setValue, directory, multiple,
  roleAssignment, departmentId, roleId,
}) {
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState(null);
  const [users, setUsers] = useState({});
  const [lookup, setLookup] = useState(null);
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
  const { labels } = directory;
  const prerequisite = roleAssignment && (!departmentId
    ? labels.SelectDepartmentFirst
    : !roleId && labels.SelectRoleFirst);

  useLayoutEffect(() => {
    const target = focusTarget.current?.current;
    if (!target) return;
    target.focus();
    focusTarget.current = null;
  });

  useEffect(() => {
    if (!selectionKey || prerequisite) return;
    const controller = new AbortController();
    for (const userId of selectionKey.split(",")) {
      directory.get(userId, { departmentId, roleId }, controller.signal).then((user) => {
        if (!controller.signal.aborted) setUsers(current => ({ ...current, [userId]: user }));
      }).catch(error => {
        if (controller.signal.aborted) return;
        const message = error.status === 404
          ? labels.AssignmentUnavailable
          : label("Couldn’t check the assigned employee.", "تعذر التحقق من الموظف المسند إليه.");
        setLookup(current => ({
          key: selectionKey,
          warnings: { ...(current?.key === selectionKey ? current.warnings : {}), [userId]: message },
        }));
      });
    }
    return () => controller.abort();
  }, [directory, selectionKey, departmentId, roleId, labels, prerequisite]);

  useEffect(() => {
    if (!showSearch || prerequisite || (!term && !roleAssignment)) return;

    const controller = new AbortController();
    const timer = setTimeout(async () => {
      try {
        const results = await directory.search({ query: term, departmentId, roleId, signal: controller.signal });
        if (controller.signal.aborted) return;
        setSearch({ term, results });
      } catch (error) {
        if (!controller.signal.aborted && error.name !== "AbortError") {
          setSearch({ term, error: label("Couldn’t search users.", "تعذر البحث عن المستخدمين.") });
        }
      }
    }, term ? 200 : 0);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [directory, showSearch, term, departmentId, roleId, prerequisite, roleAssignment]);

  function choose(user) {
    focusTarget.current = multiple ? searchInput : changeButton;
    setUsers(current => ({ ...current, [user.id]: user }));
    setValue(multiple ? [...selected, user.id] : user.id);
    setReplacing(false);
    setQuery("");
    setSearch(null);
    setLookup(null);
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
    setLookup(null);
    setValue(multiple ? selected.filter(value => value !== userId) : "");
  }

  const currentSearch = search?.term === term ? search : null;
  const selectedIds = new Set(selected.map(userId => userId.toLowerCase()));
  const available = currentSearch?.results?.filter(user => !selectedIds.has(user.id)) ?? [];
  const status = prerequisite || (!term && !roleAssignment ? "" : currentSearch?.error || (!currentSearch
    ? label("Searching…", "جارٍ البحث…")
    : available.length > 0 ? "" : currentSearch.results.length
      ? label("Matching users are already selected.", "المستخدمون المطابقون محددون بالفعل.")
      : roleAssignment ? labels.NoEligibleEmployees : label("No users found.", "لم يُعثر على مستخدمين.")));

  return jsxs("fieldset", {
    class: "bio-properties-panel-entry workflow-user-picker",
    "data-entry-id": id,
    children: [
      jsx("legend", { id: labelId, class: "bio-properties-panel-label", children: fieldLabel }),
      jsxs("div", {
        class: "workflow-user-picker-controls",
        children: [
          roleAssignment && !hasSelection && !prerequisite && jsx("div", {
            class: "workflow-assignment-help", children: labels.AnyEligibleEmployee,
          }),
          ...selected.map(userId => {
            const user = users[userId];
            const name = user?.fullName || userId;
            const warning = prerequisite
              ? labels.AssignmentUnavailable
              : lookup?.key === selectionKey && lookup.warnings[userId];
            return jsxs("div", {
              class: "workflow-assigned-user",
              children: [
                userDetails(name, user?.email),
                warning && jsx("span", { class: "workflow-user-search-status", role: "status", children: warning }),
                jsxs("div", {
                  class: "workflow-assigned-user-actions",
                  children: [
                    !multiple && jsx("button", {
                      type: "button", ref: changeButton, onClick: toggleReplacement, disabled: Boolean(prerequisite),
                      "aria-label": replacing ? undefined : `${label("Change assignment for", "تغيير إسناد")} ${name}`,
                      children: replacing ? label("Cancel", "إلغاء") : label("Change", "تغيير"),
                    }),
                    !replacing && jsx("button", {
                      type: "button", onClick: () => clear(userId), disabled: Boolean(prerequisite),
                      "aria-label": `${label("Clear assignment for", "مسح إسناد")} ${name}`,
                      children: roleAssignment ? labels.AnyEligibleEmployee : label("Clear", "مسح"),
                    }),
                  ],
                }),
              ],
            }, userId);
          }),
          showSearch && jsx("input", {
            ref: searchInput, type: "search", class: "bio-properties-panel-input workflow-user-search", dir: "auto", value: query,
            "aria-labelledby": labelId,
            disabled: Boolean(prerequisite),
            placeholder: label("Search by name or email", "البحث بالاسم أو البريد الإلكتروني"),
            onInput: event => {
              const value = event.currentTarget.value;
              if (value.trim() !== term) setSearch(null);
              setQuery(value);
            },
          }),
          (showSearch || prerequisite) && jsx("div", { class: "workflow-user-search-status", role: "status", children: status }),
          showSearch && !prerequisite && available.length > 0 && jsx("ul", {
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
