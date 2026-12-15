import { Editor, findParentNode } from "@tiptap/core";
import StarterKit from "@tiptap/starter-kit";
import { TableKit } from "@tiptap/extension-table";
import TextAlign from "@tiptap/extension-text-align";
import Underline from "@tiptap/extension-underline";
import { DOMParser } from "@tiptap/pm/model";
import { MailEditorTable } from "./mail-editor-table.js";

const findTable = findParentNode((node) => node.type.name === "table");

function mailExtensions(starterKitOptions = {}) {
  return [
    StarterKit.configure({ underline: false, ...starterKitOptions }),
    Underline,
    TableKit.configure({ table: false }),
    MailEditorTable.configure({ renderWrapper: true, cellMinWidth: 72 }),
    TextAlign.configure({ types: ["heading", "paragraph"] }),
  ];
}

function initializeMailEditor(container) {
  const editorElement = container.querySelector(".mail-editor-content");
  const output = container.querySelector(".mail-editor-output");
  const blockStyle = container.querySelector(".mail-editor-block-style");
  const tableToolbar = container.querySelector(".mail-editor-table-toolbar");
  const buttons = container.querySelectorAll("[data-editor-command]");

  function createEditor(content) {
    const instance = new Editor({
      element: editorElement,
      extensions: mailExtensions(),
      content,
      editorProps: {
        attributes: {
          role: "textbox",
          "aria-label": container.dataset.messageLabel,
          "aria-multiline": "true",
          "data-placeholder": container.dataset.placeholder,
        },
      },
    });

    instance.on("update", syncBody);
    instance.on("transaction", updateToolbar);
    return instance;
  }

  let editor = createEditor(output.value);

  const actions = {
    bold: (chain) => chain.toggleBold(),
    italic: (chain) => chain.toggleItalic(),
    underline: (chain) => chain.toggleUnderline(),
    strike: (chain) => chain.toggleStrike(),
    bullet: (chain) => chain.toggleBulletList(),
    ordered: (chain) => chain.toggleOrderedList(),
    quote: (chain) => chain.toggleBlockquote(),
    rule: (chain) => chain.setHorizontalRule(),
    left: (chain) => chain.setTextAlign("left"),
    center: (chain) => chain.setTextAlign("center"),
    right: (chain) => chain.setTextAlign("right"),
    justify: (chain) => chain.setTextAlign("justify"),
    undo: (chain) => chain.undo(),
    redo: (chain) => chain.redo(),
    insertTable: (chain) => chain.insertTable({ rows: 3, cols: 3, withHeaderRow: true }),
    addRowAfter: (chain) => chain.addRowAfter(),
    deleteRow: (chain) => chain.deleteRow(),
    addColumnAfter: (chain) => chain.addColumnAfter(),
    deleteColumn: (chain) => chain.deleteColumn(),
    toggleHeaderRow: (chain) => chain.toggleHeaderRow(),
    mergeCells: (chain) => chain.mergeCells(),
    splitCell: (chain) => chain.splitCell(),
    deleteTable: (chain) => chain.deleteTable(),
  };

  const pressed = {
    bold: () => editor.isActive("bold"),
    italic: () => editor.isActive("italic"),
    underline: () => editor.isActive("underline"),
    strike: () => editor.isActive("strike"),
    bullet: () => editor.isActive("bulletList"),
    ordered: () => editor.isActive("orderedList"),
    quote: () => editor.isActive("blockquote"),
    left: () => editor.isActive({ textAlign: "left" }),
    center: () => editor.isActive({ textAlign: "center" }),
    right: () => editor.isActive({ textAlign: "right" }),
    justify: () => editor.isActive({ textAlign: "justify" }),
    toggleHeaderRow: (table) => table?.firstChild?.children.every((cell) => cell.type.name === "tableHeader") ?? false,
  };

  function syncBody() {
    const showPlaceholder = editor.isEmpty && !editor.$node("table");
    output.value = showPlaceholder ? "" : editor.getHTML();
    editor.view.dom.classList.toggle("is-empty", showPlaceholder);
  }

  function updateToolbar() {
    const table = findTable(editor.state.selection)?.node;
    const inTable = Boolean(table);
    const can = editor.can();
    const enabled = {
      undo: can.undo(),
      redo: can.redo(),
      insertTable: !inTable,
      mergeCells: inTable && can.mergeCells(),
      splitCell: inTable && can.splitCell(),
    };

    tableToolbar.hidden = !inTable;
    blockStyle.value = String(editor.getAttributes("heading").level ?? 0);
    buttons.forEach((button) => {
      const command = button.dataset.editorCommand;
      if (pressed[command]) {
        button.setAttribute("aria-pressed", String(pressed[command](table)));
      }
      button.disabled = enabled[command] === false;
    });
  }

  syncBody();
  updateToolbar();

  container.addEventListener("compose:reset-editor", () => {
    editor.destroy();
    editor = createEditor("");
    syncBody();
    updateToolbar();
  });

  buttons.forEach((button) => {
    button.addEventListener("click", () => {
      actions[button.dataset.editorCommand](editor.chain().focus()).run();
    });
  });

  blockStyle.addEventListener("change", () => {
    const level = Number(blockStyle.value);
    const chain = editor.chain().focus();
    (level ? chain.setHeading({ level }) : chain.setParagraph()).run();
  });
}

function renderMailBody(container) {
  const template = document.createElement("template");
  template.innerHTML = container.dataset.mailBody;

  if (!template.content.childElementCount) {
    container.textContent = template.content.textContent;
    return;
  }

  // Parse stored formatting through the editor schema before mounting it in the page.
  template.content.querySelectorAll("a").forEach((link) => {
    link.removeAttribute("target");
    link.removeAttribute("rel");
    link.removeAttribute("class");
  });
  const editor = new Editor({
    element: container,
    editable: false,
    extensions: mailExtensions({ link: { openOnClick: false } }),
  });
  const documentBody = DOMParser.fromSchema(editor.schema).parse(template.content);
  editor.commands.setContent(documentBody.toJSON());
}

document.addEventListener("DOMContentLoaded", () => {
  document.querySelectorAll(".mail-editor").forEach(initializeMailEditor);
  document.querySelectorAll("[data-mail-body]").forEach(renderMailBody);
});
