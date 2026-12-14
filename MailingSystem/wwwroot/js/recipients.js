// Documentation on https://tom-select.js.org/docs/
function initializeRecipientAutocomplete(element) {
  if (element.tomselect) return element.tomselect;

  return new TomSelect(element, {
    placeholder: element.dataset.placeholder,
    valueField: "id",
    labelField: "fullName",
    searchField: ["fullName", "email"],
    plugins: {
      remove_button: { title: element.dataset.removeTitle },
    },
    maxItems: null,
    closeAfterSelect: true,
    openOnFocus: false,
    hideSelected: true,
    selectOnTab: false,
    hidePlaceholder: true,

    // Disable text highlighting
    highlight: false,
    onInitialize() {
      this.control_input.setAttribute(
        "aria-label",
        element.getAttribute("aria-label"),
      );
    },
    load(query, callback) {
      if (!query.trim()) {
        return callback();
      }

      fetch(
        `${element.dataset.recipientSearchUrl}?q=${encodeURIComponent(query.trim())}`,
      )
        .then((response) => {
          if (!response.ok) throw new Error("Search failed");
          return response.json();
        })
        .then((data) => callback(data))
        .catch(() => callback());
    },

    render: {
      no_results(data, escape) {
        return `<div class="no-results">${escape(element.dataset.noResults)}</div>`;
      },
      loading(data, escape) {
        return `
        <div class="d-flex justify-content-center">
          <div class="spinner-border spinner-border-sm p-1" role="status">
            <span class="sr-only"></span>
          </div>
        </div>
        `;
      },
      option(item, escape) {
        const initial = (item.fullName || item.email).charAt(0).toUpperCase();

        return `
            <div class="recipient-option">
                <div class="recipient-avatar">
                    ${escape(initial)}
                </div>
                <div class="recipient-info">
                    <span class="recipient-name">
                        ${escape(item.fullName)}
                    </span>
                    <span class="recipient-email">
                        ${escape(item.email)}
                    </span>
                </div>
            </div>
        `;
      },
      item(item, escape) {
        return `
            <div class="recipient-chip">
                ${escape(item.fullName)}
            </div>
        `;
      },
    },
  });
}

document.addEventListener("DOMContentLoaded", () => {
  document.querySelectorAll(".compose-form").forEach((form) => {
    const to = initializeRecipientAutocomplete(form.elements.namedItem("To"));
    const cc = initializeRecipientAutocomplete(form.elements.namedItem("Cc"));

    function excludeSelectedRecipients(picker, otherPicker) {
      function isSelectedInOtherField(value) {
        const email = picker.options[value]?.email?.trim().toLowerCase();
        return otherPicker.items.some(
          (otherValue) =>
            otherValue === value ||
            (email &&
              otherPicker.options[otherValue]?.email?.trim().toLowerCase() ===
                email),
        );
      }

      const search = picker.search.bind(picker);
      picker.hook("instead", "search", (query) => {
        const results = search(query);
        return {
          ...results,
          items: results.items.filter(({ id }) => !isSelectedInOtherField(id)),
        };
      });

      picker.on("item_add", (value) => {
        if (isSelectedInOtherField(value)) {
          picker.removeItem(value, true);
        }
      });
      otherPicker.on("change", () => {
        if (picker.isOpen) picker.refreshOptions(false);
      });
    }

    excludeSelectedRecipients(to, cc);
    excludeSelectedRecipients(cc, to);
  });
});
